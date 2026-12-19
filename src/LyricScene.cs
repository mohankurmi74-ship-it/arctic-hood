using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sonora
{
    // One retained composition per lyric line. Coordinates are in a 960 x 420 artboard.
    internal sealed class LyricScene : FrameworkElement
    {
        readonly List<SyncedLyricLine> song;
        readonly int style, index;
        readonly string face;
        readonly double size;
        readonly bool fullBackground;
        readonly TimeSpan duration;
        readonly TrackItem track;
        readonly Color accent;
        readonly Brush sung, waiting;
        readonly string before, after;
        readonly Image art = new Image();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        readonly List<Word> words = new List<Word>();
        readonly Dictionary<string,FormattedText> labels = new Dictionary<string,FormattedText>();
        readonly Dictionary<int,Brush> inks = new Dictionary<int,Brush>();
        readonly Dictionary<int,Brush> halos = new Dictionary<int,Brush>();
        readonly bool motion = SystemParameters.ClientAreaAnimation;
        double sample = -1, sampleAt, t, start, finish, enter, progress, pulse, sweep;
        int active;
        LyricScene preparedNext;
        DrawingContext dc;
        DrawingGroup still;
        const int White=0xffffff, Black=0x090b12;
        int light;
        double cx=480,cy=207,span=830,blockHeight=218;
        bool left;
        sealed class Word
        {
            internal double X,Y,W,H,Start,End;
            internal Geometry Shape;
        }

        internal static bool Supports(int style)
        {
            return style==1 || style==8 || style==9 || style==11 || style==12 || (style>=15 && style<=17)
                || style==19 || (style>=21 && style<=24);
        }

        static LyricScene Current(Panel host)
        {
            var box = host.Children.Count==1 ? host.Children[0] as Viewbox : null;
            return box==null ? null : box.Child as LyricScene;
        }

        internal static void Sample(Panel host,TimeSpan position,bool playing)
        {
            var scene=Current(host);
            if(scene==null)return;
            scene.SetTime(position.TotalSeconds);
            if(scene.style==8 && scene.preparedNext==null && scene.index+1<scene.song.Count &&
                position.TotalSeconds>=scene.finish-2.0)
                scene.preparedNext=new LyricScene(scene.song,scene.index+1,scene.duration,scene.style,scene.size,
                    scene.face,scene.accent,scene.sung,scene.waiting,scene.track,scene.fullBackground);
            if(playing && scene.motion && scene.IsVisible && scene.IsLoaded) { if (!scene.timer.IsEnabled) scene.timer.Start(); }
            else {
                scene.timer.Stop();
                if(scene.t!=scene.sample){scene.t=scene.sample;scene.InvalidateVisual();}
            }
        }

        internal static void Show(Panel host,List<SyncedLyricLine> lines,int idx,TimeSpan pos,TimeSpan duration,
            int style,double size,string font,Color accent,Brush primary,Brush secondary,bool overlay,TrackItem track)
        {
            bool full = !overlay && (style==15 || style==16 || style==23 || style==24);
            var scene=Current(host);
            if(scene!=null && scene.index!=idx && scene.preparedNext!=null && scene.preparedNext.index==idx &&
                scene.preparedNext.song==lines && scene.preparedNext.style==style && scene.preparedNext.size==size && scene.preparedNext.face==font)
            {
                scene=scene.preparedNext;
                scene.preparedNext=null;
                scene.SetTime(pos.TotalSeconds);
                host.Children.Clear();
                host.Children.Add(new Viewbox { Child=scene, Stretch=Stretch.Uniform,
                    HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
                    MaxWidth=overlay?740:1440 });
            }
            if(scene==null || scene.fullBackground!=full || scene.song!=lines || scene.index!=idx || scene.style!=style || scene.face!=font ||
                scene.size!=size || scene.accent!=accent || scene.sung.ToString()!=primary.ToString() || scene.waiting.ToString()!=secondary.ToString())
            {
                scene=new LyricScene(lines,idx,duration,style,size,font,accent,primary,secondary,track,full);
                host.Children.Clear();
                var box=new Viewbox { Child=scene, Stretch=Stretch.Uniform, HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Center, MaxWidth=overlay?740:1440 };
                host.Children.Add(box);
            }
            scene.SetTime(pos.TotalSeconds);
        }

        LyricScene(List<SyncedLyricLine> lines,int idx,TimeSpan duration,int id,double fontSize,string font,
            Color color,Brush primary,Brush secondary,TrackItem track,bool full)
        {
            fullBackground=full;
            this.duration=duration;
            this.track=track;
            Width=960; Height=420; IsHitTestVisible=false;
            song=lines; index=idx; style=id; size=fontSize; face=font; accent=color;
            sung=primary; waiting=secondary;
            before=idx>0 && !song[idx-1].IsInstrumental ? song[idx-1].Text : "";
            after=idx+1<song.Count && !song[idx+1].IsInstrumental ? song[idx+1].Text : "";
            start=song[idx].Timestamp.TotalSeconds;
            finish=idx+1<song.Count ? song[idx+1].Timestamp.TotalSeconds : duration.TotalSeconds;
            if(song[idx].EndTimestamp>song[idx].Timestamp)finish=Math.Min(finish,song[idx].EndTimestamp.TotalSeconds);
            if(finish<=start)finish=start+4;
            if((style==8||style==21) && track!=null)AlbumArtFactory.BindArt(art,track.ArtKey,track.ArtworkUrl);
            timer.Interval=TimeSpan.FromMilliseconds(32);
            timer.Tick+=delegate {
                double lag=watch.Elapsed.TotalSeconds-sampleAt;
                if(lag>.26){timer.Stop();return;}
                t=sample+lag;
                InvalidateVisual();
            };
            Unloaded+=delegate {timer.Stop();};
            IsVisibleChanged+=delegate {if(!IsVisible)timer.Stop();};
            Compose();
        }

        void SetTime(double seconds)
        {
            if(seconds==sample)return;
            sample=seconds; sampleAt=watch.Elapsed.TotalSeconds; t=seconds;
            InvalidateVisual();
        }

        static double Unit(double v){return Math.Max(0,Math.Min(1,v));}
        static double Ease(double v){return 1-Math.Pow(1-Unit(v),3);}
        static double Sin(double v){return Math.Sin(v);}
        static double Cos(double v){return Math.Cos(v);}
        static double Noise(int i){double a=Sin(i*79.173+3.2)*43851.967;return a-Math.Floor(a);}
        static Color C(int rgb,double a=1){return Color.FromArgb((byte)(255*Unit(a)),(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);}
        Brush Ink(int rgb,double a=1)
        {
            int key=(rgb&0xffffff)|((int)(255*Unit(a))<<24);
            Brush b;
            if(!inks.TryGetValue(key,out b)){b=new SolidColorBrush(C(rgb,a));b.Freeze();inks[key]=b;}
            return b;
        }
        Pen PenOf(int color,double width=1,double alpha=1)
        {
            return new Pen(Ink(color,alpha),width) {LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        }
        void Glow(double x,double y,double rx,double ry,int color,double alpha)
        {
            Brush b;
            if(!halos.TryGetValue(color,out b)){
                b=new RadialGradientBrush(C(color),C(color,0)); b.Freeze(); halos[color]=b;
            }
            dc.PushOpacity(Unit(alpha));dc.DrawEllipse(b,null,new Point(x,y),rx,ry);dc.Pop();
        }
        void Line(double x,double y,double xx,double yy,int c,double w=1,double a=1)
        {dc.DrawLine(PenOf(c,w,a),new Point(x,y),new Point(xx,yy));}
        void Ell(double x,double y,double rx,double ry,int c,double a=1)
        {dc.DrawEllipse(Ink(c,a),null,new Point(x,y),rx,ry);}
        void Ring(double x,double y,double rx,double ry,int c,double a,double w=1)
        {dc.DrawEllipse(null,PenOf(c,w,a),new Point(x,y),rx,ry);}
        void RectAt(double x,double y,double w,double h,int c,double a=1,double r=0)
        {dc.DrawRoundedRectangle(Ink(c,a),null,new Rect(x,y,w,h),r,r);}
        void Path(int c,double a,bool filled,double width,params double[] pts)
        {
            var g=new StreamGeometry();
            using(var s=g.Open()){
                s.BeginFigure(new Point(pts[0],pts[1]),filled,filled);
                for(int i=2;i<pts.Length;i+=2)s.LineTo(new Point(pts[i],pts[i+1]),true,false);
            }
            g.Freeze();dc.DrawGeometry(filled?Ink(c,a):null,filled?null:PenOf(c,width,a),g);
        }
        void Star(double x,double y,double r,int col,double a=1)
        {
            double d=r*.17;
            Path(col,a,true,0,x-r,y,x-d,y-d,x,y-r*1.26,x+d,y-d,x+r,y,x+d,y+d,x,y+r*1.26,x-d,y+d);
        }
        void Sky(int top,int bottom)
        {dc.DrawRectangle(new LinearGradientBrush(C(top),C(bottom),90),null,new Rect(0,0,960,420));}
        void Turn(double x,double y,double angle){dc.PushTransform(new RotateTransform(angle,x,y));}
        void Label(string text,double x,double y,double width,double em,int color,double alpha,bool center=true,bool mono=false)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            string key=text+"|"+em+"|"+color+"|"+mono;
            FormattedText ft;
            if(!labels.TryGetValue(key,out ft)){
                ft=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(mono?"Consolas":"Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),em,Ink(color),1.0);
                labels.Add(key,ft);
            }
            double k=Math.Min(1,width/Math.Max(1,ft.Width));
            dc.PushOpacity(Unit(alpha));
            dc.PushTransform(new MatrixTransform(k,0,0,k,x-(center?ft.Width*k*.5:0),y-ft.Height*k*.5));
            dc.DrawText(ft,new Point());dc.Pop();dc.Pop();
        }

        void Compose()
        {
            int[] highlights={0xb2ff5d,0x85fff5,0x6cf6ca,0xf7d594,0xe9ff9d,0xffed95,0xff703e,0x81eaff,
                0xff83a9,0x6af7f4,0xffdd28,0x86ffe1,0xa4ebff,0xe2afff,0xffdc84,0xffb3ce,0xffcc56,
                0xffda93,0xa93024,0xa8ff4d,0xffffff,0x8dfbff,0x84f9ff,0xb5ceff,0x43ff96};
            light=highlights[style];
            string family="Segoe UI";
            bool italic=false,upper=false;
            var weight=FontWeights.Bold;
            double em=88;
            switch(style){
                case 1: family="Bahnschrift"; blockHeight=160; span=755;break;
                case 8: cx=651;span=510;left=true;em=75;blockHeight=198;break;
                case 9: italic=true;family="Georgia";break;
                case 11: family="Georgia";italic=true;cy=195;break;
                case 12: family="Times New Roman";upper=true;weight=FontWeights.Normal;span=714;break;
                case 15: family="Georgia";weight=FontWeights.Normal;italic=true;span=678;break;
                case 16: family="Georgia";cy=204;span=748;break;
                case 17: family="Segoe UI Black";cy=190;blockHeight=185;break;
                case 19: upper=true;family="Bahnschrift";cy=162;blockHeight=180;break;
                case 21: family="Arial Black";cx=602;span=608;blockHeight=180;break;
                case 22: family="Georgia";italic=true;cy=176;blockHeight=174;break;
                case 23: family="Segoe UI";weight=FontWeights.Light;upper=true;break;
                case 24: family="Consolas";upper=true;break;
            }
            if(!string.IsNullOrEmpty(face) && face!="Arial" && face!="Segoe UI")family=face;
            var font=new Typeface(new FontFamily(family+", Nirmala UI, Segoe UI"),italic?FontStyles.Italic:FontStyles.Normal,weight,FontStretches.Normal);
            string text=(song[index].Text??"").Trim();
            if(text.Length==0)return;
            string[] parts=System.Text.RegularExpressions.Regex.Split(text,@"\s+");
            // Match timestamp fragments to the displayed words without separating syllables.
            var times=new List<double>();
            var chars=new System.Text.StringBuilder();
            Action<string,double> map=(s,at)=>{foreach(char ch in s??"")if(!char.IsWhiteSpace(ch)){chars.Append(ch);times.Add(at);}};
            if(song[index].Parts!=null)foreach(var part in song[index].Parts)if(!part.IsBgVocal)map(part.Text,part.StartMs*.001);
            if(times.Count==0 && song[index].Words!=null)foreach(var part in song[index].Words)map(part.Text,part.Timestamp.TotalSeconds);
            bool exact=times.Count>0 && string.Equals(chars.ToString(),string.Concat(parts),StringComparison.OrdinalIgnoreCase);
            double length=finish-start>9.5?6.5:finish-start;
            int offset=0;
            double total=0,gap=em*.245;
            for(int i=0;i<parts.Length;i++){
                var f=new FormattedText(upper?parts[i].ToUpperInvariant():parts[i],CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,font,em,Brushes.White,1.0);
                var shape=f.BuildGeometry(new Point());
                shape.Freeze();
                double when=exact?times[offset]:start+length*.88*i/parts.Length;
                var word=new Word {W=Math.Max(f.Width,1),H=f.Height,Shape=shape,
                    Start=Math.Max(i==0?start:words[i-1].Start,Math.Min(finish,when))};
                if(i>0)words[i-1].End=word.Start;
                words.Add(word);total+=word.W+gap;offset+=parts[i].Length;
            }
            words[words.Count-1].End=Math.Min(finish,words[words.Count-1].Start+length/words.Count);
            // Balance lines before playback. A changing highlight never causes a wrap.
            double zoom=Math.Min(1.44,Math.Max(.68,Math.Pow(size/40,.55)));
            int rows=Math.Min(words.Count,Math.Min(4,Math.Max(1,(int)Math.Ceiling((total-gap)*zoom/(span*1.12)))));
            if(rows>2 && blockHeight<190)rows=2;
            if(rows>3)rows=3;
            var widths=new List<double>();
            var breaks=new List<int>();
            double remain=total,widest=1;
            int k=0;
            for(int r=0;r<rows;r++){
                double ideal=remain/(rows-r),width=0;
                do{
                    width+=words[k++].W+gap;
                }while(k<words.Count-(rows-r-1) && (r==rows-1 || width+(words[k].W+gap)*.5<ideal));
                remain-=width;
                widths.Add(width-gap);breaks.Add(k);widest=Math.Max(widest,width-gap);
            }
            bool complex=System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u0590-\u0dff]");
            double pitch=em*(complex?1.39:family=="Impact"?1.15:1.12);
            double scale=Math.Min(zoom,Math.Min(span/widest,blockHeight/(pitch*rows)));
            double step=pitch*scale;
            k=0;
            for(int r=0;r<rows;r++){
                double x=cx-(left?span:widths[r]*scale)*.5;
                for(;k<breaks[r];k++){
                    var word=words[k];word.W*=scale;word.H*=scale;
                    word.X=x+word.W*.5;word.Y=cy+(r-(rows-1)*.5)*step;
                    var transform=new MatrixTransform(scale,0,0,scale,-word.W*.5,-word.H*.5);
                    var g=new GeometryGroup {Transform=transform};g.Children.Add(word.Shape);g.Freeze();word.Shape=g;
                    x+=word.W+gap*scale;
                }
            }
        }

        protected override void OnRender(DrawingContext context)
        {
            if(words.Count==0)return;
            dc=context;
            if(!fullBackground && still==null){
                still=new DrawingGroup();
                using(var layer=still.Open()){dc=layer;Backdrop();}
                still.Freeze();dc=context;
            }
            active=-1;
            for(int i=0;i<words.Count && words[i].Start<=t;i++)active=i;
            var hot=words[Math.Max(active,0)];
            sweep=Unit((t-hot.Start)/Math.Max(.07,hot.End-hot.Start));
            progress=(active<0?0:(active+sweep)/words.Count);
            pulse=motion?Sin(Math.PI*Unit((t-hot.Start)/.38)):0;
            enter=motion?1-Ease((t-start)/.41):0;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,960,420),24,24));
            if(!fullBackground){
                dc.DrawDrawing(still);
                Scenery(motion?t:0);
            }
            dc.PushOpacity(1-.24*enter);
            for(int i=0;i<words.Count;i++)Letter(i);
            dc.Pop();
            dc.Pop();
            dc=null;
        }

        void Backdrop()
        {
            int[] top={0x0a0b15,0x040513,0x11141f,0x070b23,0x061c1c,0x171833,0x241323,0x071126,
                0x1b0b20,0x051334,0xff6545,0x050c21,0x112942,0x0a061c,0x302151,0x251331,
                0x061817,0x100c16,0xfff8e4,0x070912,0,0x0c1024,0x06233c,0x0c1029,0x010907};
            int[] bottom={0x251e45,0x151134,0x191e30,0x24294f,0x10473a,0x383458,0x4f1e2a,0x132a47,
                0x401739,0x123979,0xffaf30,0x15384a,0x305273,0x301754,0xec6c58,0x603754,
                0x20392d,0x352437,0xf1dfbc,0x12162b,0,0x222044,0x12777f,0x352550,0x042116};
            Sky(top[style],bottom[style]);
            if(style==8 || style==21){
                int tint=accent.R*65536+accent.G*256+accent.B;
                Glow(140,150,495,380,tint,.27);
                Glow(826,385,640,281,style==8?0xff405b:0x8a52ff,.53);
            }
            if(style==11||style==23||style==16)
                for(int i=0;i<170;i++){
                    double x=Noise(i)*960,y=Noise(411+i)*420,r=Noise(721+i)*1.6;
                    Ell(x,y,r,r,White,.52);
                    if(i%18==0)Star(x,y,4,light,.77);
                }
            if(style==16 || style==11){
                for(int n=0;n<2;n++)
                    for(int i=0;i<62;i++){
                        double x=i*16,y=385+40*n-Noise(i+153*n)*(style==16?125:65)-Math.Pow(Math.Abs(i-30)/30.0,3)*176;
                        for(int j=0;j<4;j++){
                            double r=11+j*5;
                            Path(n==0?0x0e2730:0x05151d,.91,true,0,x,y+j*21,x-r,y+49+j*24,x+r,y+49+j*24);
                        }
                        RectAt(x-3,y+50,6,330,0x05151d,.8);
                    }
            }
            if(style==24){
                dc.DrawRectangle(new ImageBrush(VerciLyricsRenderer.MatrixTile(0)) {
                    TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,576,576)
                },null,new Rect(0,0,960,420));
            }
        }

        Geometry Leaf(double x,double y,double w,double h)
        {
            var g=new StreamGeometry();
            using(var s=g.Open()){
                s.BeginFigure(new Point(x,y),true,true);
                s.BezierTo(new Point(x+w*.2,y-h),new Point(x+w*.65,y-h),new Point(x+w,y),true,false);
                s.BezierTo(new Point(x+w*.6,y+h),new Point(x+w*.27,y+h),new Point(x,y),true,false);
            }
            return g;
        }
        void Scenery(double time)
        {
            switch(style)
            {
                case 1:
                    Glow(480,210,275,219,0x5037ce,.55);
                    if(style==1){
                        Ell(480,210,192,192,0x0f2442,.55);
                        for(int j=0;j<12;j++)Ring(480,210,191-j*1.4,191-j*1.4,j<4?0x69e7ff:0xc990ff,.37/(j*.25+1),1.6);
                        Glow(408,79,112,59,0xb0efff,.35);
                    }
                    for(int i=0;i<3;i++){
                        double angle=-15+i*14;
                        Turn(480,210,angle+6*Sin(time*.4));
                        double r=390-i*14,h=76+i*21,u=time*(.33+i*.17)+i*2.4;
                        Ring(480,210,r,h,light,.36);
                        double x=480+r*Cos(u),y=210+h*Sin(u);
                        Glow(x,y,27,27,light,.69);Star(x,y,9,White);dc.Pop();
                    }
                    break;
                case 15: case 12: case 16:
                    for(int i=0;i<42;i++){
                        double x=960*Noise(i+6)+Sin(i+time*.65)*34,y=(Noise(i+87)*484+time*(14+Noise(i)*26))%484-32;
                        double r=3+Noise(145+i)*7;
                        if(style==16){
                            y=410-y;
                            Glow(x,y,30,30,light,.26+.19*Sin(time+i));Ell(x,y,r*.25,r*.25,light,.9);
                        }else if(style==12){
                            Turn(x,y,18*time+i*45);
                            for(int j=0;j<3;j++)Line(x-Cos(j*1.047)*r,y-Sin(j*1.047)*r,x+Cos(j*1.047)*r,y+Sin(j*1.047)*r,White,1.4,.64);
                            dc.Pop();
                        }else{
                            Turn(x,y,60*time+i*32);dc.DrawGeometry(Ink(light,.42),null,Leaf(x,y,r*2,r*.69));dc.Pop();
                        }
                    }
                    if(style==12){
                        for(int j=0;j<6;j++){
                            Turn(480,210,60*j+time*3);
                            Line(480,210,480,15,light,2,.3);
                            for(int i=0;i<3;i++)for(int s=-1;s<=1;s+=2)
                                Line(480,60+i*32,480+s*(32+i*18),29+i*21,light,2,.31);
                            dc.Pop();
                        }
                    }
                    if(style==15)Label(after,480,340,595,24,0xfff0da,.71);
                    break;
                case 8:
                    Glow(204,210,223,205,light,.28);
                    Ell(192,210,170,170,0x080815);
                    for(int i=0;i<27;i++)Ring(192,210,167-i*4,167-i*4,White,i%4==0?.25:.1);
                    Turn(192,210,27*time);
                    for(int j=0;j<2;j++){
                        Turn(192,210,180*j);
                        Path(0xb8c4f8,.14,true,0,192,210,130,56,186,44);
                        Path(0xffc9ed,.23,true,0,192,210,195,44,211,45);dc.Pop();
                    }
                    Ell(192,210,60,60,light);
                    if(art.Source!=null){dc.PushClip(new EllipseGeometry(new Point(192,210),56,56));dc.DrawImage(art.Source,new Rect(136,154,112,112));dc.Pop();}
                    Ell(192,210,7,7,Black);dc.Pop();
                    Line(318,47,323,163,White,6,.75);Line(323,163,289,212,White,6,.8);
                    Turn(289,212,32);RectAt(279,195,20,35,light,1,3);dc.Pop();
                    Label(before,396,60,518,24,White,.53,false);Label(after,396,356,518,24,White,.64,false);
                    break;
                case 9: case 22: case 11:
                    for(int j=0;j<18;j++){
                        var points=new double[100];
                        for(int i=0;i<50;i++){
                            double y=style==11?88:style==9?244:316;
                            points[2*i]=i*20;
                            points[2*i+1]=y+Sin(i*.17+time+j*.123)*(style==9?80:42)+j*5+Cos(i*.31-time*.78)*18;
                        }
                        Path(j<9?light:style==11?0x7c8dff:0x51acff,style==11?.065:.34,false,style==11?19:1.6,points);
                    }
                    if(style==11)Glow(420,141,505,141,light,.2);
                    if(style==9)for(int i=0;i<18;i++)Ring(Noise(i)*960,420-((time*28+Noise(i+10)*465)%465),Noise(i+43)*12+3,Noise(i+43)*12+3,light,.36,1.7);
                    break;
                case 17:
                    for(int j=0;j<3;j++){
                        double x=144+j*336,end=320+j*160+92*Sin(time+j);
                        Path(0xffdfab,.085,true,0,x-6,0,x+6,0,end+173,360,end-173,360);
                        Glow(x,0,113,100,light,.64);Glow(end,360,231,40,light,.19);
                    }
                    Line(218,341,742,341,White,1.5,.32);
                    Ell(218+progress*524,341-16*pulse,6,6,light);break;
                case 19:
                    double peak=motion?OutputMeter.GetPeak():0;
                    for(int i=0;i<68;i++){
                        double u=i/67.0,x=45+i*13,amp=.28+.55*Math.Abs(Sin(time*3+i*.51)*Cos(i*.11-time));
                        double h=12+Math.Min(1,amp*(.72+.5*pulse+peak))*88;
                        RectAt(x,360-h,8,h,u<=progress?light:0xa395ff,.92,4);
                        RectAt(x,367,8,h*.4,u<=progress?light:0xa395ff,.2,4);
                    }
                    break;
                case 21:
                    for(int i=0;i<10;i++){
                        double z=Math.Pow((i+time*.66)%10/10,2);
                        dc.DrawRoundedRectangle(null,PenOf(light,1+z,.12+.36*z),new Rect(571-620*z,210-320*z,1240*z,640*z),14,14);
                    }
                    Turn(143,206,-8+3*Sin(time));
                    RectAt(38,104,210,210,light,.77,9);
                    if(art.Source!=null)dc.DrawImage(art.Source,new Rect(38,100,208,208));
                    dc.Pop();
                    Label(before,580,54,485,24,White,.46);Label(after,580,358,485,28,White,.65);break;
                case 23:
                    for(int i=0;i<11;i++){
                        double x=1080-(time*(80+Noise(i)*160)+Noise(45+i)*1290)%1290,y=Noise(i+31)*465+(567-x)*.36;
                        for(int j=0;j<10;j++)Line(x+j*14,y-j*5,x+14*(j+1),y-5*(j+1),light,2,.68-.065*j);
                        Star(x,y,5,White);Glow(x,y,30,30,light,.48);
                    }
                    break;
                case 24:
                    Glow(480,211,641,187,Black,.89);break;
            }
        }

        void Letter(int i)
        {
            var word=words[i];var g=word.Shape;
            bool hot=i==active, past=i<active;
            double x=word.X,y=word.Y,dx=(x-cx)/span, k=1,ky=1,angle=0;
            double drift=motion?t:0;
            double rise=motion?1-Ease((t-start-.09*i/words.Count)/.34):0;
            switch(style){
                case 1: ky=1.13-1.26*dx*dx;y+=99*dx*dx-10;angle=dx*14;break;
                case 12: y-=rise*18;break;
                case 9: case 11: case 22: y+=Sin(4*dx+drift*2)*10;angle=Cos(4*dx+drift*2)*3;break;
                case 21: k=1-.24*rise;x=cx+(x-cx)*k;y=cy+(y-cy)*k;break;
                case 24: y+=Sin(i*87)*rise*26;break;
                default: y+=rise*19;break;
            }
            if(hot)y-=pulse*Math.Min(6,word.H*.06);
            dc.PushTransform(new TranslateTransform(x,y));
            Turn(0,0,angle);
            dc.PushTransform(new ScaleTransform(k,k*ky));
            var bounds=g.Bounds;
            if(bounds.IsEmpty){dc.Pop();dc.Pop();dc.Pop();return;}
            if(style==24){
                dc.PushTransform(new TranslateTransform(3,1));
                dc.DrawGeometry(Ink(0x008854,.82),null,g);dc.Pop();
            }
            if(style==22){
                dc.PushTransform(new MatrixTransform(1,0,0,-.39,Sin(drift+i)*4,(292-y)*1.39));
                dc.DrawGeometry(Ink(light,.17),null,g);dc.Pop();
            }
            if(hot){
                Glow(0,2,word.W*.84+18,word.H*.86,light,.13+.08*pulse);
                if(style==17)
                    dc.DrawGeometry(null,PenOf(light,6,.13),g);
            }
            var normal=sung as SolidColorBrush;
            bool dark=normal!=null && normal.Color.R+normal.Color.B+normal.Color.G<160;
            Brush read=dark?Brushes.White:sung;
            Brush ghost=Ink(White,.61);
            if(waiting is SolidColorBrush){
                Color tint=((SolidColorBrush)waiting).Color;
                if(tint.R+tint.G+tint.B>440 && tint.A>=150)ghost=waiting;
            }
            if(hot){
                dc.DrawGeometry(read,null,g);
                double limit=bounds.Left+bounds.Width*Unit(.15+sweep*1.15);
                dc.PushClip(new RectangleGeometry(new Rect(bounds.Left-4,bounds.Top-4,limit-bounds.Left+4,bounds.Height+8)));
                dc.DrawGeometry(Ink(light),null,g);dc.Pop();
                if(style==15 || style==16){
                    double w=word.W*.5,z=bounds.Bottom+Math.Min(8,word.H*.07);
                    Path(light,1,false,3,-w,z,(limit-w)/2,z-3,limit,z+1);Star(limit,z,5+pulse*2,light);
                }
                if(style==24)
                    RectAt(limit+2,bounds.Top,3,bounds.Height,light,.85);
                if(style==23 || style==12)Star(limit,bounds.Top-12,7+pulse*4,light);
            }else dc.DrawGeometry(past?read:ghost,null,g);
            dc.Pop();dc.Pop();dc.Pop();
        }
    }
}
