// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;

static class OverlayColors {
    public static readonly Color Key=Color.FromArgb(1,2,3);
}

partial class Groove {
    void CheckSpotify() {
        bool running=false;
        try {
            foreach(var p in Process.GetProcessesByName("Spotify")) { running=true; p.Dispose(); }
        } catch { return; }
        if(running==spotifyWasRunning) return;
        spotifyWasRunning=running;
        if(running) { if(!Visible) Show(); }
        else { if(theatre) ToggleTheatre(); if(!compact) CollapsePlayer(); Hide(); }
    }
    bool miniDragging;
    Point miniDragPointer;
    Rectangle miniDragBounds;
    void BeginMiniDrag() {
        miniDragging=true; miniDragPointer=Cursor.Position; miniDragBounds=Bounds; Capture=true;
    }
    bool MoveMiniDrag() {
        if(!miniDragging) return false;
        var p=Cursor.Position;
        var area=Screen.FromPoint(p).WorkingArea;
        int x=Math.Max(area.Left,Math.Min(area.Right-Width,miniDragBounds.X+p.X-miniDragPointer.X));
        int y=Math.Max(area.Top,Math.Min(area.Bottom-Height,miniDragBounds.Y+p.Y-miniDragPointer.Y));
        Location=new Point(x,y); miniBounds=Bounds;
        return true;
    }
    bool EndMiniDrag(MouseEventArgs e) {
        if(!miniDragging || e.Button!=MouseButtons.Left) return false;
        miniDragging=false; Capture=false; miniBounds=Bounds; return true;
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    readonly uint ownProcess=(uint)Process.GetCurrentProcess().Id;
    bool ForegroundIsGroove() {
        uint process;
        GetWindowThreadProcessId(GetForegroundWindow(),out process);
        return process==ownProcess;
    }
    protected override bool ShowWithoutActivation { get { return compact || base.ShowWithoutActivation; } }
    protected override void WndProc(ref Message m) {
        if(compact && !theatre && m.Msg==0x21) { m.Result=(IntPtr)3; return; }
        base.WndProc(ref m);
    }
    void ExpandPlayer(bool activate) {
        if(!compact) { if(activate) { BringToFront(); Activate(); } return; }
        miniBounds=Bounds;
        compact=false;
        if(lyricOverlay!=null) lyricOverlay.Hide();
        TransparencyKey=Color.Empty; BackColor=bg; Opacity=1;
        TopMost=pinned;
        var area=Screen.FromRectangle(miniBounds).WorkingArea;
        int w=680,h=lyrics?460:350;
        int x=Math.Max(area.Left,Math.Min(miniBounds.Right-w,area.Right-w));
        int y=Math.Max(area.Top,Math.Min(miniBounds.Bottom-h,area.Bottom-h));
        Bounds=new Rectangle(x,y,w,h);
        using(var p=Round(new Rectangle(0,0,Width,Height),20)) Region=new Region(p);
        if(activate) { BringToFront(); Activate(); Focus(); }
        Invalidate();
    }
    void CollapsePlayer() {
        if(compact) return;
        if(theatre) ToggleTheatre();
        compact=true;
        seeking=false; seekHover=false; seekFocused=false; Cursor=Cursors.Default;
        Region=null; BackColor=OverlayColors.Key; TransparencyKey=OverlayColors.Key; Opacity=.90;
        TopMost=true;
        var area=Screen.FromRectangle(miniBounds).WorkingArea;
        int x=Math.Max(area.Left,Math.Min(miniBounds.X,area.Right-300));
        int y=Math.Max(area.Top+60,Math.Min(miniBounds.Y,area.Bottom-82));
        Bounds=new Rectangle(x,y,300,82);
        miniBounds=Bounds;
        UpdateLyricOverlay(); Invalidate();
    }
    void UpdateLyricOverlay() {
        if(lyricOverlay==null || lyricOverlay.IsDisposed) return;
        if(!compact || theatre || !Visible || !lyrics || lyricKey!=key ||
            lines.Count==0 || (!sessionAvailable && !manualClock)) { lyricOverlay.Hide(); return; }
        double t=Pos()+lyricOffset;
        string text="";
        foreach(var line in lines) { if(line.Time>t) break; text=line.Text; }
        if(String.IsNullOrWhiteSpace(text)) { lyricOverlay.Hide(); return; }
        var area=Screen.FromRectangle(Bounds).WorkingArea;
        int w=340,h=58;
        int x=Math.Max(area.Left,Math.Min(Bounds.Left+(Width-w)/2,area.Right-w));
        int y=Bounds.Top-h-3;
        if(y<area.Top) y=Math.Min(area.Bottom-h,Bounds.Bottom+3);
        lyricOverlay.SetLine(text,new Rectangle(x,y,w,h));
        if(!lyricOverlay.Visible) lyricOverlay.Show(this);
    }
    void DrawMini(Graphics g) {
        g.Clear(OverlayColors.Key);
        using(var p=Round(new Rectangle(5,3,290,31),15))
        using(var b=new SolidBrush(Color.FromArgb(37,34,49))) g.FillPath(b,p);
        Stroke(g,new Rectangle(5,3,290,31),Alpha(Color.White,43),15);
        using(var b=new SolidBrush(muted)) {
            for(int y=13;y<=22;y+=4) { g.FillEllipse(b,13,y,2,2); g.FillEllipse(b,18,y,2,2); }
        }
        MiniButton(g,58,"prev",false); MiniButton(g,101,playing?"pause":"play",true);
        MiniButton(g,144,"next",false); MiniButton(g,232,"more",false);
        MiniButton(g,274,"expand",false);
        using(var p=Round(new Rectangle(10,39,280,13),6))
        using(var b=new SolidBrush(Color.FromArgb(36,34,49))) g.FillPath(b,p);
        DrawSeekBar(g); DrawSeekOverlay(g);
        Fill(g,new Rectangle(10,55,280,24),Color.FromArgb(37,34,49),11);
        Fit(g,title,new Rectangle(20,55,260,24),13,Color.White,FontStyle.Regular);
    }
    void MiniButton(Graphics g,int x,string icon,bool primary) {
        if(primary) {
            using(var b=new SolidBrush(accent)) g.FillEllipse(b,x-12,7,24,24);
        }
        Glyph(g,icon,x,19,primary?bg:Color.White,.72f);
    }
}

// Lyrics are a separate, click-through window so text never blocks the app underneath.
sealed class LyricOverlay : Form {
    string line="";
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            var cp=base.CreateParams;
            cp.ExStyle|=0x20|0x80000|0x08000000|0x80;
            return cp;
        }
    }
    public LyricOverlay() {
        FormBorderStyle=FormBorderStyle.None;
        BackColor=OverlayColors.Key; TransparencyKey=OverlayColors.Key;
        ShowInTaskbar=false; TopMost=true; DoubleBuffered=true;
    }
    public void SetLine(string text,Rectangle bounds) {
        if(Bounds!=bounds) Bounds=bounds;
        if(line!=text) { line=text; Invalidate(); }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.Clear(OverlayColors.Key); g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=new GraphicsPath())
        using(var sf=new StringFormat()) {
            sf.Alignment=StringAlignment.Center; sf.LineAlignment=StringAlignment.Center;
            sf.Trimming=StringTrimming.EllipsisWord;
            var rect=new RectangleF(8,2,ClientSize.Width-16,ClientSize.Height-4);
            float size=line.Length>55?16:20;
            path.AddString(line,FontFamily.GenericSansSerif,(int)FontStyle.Bold,size,rect,sf);
            using(var shadow=new Pen(Color.FromArgb(190,14,13,21),4)) {
                shadow.LineJoin=LineJoin.Round; g.DrawPath(shadow,path);
            }
            using(var fill=new SolidBrush(Color.White)) g.FillPath(fill,path);
        }
    }
}
