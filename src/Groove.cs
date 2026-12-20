// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Web.Script.Serialization;
using System.Threading;

partial class Groove : Form {
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    readonly Color bg=Color.FromArgb(17,19,27), panel=Color.FromArgb(36,34,48), muted=Color.FromArgb(175,176,192);
    Color accent=Color.FromArgb(191,176,255);
    Image art, fallback;
    string title="Spotify is not playing", artist="Open Spotify and play a song", source="Waiting for Spotify", key="";
    bool playing=false, compact=true, theatre=false, lyrics=false, lowPower=true, pinned=true, sessionAvailable=false, onlineLyrics=false;
    double position=0, duration=0;
    DateTime received=DateTime.UtcNow;
    Rectangle previousBounds;
    System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    MediaMonitor monitor=new MediaMonitor();
    MediaSnapshot receivedSnapshot;
    NotifyIcon tray;
    LyricOverlay lyricOverlay;
    Rectangle miniBounds;
    System.Windows.Forms.Timer collapseTimer=new System.Windows.Forms.Timer();
    double lyricOffset=0;
    bool onlineConsent=false, askedOnline=false, promptQueued=false;
    string lyricStatus="Enable online lyrics or load an LRC file";
    bool manualClock=false, manualRunning=false;
    bool canSeek=false, seeking=false, seekHover=false, seekFocused=false;
    double seekPreview=0;
    string seekKey="", seekNotice="";
    System.Windows.Forms.Timer noticeTimer=new System.Windows.Forms.Timer();
    System.Windows.Forms.Timer spotifyTimer=new System.Windows.Forms.Timer();
    bool spotifyWasRunning=true;
    double manualPosition=0;
    DateTime manualAnchor;
    readonly string settingsPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GrooveDesktop","settings.json");
    List<Line> lines=new List<Line>();
    string lyricKey="";
    int frame=0;
    DateTime lastPoll=DateTime.MinValue;
    string fallbackTitle="";
    HashSet<string> requested=new HashSet<string>();
    DateTime nextLyricsRetry=DateTime.MaxValue;
    Dictionary<string,List<Line>> lyricCache=new Dictionary<string,List<Line>>();
    public class Line { public double Time; public string Text; }
    string LyricsCachePath { get { return Path.Combine(Path.GetDirectoryName(settingsPath),"lyrics-cache.json"); } }
    void ReadLyricsCache() {
        try {
            if(!File.Exists(LyricsCachePath)) return;
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,List<Line>>>(File.ReadAllText(LyricsCachePath));
            if(data!=null) foreach(var entry in data) if(entry.Value!=null) lyricCache[entry.Key]=entry.Value;
        } catch {}
    }
    void SaveLyricsCache() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(LyricsCachePath));
            File.WriteAllText(LyricsCachePath,new JavaScriptSerializer().Serialize(lyricCache));
        } catch {}
    }
    static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
    public Groove() {
        ReadSettings();
        ReadLyricsCache();
        Text="Groove Desktop";
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        Size=new Size(300,82);
        var area=Screen.PrimaryScreen.WorkingArea;
        Location=new Point(Math.Max(area.Left,area.Right-Size.Width-24),Math.Max(area.Top,area.Bottom-Size.Height-24));
        BackColor=OverlayColors.Key; TransparencyKey=OverlayColors.Key; Opacity=.90;
        TopMost=true; DoubleBuffered=true; ShowInTaskbar=false;
        miniBounds=Bounds;
        using(var s=Resource("cover.png")) fallback=Image.FromStream(s);
        art=fallback;
        UpdateArtworkStyles();
        timer.Interval=5000;
        timer.Tick+=delegate { frame++; RefreshState(); };
        monitor.Changed=delegate {
            try { if(!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate { if(!IsDisposed) RefreshState(); }); } catch {}
        };
        monitor.SeekFailed=delegate {
            try { if(!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate { ShowSeekNotice("Playback could not be moved"); }); } catch {}
        };
        noticeTimer.Interval=3500;
        noticeTimer.Tick+=delegate { noticeTimer.Stop(); seekNotice=""; Invalidate(); };
        CreateTray();
        lyricOverlay=new LyricOverlay();
        collapseTimer.Interval=500;
        collapseTimer.Tick+=delegate {
            collapseTimer.Stop();
            if(!compact && !ForegroundIsGroove()) CollapsePlayer();
        };
        Deactivate+=delegate { if(!compact) { collapseTimer.Stop(); collapseTimer.Start(); } };
        Move+=delegate { UpdateLyricOverlay(); };
        VisibleChanged+=delegate { UpdateLyricOverlay(); };
        spotifyTimer.Interval=3000;
        spotifyTimer.Tick+=delegate { CheckSpotify(); };
        Shown+=delegate { monitor.Start(); timer.Start(); spotifyTimer.Start(); CheckSpotify(); };
        FormClosed+=delegate { SaveSettings(); timer.Stop(); spotifyTimer.Dispose(); noticeTimer.Dispose(); collapseTimer.Dispose(); lyricOverlay.Dispose(); monitor.Dispose(); tray.Visible=false; tray.Dispose(); DisposeArtworkStyles(); if(art!=fallback) art.Dispose(); fallback.Dispose(); };
        KeyPreview=true;
        KeyDown+=delegate(object o,KeyEventArgs e) {
            if(e.KeyCode==Keys.Escape) { if(theatre) ToggleTheatre(); else Close(); }
            else if(e.KeyCode==Keys.Space) { Command("toggle"); e.SuppressKeyPress=true; }
            else if(seekFocused && canSeek && (e.KeyCode==Keys.Left || e.KeyCode==Keys.Right || e.KeyCode==Keys.Home || e.KeyCode==Keys.End)) {
                double target=e.KeyCode==Keys.Home?0:e.KeyCode==Keys.End?duration:Pos()+(e.KeyCode==Keys.Left?-5:5);
                ApplySeek(key,Math.Max(0,Math.Min(duration,target))); e.SuppressKeyPress=true;
            }
            else if(e.KeyCode==Keys.Left) Command("previous");
            else if(e.KeyCode==Keys.Right) Command("next");
        };
        MouseDown+=ClickAt;
        MouseMove+=SeekMouseMove;
        MouseUp+=SeekMouseUp;
        MouseLeave+=delegate { if(!seeking && seekHover) { seekHover=false; Cursor=Cursors.Default; Invalidate(); } };
        MouseCaptureChanged+=delegate {
            if(!Capture) {
                if(seeking) { seeking=false; Invalidate(); }
                miniDragging=false;
            }
        };
        Resize+=delegate {
            if(compact || theatre) Region=null;
            else if(Width>0 && Height>0) { using(var p=Round(new Rectangle(0,0,Width,Height),20)) Region=new Region(p); }
            UpdateLyricOverlay(); Invalidate();
        };
    }
    class Preferences {
        public bool LowPower=true, Pinned=true, OnlineLyrics=false, OnlineConsent=false, AskedOnline=false, ShowLyrics=true;
        public double LyricOffset=0;
    }
    void ReadSettings() {
        try {
            if(!File.Exists(settingsPath)) return;
            var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(settingsPath));
            if(p==null) return;
            lowPower=p.LowPower; pinned=p.Pinned; onlineConsent=p.OnlineConsent;
            askedOnline=p.AskedOnline || onlineConsent;
            onlineLyrics=p.OnlineLyrics && onlineConsent;
            lyrics=onlineLyrics && p.ShowLyrics;
            lyricOffset=Math.Max(-10,Math.Min(10,p.LyricOffset));
        } catch {}
    }
    void SaveSettings() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            var p=new Preferences { LowPower=lowPower, Pinned=pinned, OnlineLyrics=onlineLyrics,
                OnlineConsent=onlineConsent, AskedOnline=askedOnline, ShowLyrics=lyrics, LyricOffset=lyricOffset };
            File.WriteAllText(settingsPath,new JavaScriptSerializer().Serialize(p));
        } catch {}
    }
    void CreateTray() {
        tray=new NotifyIcon();
        tray.Icon=SystemIcons.Application; tray.Text="Groove Desktop";
        var menu=new ContextMenuStrip();
        menu.Items.Add("Show player",null,delegate { ShowPlayer(); });
        menu.Items.Add("Full-screen lyrics",null,delegate { ShowPlayer(); if(!theatre) ToggleTheatre(); });
        menu.Items.Add("Play / pause",null,delegate { Command("toggle"); });
        menu.Items.Add("Next track",null,delegate { Command("next"); });
        var startup=(ToolStripMenuItem)menu.Items.Add("Start with Windows",null,delegate { ToggleStartup(); });
        menu.Opening+=delegate { startup.Checked=StartupEnabled(); };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit Groove",null,delegate { Close(); });
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate { ShowPlayer(); };
        tray.Visible=true;
    }
    void ShowPlayer() { if(!Visible) Show(); WindowState=FormWindowState.Normal; ExpandPlayer(true); }
    void HideToTray() { if(theatre) ToggleTheatre(); Hide(); UpdateLyricOverlay(); }
    static GraphicsPath Round(Rectangle r,int radius) {
        var p=new GraphicsPath(); int d=radius*2;
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
    }
    static double Number(string s) { double n; return Double.TryParse(s,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)?n:0; }
    void RefreshState() {
        var snapshot=monitor.Latest;
        bool changed=false;
        if(snapshot!=null) {
            sessionAvailable=true;
            canSeek=snapshot.CanSeek && snapshot.Duration>0;
            string k=snapshot.Key;
            if(k!=key) {
                manualClock=false;
                key=k; title=snapshot.Title; artist=snapshot.Artist; source=snapshot.Source;
                if(source.IndexOf("spotify",StringComparison.OrdinalIgnoreCase)>=0) source="Spotify";
                try { using(var ms=new MemoryStream(snapshot.Artwork)) using(var image=Image.FromStream(ms)) { var next=new Bitmap(image); if(art!=fallback) art.Dispose(); art=next; } }
                catch { if(art!=fallback) art.Dispose(); art=fallback; }
                UpdateArtworkStyles();
                duration=snapshot.Duration;
                changed=true;
                if(onlineLyrics || lyricCache.ContainsKey(key)) FetchLyrics();
                else if(source=="Spotify") OfferOnlineLyrics();
            }
            bool np=snapshot.Playing;
            changed=changed || playing!=np || (int)position!=(int)snapshot.Position;
            playing=np; position=snapshot.Position; duration=snapshot.Duration;
            if(changed || receivedSnapshot!=snapshot) { received=DateTime.UtcNow; receivedSnapshot=snapshot; }
        } else {
            sessionAvailable=false;
            canSeek=false;
            if((DateTime.UtcNow-lastPoll).TotalSeconds>=5) {
                lastPoll=DateTime.UtcNow; string t="";
                try { foreach(var p in Process.GetProcessesByName("Spotify")) { using(p) { try { if(p.MainWindowTitle.Contains(" - ")) t=p.MainWindowTitle; } catch {} } } } catch {}
                if(t!=fallbackTitle || key.Length>0 && key!=t) {
                    manualClock=false;
                    fallbackTitle=t; key=t; int sep=t.IndexOf(" - ",StringComparison.Ordinal);
                    title=sep>=0?t.Substring(sep+3):"Spotify is not playing";
                    artist=sep>=0?t.Substring(0,sep):"Open Spotify and play a song";
                    source=sep>=0?"Spotify · media keys":"Waiting for Spotify";
                    playing=sep>=0; position=0; duration=0; received=DateTime.UtcNow;
                    if(art!=fallback) art.Dispose(); art=fallback; changed=true;
                    UpdateArtworkStyles();
                    if(onlineLyrics || lyricCache.ContainsKey(key)) FetchLyrics();
                    else if(sep>=0) OfferOnlineLyrics();
                }
            }
        }
        int interval=manualClock && manualRunning && lyrics?1000:(!sessionAvailable?5000:(!lowPower && playing?250:(lyrics && playing?1000:15000)));
        if(onlineLyrics && key.Length>0 && lyricKey==key && DateTime.UtcNow>=nextLyricsRetry) {
            nextLyricsRetry=DateTime.MaxValue;
            FetchLyrics();
        }
        if(timer.Interval!=interval) timer.Interval=interval;
        UpdateLyricOverlay();
        if(theatre || (lyrics && (playing || manualRunning)) || (!lowPower && playing) || changed) Invalidate();
    }
    void Command(string cmd) {
        if(sessionAvailable && monitor.Send(cmd)) return;
        byte k=cmd=="toggle"?(byte)0xB3:cmd=="next"?(byte)0xB0:(byte)0xB1;
        keybd_event(k,0,0,UIntPtr.Zero); keybd_event(k,0,2,UIntPtr.Zero);
    }
    Rectangle SeekArea() {
        if(theatre) return new Rectangle(Width/4,Height-41,Width/2,25);
        if(compact) return new Rectangle(12,37,276,17);
        return new Rectangle(60,270,556,27);
    }
    double SeekAt(int x) {
        var r=SeekTrack();
        return Math.Max(0,Math.Min(1,(x-r.Left)/(double)Math.Max(1,r.Width)))*duration;
    }
    Rectangle SeekTrack() {
        if(theatre) return new Rectangle(Width/4,Height-29,Width/2,1);
        if(compact) return new Rectangle(17,45,266,1);
        return new Rectangle(65,283,546,1);
    }
    double DisplayPos() { return seeking?seekPreview:Pos(); }
    void ShowSeekNotice(string message) {
        seekNotice=message; noticeTimer.Stop(); noticeTimer.Start(); Invalidate();
    }
    void SeekMouseMove(object sender,MouseEventArgs e) {
        if(MoveMiniDrag()) return;
        bool over=SeekArea().Contains(e.Location);
        if(seeking) {
            seekPreview=SeekAt(e.X); Invalidate(); return;
        }
        if(over!=seekHover) {
            seekHover=over; Cursor=over && canSeek?Cursors.Hand:Cursors.Default; Invalidate();
        }
        if(over && canSeek) { seekPreview=SeekAt(e.X); Invalidate(); }
    }
    void ApplySeek(string track,double target) {
        if(track==key && monitor.SendSeek(track,target)) {
            position=target; received=DateTime.UtcNow; receivedSnapshot=null;
        } else ShowSeekNotice("Playback could not be moved");
        Invalidate();
    }
    void SeekMouseUp(object sender,MouseEventArgs e) {
        if(EndMiniDrag(e)) return;
        if(!seeking || e.Button!=MouseButtons.Left) return;
        double target=SeekAt(e.X); string keyAtStart=seekKey;
        seeking=false; Capture=false;
        ApplySeek(keyAtStart,target);
    }
    void OfferOnlineLyrics() {
        if(askedOnline || promptQueued || !Visible || !IsHandleCreated) return;
        promptQueued=true;
        BeginInvoke((MethodInvoker)delegate {
            promptQueued=false;
            if(askedOnline || IsDisposed || !Visible) return;
            askedOnline=true;
            onlineConsent=MessageBox.Show(this,"Automatically look up synced lyrics on LRCLIB? Song titles and artist names will be sent to LRCLIB. Retrieved lyrics are cached on this computer for offline use.","Spotify lyrics",MessageBoxButtons.YesNo)==DialogResult.Yes;
            onlineLyrics=onlineConsent;
            if(onlineLyrics) { lyrics=true; if(!compact && !theatre) Size=new Size(680,460); UpdateLyricOverlay(); }
            SaveSettings();
            if(onlineLyrics) FetchLyrics();
        });
    }
    void ToggleLyrics() {
        lyrics=!lyrics;
        if(!compact && !theatre) Size=new Size(680,lyrics?460:350);
        if(lyrics && !onlineLyrics) OfferOnlineLyrics();
        if(lyrics && onlineLyrics && key.Length>0) FetchLyrics();
        SaveSettings();
        UpdateLyricOverlay(); Invalidate();
    }
    void ToggleCompact() {
        if(compact) ExpandPlayer(true); else CollapsePlayer();
    }
    void ToggleTheatre() {
        if(compact) ExpandPlayer(true);
        theatre=!theatre;
        if(theatre) { previousBounds=Bounds; Region=null; Bounds=Screen.FromControl(this).Bounds; TopMost=true; }
        else { Bounds=previousBounds; TopMost=pinned; using(var p=Round(new Rectangle(0,0,Width,Height),20)) Region=new Region(p); }
        UpdateLyricOverlay(); Invalidate();
    }
    void LoadLyrics() {
        using(var d=new OpenFileDialog()) {
            d.Filter="Timed lyrics (*.lrc)|*.lrc|All files (*.*)|*.*";
            if(d.ShowDialog(this)!=DialogResult.OK) return;
            var result=new List<Line>();
            try {
                foreach(string row in File.ReadAllLines(d.FileName)) {
                    var matches=Regex.Matches(row,@"\[(\d+):(\d+(?:\.\d+)?)\]");
                    foreach(Match m in matches) result.Add(new Line { Time=Number(m.Groups[1].Value)*60+Number(m.Groups[2].Value), Text=Regex.Replace(row,@"\[\d+:\d+(?:\.\d+)?\]","").Trim() });
                }
                result.Sort((a,b)=>a.Time.CompareTo(b.Time)); lines=result; lyricKey=key; lyrics=true;
                if(!compact && !theatre) Size=new Size(680,460);
                UpdateLyricOverlay();
                Invalidate();
            } catch(Exception ex) { MessageBox.Show(ex.Message,"Lyrics"); }
        }
    }
    static string NormalizeSong(string s) {
        return Regex.Replace((s??"").ToLowerInvariant(),@"[^\p{L}\p{N}]","");
    }
    static string DownloadLyricsJson(string url) {
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="GrooveDesktop/1.1";
        req.Timeout=8000; req.ReadWriteTimeout=8000;
        using(var response=req.GetResponse())
        using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8))
            return reader.ReadToEnd();
    }
    static List<Line> ParseTimedLyrics(string text) {
        var result=new List<Line>();
        foreach(string row in (text??"").Split('\n')) {
            var matches=Regex.Matches(row,@"\[(\d+):(\d+(?:\.\d+)?)\]");
            foreach(Match m in matches) result.Add(new Line {
                Time=Number(m.Groups[1].Value)*60+Number(m.Groups[2].Value),
                Text=Regex.Replace(row,@"\[\d+:\d+(?:\.\d+)?\]","").Trim()
            });
        }
        result.Sort((x,y)=>x.Time.CompareTo(y.Time));
        return result;
    }
    static List<Line> LookupLyrics(string t,string a,double seconds,out string status) {
        var serializer=new JavaScriptSerializer();
        string query="track_name="+Uri.EscapeDataString(t)+"&artist_name="+Uri.EscapeDataString(a);
        string exact="https://lrclib.net/api/get?"+query;
        if(seconds>0) exact+="&duration="+Math.Round(seconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        try {
            var item=serializer.Deserialize<Dictionary<string,object>>(DownloadLyricsJson(exact));
            object value;
            if(item.TryGetValue("syncedLyrics",out value) && value!=null) {
                var parsed=ParseTimedLyrics(value.ToString());
                if(parsed.Count>0) { status=""; return parsed; }
            }
        } catch(WebException e) {
            var response=e.Response as HttpWebResponse;
            if(response==null || response.StatusCode!=HttpStatusCode.NotFound) { status="Cannot reach LRCLIB. Check your connection."; return new List<Line>(); }
            response.Dispose();
        } catch { status="Could not read the lyrics response."; return new List<Line>(); }
        try {
            var items=serializer.Deserialize<List<Dictionary<string,object>>>(DownloadLyricsJson("https://lrclib.net/api/search?"+query));
            List<Line> best=null;
            double bestScore=Double.MaxValue;
            foreach(var item in items) {
                object name,artistName,words,length;
                if(!item.TryGetValue("trackName",out name) || !item.TryGetValue("artistName",out artistName) ||
                   !item.TryGetValue("syncedLyrics",out words) || words==null) continue;
                if(NormalizeSong(name.ToString())!=NormalizeSong(t) || NormalizeSong(artistName.ToString())!=NormalizeSong(a)) continue;
                double delta=0;
                if(seconds>0 && item.TryGetValue("duration",out length) && length!=null) delta=Math.Abs(Number(length.ToString())-seconds);
                if(delta>10 || delta>=bestScore) continue;
                var parsed=ParseTimedLyrics(words.ToString());
                if(parsed.Count>0) { best=parsed; bestScore=delta; }
            }
            status=best==null?"No matching synced lyrics found.":"";
            return best??new List<Line>();
        } catch { status="Cannot reach LRCLIB. Check your connection."; return new List<Line>(); }
    }
    void FetchLyrics() {
        string k=key, t=title, a=artist;
        nextLyricsRetry=DateTime.MaxValue;
        double seconds=duration;
        if(k.Length==0 || t.Length==0 || a.Length==0) { lyricStatus="Waiting for song and artist information."; Invalidate(); return; }
        if(lyricCache.ContainsKey(k)) { lines=lyricCache[k]; lyricKey=k; lyricStatus=""; Invalidate(); return; }
        if(!requested.Add(k)) return;
        lyricStatus="Searching LRCLIB…"; lines=new List<Line>(); lyricKey=k; Invalidate();
        ThreadPool.QueueUserWorkItem(delegate {
            string status;
            List<Line> result;
            try { result=LookupLyrics(t,a,seconds,out status); }
            catch { result=new List<Line>(); status="Could not look up lyrics."; }
            try { BeginInvoke((MethodInvoker)delegate {
                requested.Remove(k);
                if(result.Count>0) {
                    if(lyricCache.Count>=100 && !lyricCache.ContainsKey(k)) lyricCache.Clear();
                    lyricCache[k]=result;
                    SaveLyricsCache();
                }
                if(key==k) {
                    lines=result; lyricKey=k; lyricStatus=status;
                    if(status=="Cannot reach LRCLIB. Check your connection.")
                        nextLyricsRetry=DateTime.UtcNow.AddSeconds(30);
                    UpdateLyricOverlay(); Invalidate();
                }
            }); } catch {}
        });
    }
    void ExportSnapshot() {
        using(var d=new SaveFileDialog()) {
            d.Filter="PNG image (*.png)|*.png"; d.FileName="Groove-lock-screen.png";
            if(d.ShowDialog(this)!=DialogResult.OK) return;
            var size=Screen.PrimaryScreen.Bounds.Size;
            using(var bmp=new Bitmap(size.Width,size.Height))
            using(var g=Graphics.FromImage(bmp)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var b=new LinearGradientBrush(new Rectangle(Point.Empty,size),Color.FromArgb(48,30,67),bg,90f)) g.FillRectangle(b,0,0,size.Width,size.Height);
                Center(g,DateTime.Now.ToString("HH:mm"),new Rectangle(0,size.Height/10,size.Width,100),72,Color.White,FontStyle.Regular);
                Center(g,Short(title+"  ·  "+artist,85),new Rectangle(30,size.Height/2,size.Width-60,55),24,accent,FontStyle.Regular);
                string line="";
                if(lyricKey==key) foreach(var l in lines) { if(l.Time>Pos()+lyricOffset) break; line=l.Text; }
                Center(g,line,new Rectangle(40,size.Height/2+60,size.Width-80,100),32,Color.White,FontStyle.Bold);
                bmp.Save(d.FileName,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
    void ShowPlayerMenu() {
        if(compact && !theatre) ExpandPlayer(true);
        var m=new ContextMenuStrip();
        m.Items.Add("Full-screen lyrics view",null,delegate { ToggleTheatre(); });
        m.Items.Add(compact?"Expand player":"Compact player",null,delegate { ToggleCompact(); });
        m.Items.Add("Load LRC lyrics…",null,delegate { LoadLyrics(); });
        var online=(ToolStripMenuItem)m.Items.Add("Look up lyrics on LRCLIB",null,delegate {
            if(!onlineLyrics && !onlineConsent && MessageBox.Show(this,"Send song titles and artist names to LRCLIB to look up synchronized lyrics? Retrieved lyrics are cached locally for offline use.","Online lyrics",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            if(!onlineLyrics) { onlineConsent=true; askedOnline=true; }
            onlineLyrics=!onlineLyrics;
            if(onlineLyrics) {
                lyrics=true; if(!compact && !theatre) Size=new Size(680,460); UpdateLyricOverlay();
                requested.Clear(); FetchLyrics();
            }
            SaveSettings();
        });
        online.Checked=onlineLyrics;
        m.Items.Add("Retry lyric lookup",null,delegate {
            if(onlineLyrics) { lyricCache.Remove(key); requested.Remove(key); FetchLyrics(); }
            else OfferOnlineLyrics();
        });
        var timing=new ToolStripMenuItem("Lyrics timing ("+lyricOffset.ToString("+0.0;-0.0;0.0")+" s)");
        timing.DropDownItems.Add("Earlier by 0.5 s",null,delegate { lyricOffset=Math.Min(10,lyricOffset+0.5); SaveSettings(); Invalidate(); });
        timing.DropDownItems.Add("Later by 0.5 s",null,delegate { lyricOffset=Math.Max(-10,lyricOffset-0.5); SaveSettings(); Invalidate(); });
        timing.DropDownItems.Add("Reset timing",null,delegate { lyricOffset=0; SaveSettings(); Invalidate(); });
        m.Items.Add(timing);
        m.Items.Add("Export lock-screen image…",null,delegate { ExportSnapshot(); });
        var startup=(ToolStripMenuItem)m.Items.Add("Start with Windows",null,delegate { ToggleStartup(); });
        startup.Checked=StartupEnabled();
        if(!sessionAvailable && key.Length>0) {
            m.Items.Add("Start lyric timer from beginning",null,delegate {
                manualClock=true; manualRunning=true; manualPosition=0; manualAnchor=DateTime.UtcNow;
                lyrics=true; if(!compact && !theatre) Size=new Size(680,460); RefreshState(); Invalidate();
            });
            if(manualClock) m.Items.Add(manualRunning?"Pause lyric timer":"Resume lyric timer",null,delegate {
                manualPosition=Pos(); manualRunning=!manualRunning; manualAnchor=DateTime.UtcNow; RefreshState();
            });
        }
        m.Items.Add("Playback status…",null,delegate {
            string detail=sessionAvailable?"Windows playback timing is available.":
                monitor.Status+". Spotify window titles may provide song names without timing. Use the lyric timer from the menu if needed.";
            MessageBox.Show(this,detail,"Playback status");
        });
        m.Items.Add(lyrics?"Hide lyrics":"Show lyrics",null,delegate { ToggleLyrics(); });
        var pin=(ToolStripMenuItem)m.Items.Add("Pin expanded player",null,delegate { pinned=!pinned; TopMost=compact || pinned; SaveSettings(); });
        pin.Checked=pinned;
        var power=m.Items.Add("Low power mode",null,delegate { lowPower=!lowPower; SaveSettings(); RefreshState(); Invalidate(); });
        ((ToolStripMenuItem)power).Checked=lowPower;
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Hide to system tray",null,delegate { HideToTray(); });
        m.Items.Add("Exit Groove",null,delegate { Close(); });
        m.Show(Cursor.Position);
    }
    void ClickAt(object sender,MouseEventArgs e) {
        if(e.Button==MouseButtons.Right) { ShowPlayerMenu(); return; }
        if(e.Button!=MouseButtons.Left) return;
        if(SeekArea().Contains(e.Location)) {
            if(!canSeek) { ShowSeekNotice("Seeking unavailable for this player"); return; }
            seekFocused=true; seekKey=key; seekPreview=SeekAt(e.X); seeking=true; Capture=true; Invalidate(); return;
        }
        seekFocused=false;
        int x=e.X,y=e.Y;
        if(theatre) {
            if(y<70 && x>Width-100) { ToggleTheatre(); return; }
            if(y>Height-130) { Command(x<Width/2-35?"previous":x>Width/2+35?"next":"toggle"); return; }
            return;
        }
        if(compact) {
            if(y<=35) {
                if(x>=256) { ExpandPlayer(true); return; }
                if(x>=212) { ShowPlayerMenu(); return; }
                if(x>=125 && x<163) { Command("next"); return; }
                if(x>=81 && x<121) { Command("toggle"); return; }
                if(x>=37 && x<79) { Command("previous"); return; }
            }
            BeginMiniDrag(); return;
        } else {
            if(y<44 && x>642) { Close(); return; }
            if(y<44 && x>600) { ShowPlayerMenu(); return; }
            if(y<44 && x>560) { pinned=!pinned; TopMost=pinned; Invalidate(); return; }
            if(y>210 && y<255 && x>300) {
                if(x<375) ToggleLyrics();
                else if(x<480) ToggleCompact();
                return;
            }
            if(y>294 && y<346) {
                if(x>245 && x<308) Command("previous");
                else if(x>=308 && x<372) Command("toggle");
                else if(x>=372 && x<435) Command("next");
                else if(x>590) ShowPlayerMenu();
                return;
            }
        }
        ReleaseCapture(); SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
    }
    void Fill(Graphics g,Rectangle r,Color color,int radius) {
        if(r.Width<2 || r.Height<2) return;
        using(var path=Round(r,Math.Min(radius,Math.Min(r.Width,r.Height)/2)))
        using(var b=new SolidBrush(color)) g.FillPath(b,path);
    }
    void TextAt(Graphics g,string text,float x,float y,float size,Color color,FontStyle style) {
        using(var f=new Font("Segoe UI",size,style,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color)) g.DrawString(text??"",f,b,x,y,StringFormat.GenericTypographic);
    }
    void Center(Graphics g,string text,Rectangle r,float size,Color color,FontStyle style) {
        using(var f=new Font("Segoe UI",size,style,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))
        using(var sf=new StringFormat()) {
            sf.Alignment=StringAlignment.Center; sf.LineAlignment=StringAlignment.Center;
            sf.Trimming=StringTrimming.EllipsisCharacter; g.DrawString(text??"",f,b,r,sf);
        }
    }
    string Short(string t,int n) { return t==null?"":t.Length<=n?t:t.Substring(0,n-1)+"…"; }
    double Pos() {
        if(manualClock) return Math.Max(0,manualPosition+(manualRunning?(DateTime.UtcNow-manualAnchor).TotalSeconds:0));
        double p=Math.Max(0,position+(playing && sessionAvailable?(DateTime.UtcNow-received).TotalSeconds:0));
        return duration>0?Math.Min(duration,p):p;
    }
    string Clock(double s) { return ((int)s/60)+":"+((int)s%60).ToString("00"); }
    [STAThread] static void Main() {
        bool firstInstance;
        using(var instance=new Mutex(true,@"Local\GrooveDesktop",out firstInstance)) {
        if(!firstInstance) return;
        // The Framework compiler can otherwise select an older TLS default.
        ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
#if SENTRY
        string dsn=Environment.GetEnvironmentVariable("SENTRY_DSN");
        if(!String.IsNullOrWhiteSpace(dsn)) {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using(Sentry.SentrySdk.Init(options => {
                options.Dsn=dsn;
                options.IsGlobalModeEnabled=true;
                options.SendDefaultPii=false;
                options.TracesSampleRate=0.1;
                options.Release="groove-desktop@1.4.1";
            })) {
                if(Environment.GetEnvironmentVariable("GROOVE_SENTRY_TEST")=="1") {
                    Sentry.SentrySdk.CaptureMessage("Groove Sentry setup test");
                    Sentry.SentrySdk.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                    return;
                }
                var startup=Sentry.SentrySdk.StartTransaction("Groove startup", "ui.load");
                Groove form;
                try {
                    form=new Groove();
                    startup.Finish();
                } catch(Exception ex) {
                    startup.Finish(ex);
                    throw;
                }
                Application.Run(form);
            }
            return;
        }
#endif
        Application.Run(new Groove());
        }
    }
}
