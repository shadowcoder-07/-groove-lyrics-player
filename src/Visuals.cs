// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Groove {
    Bitmap backdrop, vinyl;
    Color glow=Color.FromArgb(110,82,155);
    static int ByteValue(double x) { return (int)Math.Max(0,Math.Min(255,x)); }
    static Color Blend(Color a,Color b,double t) {
        t=Math.Max(0,Math.Min(1,t));
        return Color.FromArgb(ByteValue(a.R+(b.R-a.R)*t),ByteValue(a.G+(b.G-a.G)*t),ByteValue(a.B+(b.B-a.B)*t));
    }
    static Color Alpha(Color c,int a) { return Color.FromArgb(a,c.R,c.G,c.B); }
    void DisposeArtworkStyles() {
        if(backdrop!=null) backdrop.Dispose();
        if(vinyl!=null) vinyl.Dispose();
        backdrop=null; vinyl=null;
    }
    void UpdateArtworkStyles() {
        if(backdrop!=null) backdrop.Dispose();
        using(var tiny=new Bitmap(16,10))
        using(var g=Graphics.FromImage(tiny)) {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(art,0,0,16,10);
            double r=0,b=0,green=0,weight=0;
            for(int y=0;y<10;y++) for(int x=0;x<16;x++) {
                var c=tiny.GetPixel(x,y);
                double w=0.3+(Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B)))/100.0;
                r+=c.R*w; green+=c.G*w; b+=c.B*w; weight+=w;
            }
            var tone=Color.FromArgb(ByteValue(r/weight),ByteValue(green/weight),ByteValue(b/weight));
            glow=Blend(tone,Color.FromArgb(91,70,139),0.22);
            accent=Blend(tone,Color.White,0.65);
            if(accent.GetBrightness()<0.68f) accent=Blend(accent,Color.White,0.35);
            using(var blurred=new Bitmap(340,230,PixelFormat.Format24bppRgb)) {
                using(var bgGraphics=Graphics.FromImage(blurred)) {
                    bgGraphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    bgGraphics.DrawImage(tiny,0,0,340,230);
                }
                backdrop=new Bitmap(340,230,PixelFormat.Format24bppRgb);
                var random=new Random(41);
                var rect=new Rectangle(0,0,340,230);
                var src=blurred.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                var dst=backdrop.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb);
                try {
                byte[] input=new byte[src.Stride*230], output=new byte[dst.Stride*230];
                Marshal.Copy(src.Scan0,input,0,input.Length);
                for(int y=0;y<230;y++) for(int x=0;x<340;x++) {
                    double nx=x/340.0, ny=y/230.0;
                    int i=y*src.Stride+x*3;
                    Color sample=Color.FromArgb(input[i+2],input[i+1],input[i]);
                    double light=Math.Exp(-((nx-0.20)*(nx-0.20)*7+(ny-0.18)*(ny-0.18)*5));
                    double edge=Math.Min(1,Math.Sqrt((nx-.5)*(nx-.5)+(ny-.45)*(ny-.45)));
                    Color c=Blend(Color.FromArgb(15,17,25),sample,0.21+light*.18);
                    c=Blend(c,glow,light*.17);
                    double shade=1-edge*.22;
                    int noise=random.Next(-2,3);
                    int j=y*dst.Stride+x*3;
                    output[j]= (byte)ByteValue(c.B*shade+noise);
                    output[j+1]=(byte)ByteValue(c.G*shade+noise);
                    output[j+2]=(byte)ByteValue(c.R*shade+noise);
                }
                Marshal.Copy(output,0,dst.Scan0,output.Length);
                } finally { blurred.UnlockBits(src); backdrop.UnlockBits(dst); }
            }
        }
        if(vinyl==null) MakeVinyl();
    }
    void MakeVinyl() {
        const int size=224;
        vinyl=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
            double dx=x-111.5,dy=y-111.5,rad=Math.Sqrt(dx*dx+dy*dy);
            if(rad>110.5) { vinyl.SetPixel(x,y,Color.Transparent); continue; }
            double angle=Math.Atan2(dy,dx);
            double reflection=Math.Pow(Math.Abs(Math.Cos(angle+0.72)),16);
            double secondary=Math.Pow(Math.Abs(Math.Cos(angle-0.74)),35);
            double groove=(Math.Sin(rad*3.3)+Math.Sin(rad*1.15)*.65)*2.7;
            double v=17+reflection*39+secondary*14+groove;
            if(rad>108.7) v+=23;
            vinyl.SetPixel(x,y,Color.FromArgb(255,ByteValue(v),ByteValue(v+1),ByteValue(v+7)));
        }
    }
    void Stroke(Graphics g,Rectangle rect,Color color,int radius) {
        using(var p=Round(rect,radius))
        using(var pen=new Pen(color,1)) g.DrawPath(pen,p);
    }
    void Glass(Graphics g,Rectangle r,int radius,int opacity) {
        using(var path=Round(r,radius)) {
            using(var brush=new LinearGradientBrush(r,Color.FromArgb(opacity,255,255,255),Color.FromArgb(12,255,255,255),90f))
                g.FillPath(brush,path);
            using(var pen=new Pen(Color.FromArgb(38,255,255,255))) g.DrawPath(pen,path);
        }
    }
    void Artwork(Graphics g,Rectangle r,int radius) {
        for(int n=8;n>=1;n--) {
            using(var p=Round(new Rectangle(r.X-n/2,r.Y+n/2,r.Width+n,r.Height+n),radius+2))
            using(var b=new SolidBrush(Color.FromArgb(7,0,0,0))) g.FillPath(b,p);
        }
        using(var path=Round(r,radius)) {
            var saved=g.Save(); g.SetClip(path);
            g.DrawImage(art,r);
            using(var sheen=new LinearGradientBrush(r,Color.FromArgb(22,255,255,255),Color.FromArgb(0,255,255,255),110f))
                g.FillRectangle(sheen,r);
            g.Restore(saved);
            using(var pen=new Pen(Color.FromArgb(72,255,255,255))) g.DrawPath(pen,path);
        }
    }
    void Record(Graphics g,int x,int y,int radius) {
        using(var b=new SolidBrush(Color.FromArgb(65,0,0,0))) g.FillEllipse(b,x-radius-2,y-radius+5,radius*2+4,radius*2+4);
        g.DrawImage(vinyl,x-radius,y-radius,radius*2,radius*2);
        int r=radius/3;
        using(var path=new GraphicsPath()) {
            path.AddEllipse(x-r,y-r,r*2,r*2);
            var saved=g.Save(); g.SetClip(path);
            g.DrawImage(art,x-r,y-r,r*2,r*2);
            using(var b=new SolidBrush(Color.FromArgb(45,0,0,0))) g.FillRectangle(b,x-r,y-r,r*2,r*2);
            g.Restore(saved);
            using(var pen=new Pen(Color.FromArgb(85,255,255,255))) g.DrawPath(pen,path);
        }
        using(var b=new SolidBrush(Color.FromArgb(220,220,210))) g.FillEllipse(b,x-3,y-3,6,6);
        using(var b=new SolidBrush(bg)) g.FillEllipse(b,x-1,y-1,2,2);
    }
    void Tonearm(Graphics g) {
        // A small metal arm rests above the outer grooves.
        using(var shadow=new Pen(Color.FromArgb(105,0,0,0),5)) {
            shadow.StartCap=LineCap.Round; shadow.EndCap=LineCap.Round; shadow.LineJoin=LineJoin.Round;
            g.DrawLines(shadow,new Point[]{new Point(273,81),new Point(276,105),new Point(256,138)});
        }
        using(var rim=new SolidBrush(Color.FromArgb(230,35,36,45))) g.FillEllipse(rim,263,69,18,18);
        using(var metal=new LinearGradientBrush(new Rectangle(265,71,14,14),
            Color.FromArgb(195,201,213),Color.FromArgb(81,86,103),65f))
            g.FillEllipse(metal,265,71,14,14);
        using(var b=new SolidBrush(Color.FromArgb(78,83,98))) g.FillEllipse(b,269,75,6,6);
        var arm=new Point[]{new Point(272,81),new Point(274,102),new Point(255,134)};
        using(var p=new Pen(Color.FromArgb(105,112,132),3.6f)) {
            p.StartCap=LineCap.Round; p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round; g.DrawLines(p,arm);
        }
        using(var p=new Pen(Color.FromArgb(212,216,224),1.1f)) {
            p.StartCap=LineCap.Round; p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round; g.DrawLines(p,arm);
        }
        var saved=g.Save();
        g.TranslateTransform(254,137); g.RotateTransform(29);
        using(var b=new SolidBrush(Color.FromArgb(73,76,91))) g.FillRectangle(b,-3,-5,6,13);
        using(var b=new SolidBrush(Color.FromArgb(176,181,197))) g.FillRectangle(b,-2,-5,3,10);
        g.Restore(saved);
    }
    void Glyph(Graphics g,string icon,int x,int y,Color color,float scale=1f) {
        var saved=g.Save();
        g.TranslateTransform(x,y); g.ScaleTransform(scale,scale);
        using(var pen=new Pen(color,1.65f))
        using(var brush=new SolidBrush(color)) {
            pen.StartCap=LineCap.Round; pen.EndCap=LineCap.Round; pen.LineJoin=LineJoin.Round;
            switch(icon) {
                case "play": g.FillPolygon(brush,new Point[]{new Point(-5,-8),new Point(8,0),new Point(-5,8)}); break;
                case "pause": g.FillRectangle(brush,-6,-8,4,16); g.FillRectangle(brush,2,-8,4,16); break;
                case "next": g.FillPolygon(brush,new Point[]{new Point(-8,-7),new Point(3,0),new Point(-8,7)}); g.DrawLine(pen,6,-7,6,7); break;
                case "prev": g.FillPolygon(brush,new Point[]{new Point(8,-7),new Point(-3,0),new Point(8,7)}); g.DrawLine(pen,-6,-7,-6,7); break;
                case "close": g.DrawLine(pen,-5,-5,5,5); g.DrawLine(pen,5,-5,-5,5); break;
                case "more": for(int i=-1;i<=1;i++) g.FillEllipse(brush,i*6-1.5f,-1.5f,3,3); break;
                case "pin": g.DrawEllipse(pen,-6,-6,12,12); g.FillEllipse(brush,-2,-2,4,4); break;
                case "lyrics": g.DrawLine(pen,-7,-5,7,-5); g.DrawLine(pen,-7,0,5,0); g.DrawLine(pen,-7,5,1,5); break;
                case "compact": g.DrawRectangle(pen,-7,-6,14,12); g.DrawRectangle(pen,0,0,5,4); break;
                case "expand":
                    g.DrawLine(pen,-7,-2,-7,-7); g.DrawLine(pen,-7,-7,-2,-7);
                    g.DrawLine(pen,2,7,7,7); g.DrawLine(pen,7,7,7,2);
                    g.DrawLine(pen,-6,-6,-1,-1); g.DrawLine(pen,1,1,6,6); break;
                case "brand": g.DrawEllipse(pen,-9,-9,18,18); g.DrawEllipse(pen,-5,-5,10,10); g.FillEllipse(brush,-1.5f,-1.5f,3,3); break;
            }
        }
        g.Restore(saved);
    }
    void ControlDisc(Graphics g,int x,int y,string icon,bool main) {
        int r=main?23:18;
        if(main) {
            using(var b=new LinearGradientBrush(new Rectangle(x-r,y-r,r*2,r*2),Blend(accent,Color.White,.22),accent,90f))
                g.FillEllipse(b,x-r,y-r,r*2,r*2);
            using(var pen=new Pen(Alpha(Color.White,110))) g.DrawEllipse(pen,x-r,y-r,r*2,r*2);
        } else Glass(g,new Rectangle(x-r,y-r,r*2,r*2),r-1,22);
        Glyph(g,icon,x,y,main?bg:Color.White,main?1.05f:.83f);
    }
    void Fit(Graphics g,string text,Rectangle r,float size,Color color,FontStyle style) {
        using(var f=new Font("Segoe UI",size,style,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))
        using(var sf=new StringFormat()) {
            sf.FormatFlags=StringFormatFlags.NoWrap; sf.Trimming=StringTrimming.EllipsisCharacter;
            sf.LineAlignment=StringAlignment.Center; g.DrawString(text??"",f,b,r,sf);
        }
    }
    void DrawSeekBar(Graphics g) {
        var r=SeekTrack();
        int thickness=compact?2:4;
        using(var p=new Pen(Alpha(Color.White,55),thickness)) {
            p.StartCap=LineCap.Round; p.EndCap=LineCap.Round;
            g.DrawLine(p,r.Left,r.Top,r.Right,r.Top);
        }
        if(duration<=0) return;
        int end=r.Left+(int)(r.Width*Math.Max(0,Math.Min(1,DisplayPos()/duration)));
        using(var p=new Pen(accent,thickness)) {
            p.StartCap=LineCap.Round; p.EndCap=LineCap.Round;
            if(end>r.Left) g.DrawLine(p,r.Left,r.Top,end,r.Top);
        }
        int knob=seeking?7:seekHover && canSeek?6:4;
        using(var b=new SolidBrush(canSeek?Color.White:muted))
            g.FillEllipse(b,end-knob,r.Top-knob,knob*2,knob*2);
    }
    void DrawSeekOverlay(Graphics g) {
        if(seeking || (seekHover && canSeek)) {
            var r=SeekTrack();
            int x=r.Left+(int)(r.Width*(duration>0?seekPreview/duration:0));
            int y=theatre?Height-130:compact?2:247;
            int left=Math.Max(5,Math.Min(Width-67,x-31));
            var box=new Rectangle(left,y,62,25);
            using(var p=Round(box,11))
            using(var b=new SolidBrush(Color.FromArgb(235,31,30,43))) g.FillPath(b,p);
            Stroke(g,box,Alpha(Color.White,65),11);
            Center(g,Clock(seekPreview),box,13,Color.White,FontStyle.Bold);
        }
        if(seekNotice.Length>0) {
            var box=new Rectangle(12,theatre?65:compact?3:50,Math.Min(Width-24,330),30);
            using(var p=Round(box,13))
            using(var b=new SolidBrush(Color.FromArgb(235,35,32,46))) g.FillPath(b,p);
            Center(g,seekNotice,box,12,Color.White,FontStyle.Regular);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if(compact && !theatre) { DrawMini(g); return; }
        g.Clear(bg);
        if(backdrop!=null) g.DrawImage(backdrop,ClientRectangle);
        if(theatre) { DrawTheatre(g); DrawSeekOverlay(g); return; }
        Glyph(g,"brand",26,24,accent,1.05f);
        TextAt(g,"Groove",45,10,22,Color.White,FontStyle.Bold);
        Fit(g,"DESKTOP",new Rectangle(126,13,82,23),10,muted,FontStyle.Bold);
        Glyph(g,"pin",584,24,pinned?accent:muted,.85f);
        Glyph(g,"more",624,24,muted,1f);
        Glyph(g,"close",659,24,muted,.85f);
        Glass(g,new Rectangle(12,49,656,215),21,20);
        Record(g,194,156,100);
        Artwork(g,new Rectangle(34,87,144,144),6);
        Tonearm(g);
        using(var b=new SolidBrush(accent)) g.FillEllipse(b,313,75,6,6);
        Fit(g,playing?"NOW PLAYING":"PLAYER",new Rectangle(326,65,230,25),11,accent,FontStyle.Bold);
        Fit(g,title,new Rectangle(310,92,340,48),30,Color.White,FontStyle.Bold);
        Fit(g,artist,new Rectangle(310,140,340,27),17,muted,FontStyle.Regular);
        int chipWidth=Math.Min(320,Math.Max(100,source.Length*7+31));
        Glass(g,new Rectangle(310,178,chipWidth,28),13,22);
        using(var b=new SolidBrush(source.IndexOf("Spotify",StringComparison.OrdinalIgnoreCase)>=0?Color.FromArgb(66,211,125):accent))
            g.FillEllipse(b,320,188,7,7);
        Fit(g,source,new Rectangle(333,179,chipWidth-25,26),12,Color.White,FontStyle.Regular);
        Glass(g,new Rectangle(310,218,62,31),14,25);
        Glyph(g,"lyrics",322,233,accent,.63f);
        Fit(g,"Lyrics",new Rectangle(333,218,40,31),12,accent,FontStyle.Bold);
        Glass(g,new Rectangle(380,218,99,31),14,20);
        Glyph(g,"compact",394,233,muted,.65f);
        Fit(g,"Compact",new Rectangle(407,218,70,31),12,muted,FontStyle.Regular);
        double pos=DisplayPos();
        Fit(g,Clock(pos),new Rectangle(20,270,42,27),12,muted,FontStyle.Regular);
        Center(g,Clock(duration),new Rectangle(615,270,48,27),12,muted,FontStyle.Regular);
        DrawSeekBar(g);
        Glass(g,new Rectangle(246,296,188,49),23,13);
        ControlDisc(g,279,320,"prev",false); ControlDisc(g,340,320,playing?"pause":"play",true); ControlDisc(g,401,320,"next",false);
        using(var b=new SolidBrush(playing?accent:muted)) g.FillEllipse(b,23,316,7,7);
        Fit(g,playing?"Playing":"Paused",new Rectangle(37,306,100,28),13,muted,FontStyle.Regular);
        Fit(g,"Options",new Rectangle(604,306,65,28),13,muted,FontStyle.Regular);
        if(lyrics) DrawLyrics(g,new Rectangle(12,355,656,95),false);
        DrawSeekOverlay(g);
    }
    void DrawTheatre(Graphics g) {
        using(var b=new SolidBrush(Color.FromArgb(48,10,12,20))) g.FillRectangle(b,ClientRectangle);
        if(Width>=850) {
            var halo=new Rectangle(Width/16,Height/5,Width/3,Height*3/5);
            using(var p=new GraphicsPath()) {
                p.AddEllipse(halo);
                using(var brush=new PathGradientBrush(p)) {
                    brush.CenterColor=Alpha(glow,76);
                    brush.SurroundColors=new Color[]{Alpha(glow,0)};
                    g.FillPath(brush,p);
                }
            }
        }
        Glyph(g,"brand",30,30,accent,1.2f);
        TextAt(g,"Groove",48,16,20,Color.White,FontStyle.Bold);
        Glass(g,new Rectangle(Width-98,12,84,36),16,26);
        Glyph(g,"close",Width-79,30,muted,.8f);
        Fit(g,"Close",new Rectangle(Width-65,12,48,36),13,muted,FontStyle.Regular);
        Center(g,DateTime.Now.ToString("HH:mm"),new Rectangle(0,Height/14,Width,78),62,Color.White,FontStyle.Regular);
        Center(g,DateTime.Now.ToString("dddd, MMMM d"),new Rectangle(0,Height/14+76,Width,30),16,muted,FontStyle.Regular);
        if(Width>=850) {
            int size=Math.Min(290,Math.Min(Width/4,Height*36/100));
            int x=Width/10,y=Height/3;
            Record(g,x+size*78/100,y+size/2,size*40/100);
            Artwork(g,new Rectangle(x,y,size,size),12);
            Fit(g,title,new Rectangle(x,y+size+12,size+32,34),25,Color.White,FontStyle.Bold);
            Fit(g,artist,new Rectangle(x,y+size+46,size+32,25),16,muted,FontStyle.Regular);
            DrawLyrics(g,new Rectangle(Width*43/100,Height/3,Width*51/100,Height*36/100),true);
        } else {
            Center(g,title+" · "+artist,new Rectangle(20,Height/3,Width-40,35),19,accent,FontStyle.Regular);
            DrawLyrics(g,new Rectangle(Width/12,Height/3+40,Width*10/12,Height/3),true);
        }
        ControlDisc(g,Width/2-60,Height-70,"prev",false);
        ControlDisc(g,Width/2,Height-70,playing?"pause":"play",true);
        ControlDisc(g,Width/2+60,Height-70,"next",false);
        DrawSeekBar(g);
    }
    void DrawLyrics(Graphics g,Rectangle r,bool full) {
        if(!full) Glass(g,r,17,18);
        if(lines.Count==0 || lyricKey!=key) {
            string message=onlineLyrics?lyricStatus:"Enable LRCLIB in Options to sync lyrics";
            if(onlineLyrics && key.Length==0) message="Play a song in Spotify to find lyrics";
            Center(g,message,r,full?22:15,muted,FontStyle.Regular); return;
        }
        if(!sessionAvailable && !manualClock) {
            Center(g,"Playback timing unavailable. See Options → Playback status.",r,full?22:15,muted,FontStyle.Regular); return;
        }
        int idx=-1; double pos=Pos()+lyricOffset;
        for(int i=0;i<lines.Count;i++) { if(lines[i].Time>pos) break; idx=i; }
        int h=r.Height/3;
        for(int offset=-1;offset<=1;offset++) {
            int j=idx+offset; if(j<0 || j>=lines.Count) continue;
            if(offset==0 && !full) {
                using(var b=new SolidBrush(Alpha(accent,22)))
                using(var p=Round(new Rectangle(r.X+18,r.Y+h+2,r.Width-36,h-4),10)) g.FillPath(b,p);
            }
            Center(g,lines[j].Text,new Rectangle(r.X+20,r.Y+(offset+1)*h,r.Width-40,h),
                full?(offset==0?32:21):(offset==0?18:13),offset==0?Color.White:muted,offset==0?FontStyle.Bold:FontStyle.Regular);
        }
    }
}
