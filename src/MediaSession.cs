// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

// Windows media-session access stays off the UI thread.
sealed class MediaSnapshot {
    public string Key="", Title="", Artist="", Source="";
    public bool Playing, CanSeek;
    public double Position, Duration, StartOffset;
    public byte[] Artwork;
}

sealed class MediaMonitor : IDisposable {
    sealed class Command {
        public string Name, Key;
        public double Position;
    }
    readonly object sync=new object();
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    readonly Queue<Command> commands=new Queue<Command>();
    volatile bool stopped;
    MediaSnapshot latest;
    Thread worker;
    public Action Changed;
    public Action SeekFailed;
    public volatile string Status="Waiting for Windows media";
    MethodInfo asTask;
    Type managerType, propertiesType, streamType, sessionType, playbackType, controlsType, timelineType, referenceType, streamsType;
    object manager, session;
    string artKey="";
    byte[] art;
    int consecutiveFailures;

    public void Start() {
        worker=new Thread(Run);
        worker.IsBackground=true;
        worker.Name="Groove media monitor";
        worker.Start();
    }
    public MediaSnapshot Latest {
        get { lock(sync) return latest; }
    }
    public bool Send(string command) {
        lock(sync) {
            if(latest==null) return false;
            commands.Enqueue(new Command { Name=command });
        }
        wake.Set();
        return true;
    }
    public bool SendSeek(string key,double seconds) {
        lock(sync) {
            if(latest==null || !latest.CanSeek || latest.Key!=key || latest.Duration<=0) return false;
            commands.Enqueue(new Command { Name="seek", Key=key, Position=Math.Max(0,Math.Min(latest.Duration,seconds)) });
        }
        wake.Set(); return true;
    }
    object Get(object target,string name) {
        Type type=name=="SourceAppUserModelId"?sessionType:
            name=="PlaybackStatus"?playbackType:
            name=="Position" || name=="LastUpdatedTime" || name=="EndTime"?timelineType:propertiesType;
        return type.GetProperty(name).GetValue(target,null);
    }
    object Call(object target,string name) {
        Type type=name=="GetSessions" || name=="GetCurrentSession"?managerType:
            name=="OpenReadAsync"?referenceType:sessionType;
        return type.GetMethod(name,Type.EmptyTypes).Invoke(target,null);
    }
    static Type RuntimeType(string name) {
        return Type.GetType(name+", Windows, ContentType=WindowsRuntime",true);
    }
    void Initialize() {
        managerType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager");
        propertiesType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties");
        sessionType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSession");
        playbackType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo");
        controlsType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackControls");
        timelineType=RuntimeType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionTimelineProperties");
        referenceType=RuntimeType("Windows.Storage.Streams.IRandomAccessStreamReference");
        streamType=RuntimeType("Windows.Storage.Streams.IRandomAccessStreamWithContentType");
        var runtime=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
        var extensions=runtime.GetType("System.WindowsRuntimeSystemExtensions",true);
        foreach(var m in extensions.GetMethods()) {
            if(m.Name=="AsTask" && m.IsGenericMethodDefinition && m.GetGenericArguments().Length==1 &&
               m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1") {
                asTask=m; break;
            }
        }
        streamsType=runtime.GetType("System.IO.WindowsRuntimeStreamExtensions",true);
        var request=managerType.GetMethod("RequestAsync",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);
        manager=Await(request,managerType);
    }
    object Await(object operation,Type resultType) {
        var task=(Task)asTask.MakeGenericMethod(resultType).Invoke(null,new object[]{operation});
        if(!task.Wait(5000)) throw new TimeoutException();
        return task.GetType().GetProperty("Result").GetValue(task,null);
    }
    static double Seconds(object value) {
        return value is TimeSpan ? ((TimeSpan)value).TotalSeconds : 0;
    }
    object SelectSession() {
        var sessions=Call(manager,"GetSessions") as IEnumerable;
        if(sessions!=null) foreach(object candidate in sessions) {
            string id=Convert.ToString(Get(candidate,"SourceAppUserModelId"));
            if(id.IndexOf("spotify",StringComparison.OrdinalIgnoreCase)>=0) return candidate;
        }
        return Call(manager,"GetCurrentSession");
    }
    MediaSnapshot Read() {
        session=SelectSession();
        if(session==null) return null;
        var props=Await(Call(session,"TryGetMediaPropertiesAsync"),propertiesType);
        var playback=Call(session,"GetPlaybackInfo");
        var timeline=Call(session,"GetTimelineProperties");
        string title=Convert.ToString(Get(props,"Title"));
        string artist=Convert.ToString(Get(props,"Artist"));
        string source=Convert.ToString(Get(session,"SourceAppUserModelId"));
        string key=source+"|"+title+"|"+artist+"|"+Convert.ToString(Get(props,"AlbumTitle"));
        bool playing=Convert.ToString(Get(playback,"PlaybackStatus"))=="Playing";
        bool canSeek=false;
        try {
            var controls=playbackType.GetProperty("Controls").GetValue(playback,null);
            canSeek=Convert.ToBoolean(controlsType.GetProperty("IsPlaybackPositionEnabled").GetValue(controls,null));
        } catch {}
        double start=Seconds(timelineType.GetProperty("StartTime").GetValue(timeline,null));
        double position=Seconds(Get(timeline,"Position"))-start;
        if(playing) {
            var updated=Get(timeline,"LastUpdatedTime");
            if(updated is DateTimeOffset) position+=Math.Max(0,(DateTimeOffset.UtcNow-(DateTimeOffset)updated).TotalSeconds);
        }
        double duration=Seconds(Get(timeline,"EndTime"))-start;
        if(key!=artKey) {
            artKey=key; art=null;
            try {
                object thumb=Get(props,"Thumbnail");
                if(thumb!=null) {
                    object random=Await(Call(thumb,"OpenReadAsync"),streamType);
                    MethodInfo asStream=null;
                    foreach(var method in streamsType.GetMethods())
                        if(method.Name=="AsStreamForRead" && method.GetParameters().Length==1 &&
                           method.GetParameters()[0].ParameterType.IsInstanceOfType(random)) { asStream=method; break; }
                    using(var stream=(Stream)asStream.Invoke(null,new object[]{random}))
                    using(var buffer=new MemoryStream()) {
                        stream.CopyTo(buffer);
                        if(buffer.Length<=8*1024*1024) art=buffer.ToArray();
                    }
                    var disposable=random as IDisposable;
                    if(disposable!=null) disposable.Dispose();
                }
            } catch {}
        }
        return new MediaSnapshot { Key=key, Title=title, Artist=artist, Source=source,
            Playing=playing, CanSeek=canSeek && duration>0, StartOffset=start,
            Position=Math.Max(0,position), Duration=Math.Max(0,duration), Artwork=art };
    }
    void Run() {
        while(!stopped) {
            try {
                if(manager==null) Initialize();
                while(true) {
                    Command command;
                    lock(sync) { if(commands.Count==0) break; command=commands.Dequeue(); }
                    if(command.Name=="seek") {
                        bool ok=false;
                        try {
                            var current=latest;
                            if(session!=null && current!=null && current.Key==command.Key && current.CanSeek) {
                                long ticks=TimeSpan.FromSeconds(command.Position+current.StartOffset).Ticks;
                                var method=sessionType.GetMethod("TryChangePlaybackPositionAsync",new Type[]{typeof(long)});
                                ok=(bool)Await(method.Invoke(session,new object[]{ticks}),typeof(bool));
                            }
                        } catch {}
                        if(!ok && SeekFailed!=null) SeekFailed();
                    } else if(session!=null) {
                        string method=command.Name=="toggle"?"TryTogglePlayPauseAsync":command.Name=="next"?"TrySkipNextAsync":"TrySkipPreviousAsync";
                        try { Await(Call(session,method),typeof(bool)); } catch {}
                    }
                }
                var state=Read();
                consecutiveFailures=0;
                Status=state==null?"No Windows media session":"Windows media session connected";
                bool notify;
                lock(sync) {
                    var old=latest;
                    notify=(old==null)!=(state==null) ||
                        (old!=null && state!=null && (old.Key!=state.Key || old.Playing!=state.Playing || old.CanSeek!=state.CanSeek ||
                        (state.Playing && Math.Abs(old.Position-state.Position)>=0.5)));
                    latest=state;
                }
                if(notify && Changed!=null) Changed();
                wake.WaitOne(state!=null && state.Playing?2000:5000);
            } catch(Exception error) {
                Status=error.GetBaseException() is UnauthorizedAccessException?
                    "Windows denied access to media timing":"Windows media session unavailable";
                manager=null; session=null;
                // Windows can briefly lose its media session while Spotify changes state.
                // Retry promptly and retain the last snapshot during a transient failure.
                consecutiveFailures++;
                bool notify=false;
                lock(sync) {
                    if(consecutiveFailures>=3) { notify=latest!=null; latest=null; }
                    commands.Clear();
                }
                if(notify && Changed!=null) Changed();
                wake.WaitOne(5000);
            }
        }
    }
    public void Dispose() {
        stopped=true;
        wake.Set();
        // A pending Windows operation may finish after the form closes.
    }
}
