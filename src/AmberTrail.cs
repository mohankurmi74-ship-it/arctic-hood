using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Sonora
{
    // A seekable, silent film with a known camera path. The audio engine owns the clock.
    internal sealed class AmberTrail : FrameworkElement
    {
        internal const int StyleIndex = 26;
        const int Frames = 576, Fps = 24;
        static readonly int[] offsets = new int[Frames], lengths = new int[Frames];
        static readonly Stream film = typeof(AmberTrail).Assembly.GetManifestResourceStream("Sonora.AmberTrail.avi");
        static readonly Dictionary<int, BitmapSource> cache = new Dictionary<int, BitmapSource>();
        static readonly Queue<int> recent = new Queue<int>();

        static AmberTrail()
        {
            // This project's AVI writer puts the fixed-size idx1 directory at EOF.
            film.Seek(-Frames * 16, SeekOrigin.End);
            var index = new BinaryReader(film);
            for (int i=0; i<Frames; i++)
            {
                film.Position += 8;
                offsets[i] = index.ReadInt32() + 228;
                lengths[i] = index.ReadInt32();
            }
        }

        static BitmapSource Frame(int n)
        {
            BitmapSource bitmap;
            lock (film)
            {
                if (cache.TryGetValue(n, out bitmap)) return bitmap;
                film.Position = offsets[n];
                byte[] jpeg = new BinaryReader(film).ReadBytes(lengths[n]);
                using (var stream = new MemoryStream(jpeg, false))
                    bitmap = new JpegBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
                bitmap.Freeze();
                cache[n] = bitmap;
                recent.Enqueue(n);
                if (recent.Count > 4) cache.Remove(recent.Dequeue());
                return bitmap;
            }
        }

        sealed class Phrase
        {
            public string[] Words;
            public double[] Starts;
            public double Start, End;
            public int Split;
            public int Highlight = -2;
            public BitmapSource Stamp, Bloom;
        }

        readonly List<Phrase> phrases = new List<Phrase>();
        readonly DispatcherTimer timer;
        readonly Func<double> clock;
        readonly Func<int> offset;
        readonly Func<bool> playing;
        readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        double lastSample = -1, sampleAt, seconds, lyricTime;
        int frame = -1;
        object source;
        double duration;
        readonly bool stage;

        internal AmberTrail(Func<double> position, Func<int> shift, Func<bool> running, bool full)
        {
            clock = position;
            offset = shift;
            playing = running;
            stage = full;
            ClipToBounds = true;
            IsHitTestVisible = false;
            timer = new DispatcherTimer(DispatcherPriority.Render);
            timer.Interval = TimeSpan.FromMilliseconds(16);
            timer.Tick += delegate { Tick(); };
            IsVisibleChanged += delegate { if (IsVisible && IsLoaded) { Tick(); timer.Start(); } else timer.Stop(); };
            Loaded += delegate { if (IsVisible) { Tick(); timer.Start(); } };
            Unloaded += delegate { timer.Stop(); };
        }

        internal static AmberTrail Attach(Panel host, AudioEngine audio, Func<int> shift,
            Func<double> stageClock = null, bool full = false)
        {
            var view = host.Children.Count == 1 ? host.Children[0] as AmberTrail : null;
            if (view == null)
            {
                host.Children.Clear();
                view = new AmberTrail(stageClock ?? (() => audio.CurrentPosition.TotalSeconds),
                    shift, () => audio.IsPlaying, full);
                host.Children.Add(view);
            }
            return view;
        }

        void Tick()
        {
            double raw = Math.Max(0, clock()), now = watch.Elapsed.TotalSeconds;
            // Streaming position reports can be 220 ms apart. Bridge short gaps only.
            if (raw != lastSample || !playing()) { lastSample = raw; sampleAt = now; }
            double t = raw + Math.Min(.245, now-sampleAt);
            int n = (int)(t*Fps) % Frames;
            if (n == frame && Math.Abs(t + offset()*.001 - lyricTime) < 1.0/Fps) return;
            seconds = n/(double)Fps;
            frame = n;
            lyricTime = t + offset()*.001;
            InvalidateVisual();
        }

        internal void SetSong(List<SyncedLyricLine> timed, string[] plain, TimeSpan length)
        {
            bool synced = timed != null && timed.Count > 0;
            object key = synced ? (object)timed : plain;
            if (ReferenceEquals(key,source) && Math.Abs(duration-length.TotalSeconds)<.1) return;
            duration = length.TotalSeconds;
            source = key;
            phrases.Clear();
            int count = synced ? timed.Count : plain == null ? 0 : plain.Length;
            double step = duration > 0 ? duration / Math.Max(1,count) : 4;
            for (int i=0; i<count; i++)
            {
                var line = synced ? timed[i] : new SyncedLyricLine { Text=plain[i], Timestamp=TimeSpan.FromSeconds(i*step) };
                if (line.IsInstrumental || string.IsNullOrWhiteSpace(line.Text)) continue;
                double start = line.Timestamp.TotalSeconds;
                double end = !synced ? (i+1)*step : i+1<count ? timed[i+1].Timestamp.TotalSeconds : duration;
                if (line.EndTimestamp > line.Timestamp && (end<=start || line.EndTimestamp.TotalSeconds<end))
                    end = line.EndTimestamp.TotalSeconds;
                if (end <= start) end = start+4;
                AddLine(line,start,end);
            }
            frame = -1;
            Tick();
        }

        void AddLine(SyncedLyricLine line, double start, double end)
        {
            string[] tokens = Regex.Split(line.Text.Trim(), @"\s+");
            // Map by non-space character count so syllable timestamps keep the original spelling.
            var starts = new List<double>();
            var chars = new System.Text.StringBuilder();
            Action<string,double> add = (text,time) => {
                foreach (char ch in text ?? "") if (!char.IsWhiteSpace(ch)) { chars.Append(ch); starts.Add(time); }
            };
            if (line.Parts != null)
                foreach (var part in line.Parts) if (!part.IsBgVocal) add(part.Text,part.StartMs*.001);
            if (starts.Count==0 && line.Words!=null)
                foreach (var word in line.Words) add(word.Text,word.Timestamp.TotalSeconds);
            bool exact = starts.Count>0 && string.Equals(chars.ToString(),string.Concat(tokens),StringComparison.OrdinalIgnoreCase);
            double[] when = new double[tokens.Length];
            int at = 0;
            for (int j=0; j<tokens.Length; j++)
            {
                double t = exact ? starts[at] : start+(end-start)*.9*j/tokens.Length;
                when[j] = Math.Max(j==0 ? start : when[j-1], Math.Min(end,t));
                at += tokens[j].Length;
            }
            int first = 0;
            while(first<tokens.Length)
            {
                int stop=first+1, size=tokens[first].Length;
                while(stop<tokens.Length && (size+1+tokens[stop].Length<=26 || when[stop]<=when[first]+.12))
                    size += 1+tokens[stop++].Length;
                var phrase = new Phrase {
                    Start=first==0?start:when[first], End=stop<tokens.Length?when[stop]:end,
                    Words=new string[stop-first], Starts=new double[stop-first]
                };
                Array.Copy(tokens,first,phrase.Words,0,stop-first);
                Array.Copy(when,first,phrase.Starts,0,stop-first);
                if (size>13 && phrase.Words.Length>1)
                {
                    int best=int.MaxValue,left=0;
                    for(int j=1;j<phrase.Words.Length;j++){
                        left+=phrase.Words[j-1].Length+1;
                        int diff=Math.Abs(2*left-size-1);
                        if(diff<best){best=diff;phrase.Split=j;}
                    }
                }
                phrases.Add(phrase);
                first=stop;
            }
        }

        static readonly Brush Gold = new SolidColorBrush(Color.FromRgb(255,191,121));
        static readonly Brush Spark = new SolidColorBrush(Color.FromRgb(255,251,231));
        static readonly Brush Lit = new SolidColorBrush(Color.FromRgb(255,244,209));
        static readonly Typeface Face = new Typeface(new FontFamily("Consolas, Global User Interface"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);

        static BitmapSource Lettering(Phrase p,int highlight)
        {
            if (p.Highlight==highlight && p.Stamp!=null) return p.Stamp;
            var visual = new DrawingVisual();
            TextOptions.SetTextRenderingMode(visual,TextRenderingMode.Aliased);
            TextOptions.SetTextFormattingMode(visual,TextFormattingMode.Display);
            int width=0, height=0;
            using(var dc=visual.RenderOpen())
            {
                for(int row=0;row<(p.Split==0?1:2);row++){
                    int start=row==0?0:p.Split,stop=row==0&&p.Split>0?p.Split:p.Words.Length;
                    string s=string.Join(" ",p.Words,start,stop-start);
                    var ft=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Face,15,Gold,1.0);
                    ft.MaxTextWidth=155;
                    ft.TextAlignment=TextAlignment.Center;
                    int index=0;
                    for(int i=start;i<stop;i++){
                        if(i<=highlight)ft.SetForegroundBrush(i==highlight?Spark:Lit,index,p.Words[i].Length);
                        index+=p.Words[i].Length+1;
                    }
                    dc.DrawText(ft,new Point(0,height));
                    width=Math.Max(width,(int)Math.Ceiling(ft.Width)+4);
                    height+=(int)Math.Ceiling(ft.Height);
                }
            }
            var bitmap=new RenderTargetBitmap(155,Math.Max(1,height+1),96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            width=Math.Min(155,width);
            var crop=new CroppedBitmap(bitmap,new Int32Rect((155-width)/2,0,width,bitmap.PixelHeight));
            crop.Freeze();
            // Bake a soft amber halo once per word. Keep the foreground pixels sharp.
            var halo = new DrawingVisual();
            halo.Effect = new System.Windows.Media.Effects.BlurEffect { Radius=2.6 };
            using(var dc=halo.RenderOpen())
                dc.DrawImage(crop,new Rect(4,4,width,crop.PixelHeight));
            var glow=new RenderTargetBitmap(width+8,crop.PixelHeight+8,96,96,PixelFormats.Pbgra32);
            glow.Render(halo);
            glow.Freeze();
            p.Bloom=glow;
            p.Highlight=highlight;
            return p.Stamp=crop;
        }

        static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
        static readonly Brush Shade = new LinearGradientBrush(new GradientStopCollection {
            new GradientStop(Color.FromArgb(115,22,9,24),0),
            new GradientStop(Colors.Transparent,.26),
            new GradientStop(Color.FromArgb(64,24,10,24),.57),
            new GradientStop(Color.FromArgb(150,18,8,20),1)
        },90);

        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(w<1||h<1||frame<0)return;
            double scale=Math.Max(w/1152,h/648);
            dc.DrawImage(Frame(frame),new Rect((w-1152*scale)*.5,(h-648*scale)*.5,1152*scale,648*scale));
            dc.DrawRectangle(Shade,null,new Rect(0,0,w,h));
            // Same pinhole projection, stride and head bob as tools/RenderWalk.cs.
            double cx=.065*Math.Sin(seconds*Math.PI*1.75);
            double cy=1.65+.028*Math.Sin(seconds*Math.PI*3.5);
            double horizon=h*.5+scale*(-.03*648+2*Math.Sin(seconds*Math.PI*.5));
            double focal=680*scale;
            // Backlit pollen drifts in the same perspective as the trees along the path.
            for(int i=0;i<39;i++)
            {
                double z=2.6+((i*7.71+36-seconds*1.5)%18);
                double x=w*.5+(1.12+(i%8)*.31+.13*Math.Sin(seconds*Math.PI*.5+i))*(i%2==0?1:-1)*focal/z;
                double y=horizon+(.86*Math.Cos(i*1.77)+.21*Math.Sin(seconds*Math.PI*.25+i))*focal/z;
                double side=Math.Max(.8,.031*focal/z);
                dc.PushOpacity(.72*Clamp((z-2.6)/3)*Clamp((20.6-z)/4));
                dc.DrawRectangle(Lit,null,new Rect(x,y,side,side));
                dc.Pop();
            }
            int active=-1;
            for(int i=0;i<phrases.Count && phrases[i].Start<=lyricTime;i++)active=i;
            for(int i=Math.Min(phrases.Count-1,active+1);i>=Math.Max(0,active-1);i--)
            {
                var p=phrases[i];
                double age=lyricTime-p.Start,remaining=p.End-lyricTime;
                if(age<-.95 || remaining<-.52)continue;
                int hi=-1;
                while(hi+1<p.Starts.Length && p.Starts[hi+1]<=lyricTime)hi++;
                BitmapSource stamp=Lettering(p,hi);
                double side=i%2==0?-1:1;
                double depth=5.8+Math.Min(1.5,4.2/Math.Max(.1,p.End-p.Start))*remaining;
                depth=Math.Max(4.4,depth);
                double k=focal/depth;
                double baseline=horizon+Math.Min(h*(stage ? .26 : .34),cy*k);
                double size=Math.Min(k*.040,Math.Min(w*.422/stamp.PixelWidth,h*.39/stamp.PixelHeight));
                double sw=stamp.PixelWidth*size,sh=stamp.PixelHeight*size;
                double x=w*.5+side*Math.Max(sw*.5+w*.015,Math.Min(1.7*k,w*.46-sw*.5))-cx*k;
                double opacity=Clamp((age+.95)*2)*Clamp((remaining+.52)*2)*(age<0?.65+.35*Clamp(1+age*3):1);
                if(i<active)opacity*=Clamp(1-(lyricTime-phrases[active].Start)*3);
                if(opacity<=0)continue;
                double slope=side*.14;
                dc.PushOpacity(opacity);
                dc.PushTransform(new MatrixTransform(1,slope,0,1,x,baseline));
                // Reflected letters break into progressively fainter bands on the paving stones.
                for(int band=0;band<6;band++)
                {
                    double rip=Math.Sin(seconds*Math.PI+band*2.7)*size*band*.22;
                    dc.PushOpacity(.24-.038*band);
                    dc.PushClip(new RectangleGeometry(new Rect(-sw*.55,band*sh*.094,sw*1.1,sh*.094)));
                    dc.PushTransform(new ScaleTransform(1,-.57));
                    dc.DrawImage(stamp,new Rect(-sw*.5+rip,-sh,sw,sh));
                    dc.Pop();dc.Pop();dc.Pop();
                }
                var area=new Rect(-sw*.5,-sh,sw,sh);
                var brush=new ImageBrush(stamp);
                dc.PushOpacityMask(brush);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(185,43,12,8)),null,new Rect(area.X+size,area.Y+size,sw,sh));
                dc.Pop();
                dc.DrawImage(p.Bloom,new Rect(area.X-4*size,area.Y-4*size,sw+8*size,sh+8*size));
                var pixels = new DrawingGroup();
                RenderOptions.SetBitmapScalingMode(pixels,BitmapScalingMode.NearestNeighbor);
                pixels.Children.Add(new ImageDrawing(stamp,area));
                dc.DrawDrawing(pixels);
                dc.Pop();dc.Pop();
            }
        }
    }
}
