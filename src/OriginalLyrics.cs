using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Sonora
{
    // Recovered from the 14 December 13:48 Sonora build. Keep these five designs
    // independent of the later scene renderer, sharing only the playback clock.
    public static partial class VerciLyricsRenderer
    {
        internal static bool IsOriginalStyle(int style)
        {
            return style == 0 || (style >= 2 && style <= 5);
        }

        sealed class OriginalLine : Decorator
        {
            internal int Design = -1, Index = -1, Word = -2;
            internal List<SyncedLyricLine> Source;
            readonly FontFamily font;
            readonly double size;
            readonly Brush primary, dim;
            readonly SolidColorBrush accent;
            readonly DropShadowEffect glow;
            readonly bool overlay;
            string previous, next;
            string[] words;
            bool newLine, newWord;

            internal OriginalLine(double em, string face, Color color, Brush main, Brush muted, bool isOverlay)
            {
                size=em; font=new FontFamily(face); primary=main; dim=muted; overlay=isOverlay;
                accent=new SolidColorBrush(color);
                accent.Freeze();
                glow=new DropShadowEffect {Color=color,BlurRadius=14,ShadowDepth=0,Opacity=.72};
                glow.Freeze();
            }

            internal static void Show(Panel host,List<SyncedLyricLine> lines,int index,TimeSpan pos,TimeSpan duration,
                int style,double em,string face,Color color,Brush main,Brush muted,bool overlay,string subtitle,bool full)
            {
                var view=host.Children.Count==1 ? host.Children[0] as OriginalLine : null;
                if(view==null || view.Design!=style || view.font.Source!=face || view.size!=em || view.accent.Color!=color ||
                    view.overlay!=overlay || view.primary.ToString()!=main.ToString() || view.dim.ToString()!=muted.ToString())
                {
                    view=new OriginalLine(em,face,color,main,muted,overlay);
                    host.Children.Clear();
                    host.Children.Add(view);
                }
                view.Update(lines,index,pos,duration,style,subtitle,full);
            }

            void Update(List<SyncedLyricLine> lines,int index,TimeSpan pos,TimeSpan duration,int style,string subtitle,bool full)
            {
                int word=WordTimingHelper.GetActiveWordIndex(lines,index,pos,duration,out words);
                newLine=Source!=lines || Index!=index;
                newWord=newLine || Word!=word;
                Source=lines; Index=index; Word=word; Design=style;
                if(words.Length==0)
                {
                    Child=BuildInstrumentalDots(accent.Color,Math.Max(20,size*.65),true);
                    return;
                }
                previous=index>0 && !lines[index-1].IsInstrumental ? lines[index-1].Text : "";
                next=index+1<lines.Count && !lines[index+1].IsInstrumental ? lines[index+1].Text : "";
                switch(style)
                {
                    case 0: Child=Kinetic(); break;
                    case 2: Child=Code(); break;
                    case 3:
                        if(words.Length>1){Child=Constellation(full);break;}
                        goto case 4;
                    // These two designs use a fixed canvas. Preserve the native size
                    // wherever possible, scaling down only to fit a smaller pane.
                    case 4: Child=Fit(Branches(),VerticalAlignment.Center); break;
                    case 5: Child=Fit(Messages(subtitle),VerticalAlignment.Top); break;
                }
            }

            static Viewbox Fit(UIElement content,VerticalAlignment align)
            {
                return new Viewbox {Child=content,StretchDirection=StretchDirection.DownOnly,
                    VerticalAlignment=align,HorizontalAlignment=HorizontalAlignment.Center};
            }

            static SolidColorBrush Paint(int a,int r,int g,int b)
            {
                return new SolidColorBrush(Color.FromArgb((byte)a,(byte)r,(byte)g,(byte)b));
            }

            static string Emoji(string raw)
            {
                if(string.IsNullOrEmpty(raw))return null;
                switch(raw.Trim().Trim(',','.','!','?','"','\'','(',')',':',';').ToLowerInvariant())
                {
                case "you": case "youre": case "you're": case "someone": case "baby": case "babe": case "girl": case "boy": return "\ud83d\udc64";
                case "star": case "stars": case "shine": case "shining": case "magic": case "spark": case "glow": case "light": case "lights": return "\u2728";
                case "plane": case "fly": case "flying": case "jet": case "flight": case "wings": case "soar": return "\u2708\ufe0f";
                case "love": case "loving": case "loved": case "heart": case "hearts": case "adore": case "forever": return "\u2764\ufe0f";
                case "broken": case "ache": case "hurt": case "hurts": case "pain": case "miss": case "missing": case "alone": case "lonely": return "\ud83d\udc94";
                case "kiss": case "lips": case "touch": case "hold": return "\ud83d\udc8b";
                case "fire": case "burn": case "burning": case "flame": case "flames": case "hot": case "heat": case "wild": return "\ud83d\udd25";
                case "night": case "tonight": case "midnight": case "moon": case "dark": case "sleep": case "shadow": case "shadows": return "\ud83c\udf19";
                case "sun": case "sunlight": case "sunny": case "morning": case "dawn": case "daylight": case "summer": return "\u2600\ufe0f";
                case "sky": case "skies": case "cloud": case "clouds": case "heaven": return "\u2601\ufe0f";
                case "thunder": case "lightning": case "storm": case "electric": case "shock": case "flash": return "\u26a1";
                case "town": case "city": case "london": case "tokyo": case "paris": case "world": case "home": case "street": case "roads": case "road": return "\ud83d\udccd";
                case "car": case "drive": case "driving": case "ride": case "speed": case "fast": case "highway": return "\ud83d\ude97";
                case "music": case "song": case "sing": case "singing": case "dance": case "dancing": case "beat": case "rhythm": case "vibe": return "\ud83c\udfb5";
                case "rain": case "raining": case "tears": case "tear": case "cry": case "crying": case "water": case "ocean": case "sea": case "waves": case "wave": return "\ud83d\udca7";
                case "cold": case "ice": case "frozen": case "freeze": case "snow": case "winter": return "\u2744\ufe0f";
                case "time": case "clock": case "wait": case "waiting": case "late": case "slow": return "\u23f3";
                case "eyes": case "eye": case "look": case "see": case "stare": return "\ud83d\udc40";
                case "dream": case "dreams": case "dreaming": case "fantasy": case "mind": case "head": return "\ud83d\udcad";
                case "king": case "queen": case "crown": case "royal": case "win": case "gold": case "golden": return "\ud83d\udc51";
                case "money": case "cash": case "rich": case "diamond": case "diamonds": return "\ud83d\udc8e";
                case "rose": case "flower": case "flowers": case "bloom": case "petals": return "\ud83c\udf39";
                case "tree": case "trees": case "forest": case "woods": case "leaf": case "leaves": case "branch": case "branches": return "\ud83c\udf3f";
                case "angel": case "heavenly": case "bless": case "grace": case "pray": return "\ud83d\udd4a\ufe0f";
                case "devil": case "demon": case "sin": case "crazy": case "danger": case "dangerous": return "\ud83d\ude08";
                case "ghost": case "haunt": case "fade": case "fading": case "gone": return "\ud83d\udc7b";
                case "smile": case "laugh": case "happy": case "joy": case "good": return "\ud83d\ude0a";
                case "hands": case "hand": case "high": case "up": return "\ud83d\ude4c";
                case "wine": case "drink": case "drunk": case "glass": case "party": case "club": return "\ud83e\udd42";
                    default:return null;
                }
            }

            static string Decorate(string word,ref int count,int max)
            {
                var symbol=count<max ? Emoji(word) : null;
                if(string.IsNullOrEmpty(symbol))return word;
                count++;
                return word+" "+symbol;
            }

            static string DecorateLine(string text)
            {
                var result=new StringBuilder();
                int count=0;
                foreach(string token in text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
                {
                    if(result.Length>0)result.Append(' ');
                    result.Append(Decorate(token,ref count,3));
                }
                return result.ToString();
            }

            static void Zoom(UIElement element,double from)
            {
                var scale=new ScaleTransform(from,from);
                element.RenderTransformOrigin=new Point(.5,.5);
                element.RenderTransform=scale;
                var lift=new DoubleAnimation(from,1,TimeSpan.FromMilliseconds(210)) {
                    EasingFunction=new BackEase {EasingMode=EasingMode.EaseOut,Amplitude=.42}};
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,lift);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,lift);
            }

            static void Entrance(UIElement element,double x,double y)
            {
                var scale=new ScaleTransform(.91,.91);
                var shift=new TranslateTransform(x,y);
                var group=new TransformGroup();
                group.Children.Add(scale);group.Children.Add(shift);
                element.RenderTransformOrigin=new Point(.5,.5);
                element.RenderTransform=group;
                var slide=new ExponentialEase {EasingMode=EasingMode.EaseOut,Exponent=4};
                var bounce=new BackEase {EasingMode=EasingMode.EaseOut,Amplitude=.36};
                if(Math.Abs(x)>.1)shift.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(x,0,TimeSpan.FromMilliseconds(260)){EasingFunction=slide});
                shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,0,TimeSpan.FromMilliseconds(240)){EasingFunction=slide});
                var grow=new DoubleAnimation(.91,1,TimeSpan.FromMilliseconds(260)){EasingFunction=bounce};
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,grow);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,grow);
                element.BeginAnimation(OpacityProperty,new DoubleAnimation(.2,1,TimeSpan.FromMilliseconds(200)){EasingFunction=slide});
            }

            TextBlock ContextLine(string text,bool above)
            {
                return new TextBlock { Text=text,FontFamily=font,FontSize=Math.Max(13,size*.36),
                    FontWeight=FontWeights.SemiBold,Foreground=dim,Opacity=above?.42:.50,
                    TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,
                    Margin=above?new Thickness(0,0,0,8):new Thickness(0,10,0,0) };
            }

            StackPanel Kinetic()
            {
                var stack=new StackPanel {HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=680};
                if(!string.IsNullOrEmpty(previous))stack.Children.Add(ContextLine(previous,true));
                var wrap=new WrapPanel {HorizontalAlignment=HorizontalAlignment.Center};
                Color c=accent.Color;
                var highlight=c.R*.299+c.G*.587+c.B*.114>105?accent:Brushes.White;
                int count=0;
                for(int i=0;i<words.Length;i++)
                {
                    string value=words[i].Trim();
                    if(value.Length==0)continue;
                    string text=Decorate(value,ref count,2);
                    if(i==Word)
                    {
                        var pill=new Border {Background=highlight,CornerRadius=new CornerRadius(6),
                            Padding=new Thickness(9,1,9,3),Margin=new Thickness(5,2,5,2),VerticalAlignment=VerticalAlignment.Center,
                            Child=new TextBlock {Text=text,FontFamily=font,FontSize=Math.Max(22,size*.92),
                                FontWeight=FontWeights.Black,Foreground=Brushes.Black}};
                        if(newWord)Entrance(pill,0,4);
                        wrap.Children.Add(pill);
                    }
                    else
                    {
                        bool sung=i<=Word;
                        wrap.Children.Add(new TextBlock {Text=text,FontFamily=font,
                            FontSize=sung?Math.Max(20,size*.88):Math.Max(16,size*.72),FontWeight=FontWeights.Bold,
                            FontStyle=i==0 && words.Length>2?FontStyles.Italic:FontStyles.Normal,
                            Foreground=sung?primary:dim,Opacity=sung?.96:.42,
                            Margin=new Thickness(6,2,6,2),VerticalAlignment=VerticalAlignment.Center});
                    }
                }
                stack.Children.Add(wrap);
                if(!string.IsNullOrEmpty(next))stack.Children.Add(ContextLine(next,false));
                return stack;
            }

            Border Code()
            {
                var mono=ThemePalette.MonoFont;
                var stack=new StackPanel();
                if(!string.IsNullOrEmpty(previous))
                    stack.Children.Add(new TextBlock {Text="// "+previous,FontFamily=mono,FontSize=Math.Max(12,size*.34),
                        Foreground=dim,Opacity=.55,Margin=new Thickness(0,0,0,8)});
                var line=new TextBlock {FontFamily=mono,FontSize=Math.Max(18,size*.72),
                    FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap};
                line.Inlines.Add(new Run("> "){Foreground=accent});
                for(int i=0;i<words.Length;i++)
                    line.Inlines.Add(new Run(words[i]){Foreground=i==Word?accent:i<Word?primary:dim});
                line.Inlines.Add(new Run("_"){Foreground=Paint(255,255,75,110)});
                stack.Children.Add(line);
                if(!string.IsNullOrEmpty(next))
                    stack.Children.Add(new TextBlock {Text="/* next: "+next+" */",FontFamily=mono,FontSize=Math.Max(12,size*.32),
                        Foreground=dim,Opacity=.5,Margin=new Thickness(0,10,0,0)});
                var c=accent.Color;
                return new Border {CornerRadius=new CornerRadius(12),Background=Paint(overlay?195:160,14,16,22),
                    BorderBrush=Paint(95,c.R,c.G,c.B),BorderThickness=new Thickness(1),Padding=new Thickness(24,18,24,18),
                    HorizontalAlignment=HorizontalAlignment.Center,Child=stack};
            }


            static Path Tail(bool right,Brush fill)
            {
                return new Path { Data=Geometry.Parse(right?"M 0,0 Q 5,8 12,10 Q 3,11 0,8 Z":"M 12,0 Q 7,8 0,10 Q 9,11 12,8 Z"),
                    Fill=fill,HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,
                    VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,1)};
            }

            StackPanel Messages(string subtitle)
            {
                bool right=Index%2==0;
                var stack=new StackPanel {Width=overlay?590:610,HorizontalAlignment=HorizontalAlignment.Center};
                if(!string.IsNullOrEmpty(previous))
                {
                    var prior=new Grid {HorizontalAlignment=right?HorizontalAlignment.Left:HorizontalAlignment.Right,
                        MaxWidth=440,Margin=new Thickness(0,0,0,12)};
                    var info=new StackPanel();
                    info.Children.Add(new TextBlock {Text=DecorateLine(previous),FontFamily=font,FontSize=Math.Max(14,size*.42),
                        FontWeight=FontWeights.SemiBold,Foreground=Paint(235,255,255,255),TextWrapping=TextWrapping.Wrap});
                    info.Children.Add(new TextBlock {Text="\ud83d\udccd "+(string.IsNullOrEmpty(subtitle)?"Arctic hood Live Lyrics":subtitle),
                        FontFamily=ThemePalette.BodyFont,FontSize=Math.Max(11,size*.27),Foreground=Paint(155,255,255,255),
                        Margin=new Thickness(0,4,0,0)});
                    var grey=Paint(232,36,36,44);
                    prior.Children.Add(new Border {CornerRadius=right?new CornerRadius(20,20,20,5):new CornerRadius(20,20,5,20),
                        Background=grey,BorderBrush=Paint(52,255,255,255),BorderThickness=new Thickness(1),
                        Padding=new Thickness(18,11,18,11),Margin=right?new Thickness(8,0,0,0):new Thickness(0,0,8,0),Child=info});
                    prior.Children.Add(Tail(!right,grey));
                    stack.Children.Add(prior);
                }
                var bubble=new Grid {HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,MaxWidth=460};
                var top=right?Color.FromRgb(42,152,255):Color.FromRgb(118,62,232);
                var bottom=right?Color.FromRgb(10,120,248):Color.FromRgb(82,38,185);
                var gradient=new LinearGradientBrush(top,bottom,90);gradient.Freeze();
                var wrap=new WrapPanel {VerticalAlignment=VerticalAlignment.Center};
                int count=0;
                for(int i=0;i<words.Length;i++)
                {
                    string text=Decorate(words[i].Trim(),ref count,2);
                    if(i==Word)
                    {
                        var chip=new Border {CornerRadius=new CornerRadius(8),Background=Paint(72,255,255,255),
                            Padding=new Thickness(6,1,6,2),Margin=new Thickness(0,-1,4,-2),VerticalAlignment=VerticalAlignment.Center,
                            Child=new TextBlock {Text=text,FontFamily=font,FontSize=Math.Max(18,size*.56),
                                FontWeight=FontWeights.ExtraBold,Foreground=Brushes.White}};
                        if(newWord && !newLine)Zoom(chip,.9);
                        wrap.Children.Add(chip);
                    }
                    else
                        wrap.Children.Add(new TextBlock {Text=text+(i<words.Length-1?" ":""),FontFamily=font,
                            FontSize=Math.Max(17,size*.54),FontWeight=i<Word?FontWeights.Bold:FontWeights.Medium,
                            Foreground=i<Word?Brushes.White:Paint(145,255,255,255),VerticalAlignment=VerticalAlignment.Center});
                }
                bubble.Children.Add(new Border {CornerRadius=right?new CornerRadius(21,21,5,21):new CornerRadius(21,21,21,5),
                    Background=gradient,BorderBrush=Paint(85,255,255,255),BorderThickness=new Thickness(1,1,1,0),
                    Padding=new Thickness(20,13,22,13),MinWidth=220,Margin=right?new Thickness(0,0,8,0):new Thickness(8,0,0,0),
                    Effect=new DropShadowEffect {Color=right?bottom:top,BlurRadius=18,ShadowDepth=2,Opacity=.45},Child=wrap});
                bubble.Children.Add(Tail(right,new SolidColorBrush(bottom)));
                if(newLine)Entrance(bubble,right?38:-38,12);
                stack.Children.Add(bubble);
                return stack;
            }

            static DoubleAnimation Oscillate(double from,double to,int milliseconds,int phase)
            {
                return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(milliseconds)) {
                    AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
                    BeginTime=phase<0?TimeSpan.Zero:GetSeamlessPhase(milliseconds*2,phase),
                    EasingFunction=new SineEase {EasingMode=EasingMode.EaseInOut}};
            }

            static void Pulse(Polygon star,double center,double from,double to,int period,int phase)
            {
                var scale=new ScaleTransform(1,1,center,center);
                star.RenderTransform=scale;
                var beat=Oscillate(from,to,period,phase);
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,beat);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,beat);
            }

            static Line Link(Point a,Point b,Brush stroke,double width)
            {
                return new Line { X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=stroke,StrokeThickness=width };
            }

            int FirstWord { get {return Math.Max(0,Math.Min(words.Length-5,Word-2));} }

            Viewbox Constellation(bool full)
            {
                const double width=920,height=310,skyWidth=width-245;
                int first=FirstWord, count=Math.Min(5,words.Length-first);
                var panel=new Grid {Width=width,Height=height,HorizontalAlignment=HorizontalAlignment.Center};
                panel.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(240)});
                panel.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(1,GridUnitType.Star)});
                var focus=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)};
                var seal=new Canvas {Width=72,Height=72,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,12)};
                var spin=new RotateTransform();
                Color c=accent.Color;
                var orbit=new Ellipse {Width=66,Height=66,Fill=Paint(56,c.R,c.G,c.B),Stroke=Paint(165,255,255,255),
                    StrokeThickness=1.6,StrokeDashArray=new DoubleCollection {4,3},
                    RenderTransformOrigin=new Point(.5,.5),RenderTransform=spin};
                spin.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromSeconds(8))
                    {RepeatBehavior=RepeatBehavior.Forever,BeginTime=GetSeamlessPhase(8000,0)});
                Canvas.SetLeft(orbit,3);Canvas.SetTop(orbit,3);
                var center=CreateDiamondStar(36,36,17);
                center.Fill=Brushes.White;center.Effect=glow;
                Pulse(center,36,.9,1.24,950,0);
                seal.Children.Add(orbit);seal.Children.Add(center);
                focus.Children.Add(seal);
                focus.Children.Add(new TextBlock {Text=words[Math.Max(0,Math.Min(words.Length-1,Word))].Trim(),
                    FontFamily=font,FontSize=36,FontWeight=FontWeights.ExtraBold,Foreground=primary,
                    HorizontalAlignment=HorizontalAlignment.Center,TextAlignment=TextAlignment.Center,
                    TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=230,Effect=glow});
                if(newWord)Zoom(focus,.86);
                Grid.SetColumn(focus,0);panel.Children.Add(focus);

                var sky=new Canvas {Width=skyWidth,Height=height,ClipToBounds=false};
                for(int i=0;i<14;i++)
                {
                    double x=skyWidth*.04+(i*113+Index*37)%Math.Max(140,skyWidth-30);
                    double y=18+(i*67+Word*23)%Math.Max(50,height-36);
                    var star=CreateDiamondStar(x,y,i%3==0?4:2.4);
                    star.Fill=Brushes.White;
                    star.BeginAnimation(OpacityProperty,Oscillate(.2,.85,1200+i%4*350,i*180));
                    sky.Children.Add(star);
                }
                var points=new Point[count];
                double step=(skyWidth-140)/(count-1);
                for(int i=0;i<count;i++)
                {
                    double y=height*(i%2==0?.32:.68)+Math.Sin((first+i)*1.6+Index)*16;
                    points[i]=new Point(70+step*i,Math.Max(56,Math.Min(height-56,y)));
                }
                for(int i=0;i<count-1;i++)
                {
                    bool done=first+i<Word;
                    sky.Children.Add(Link(points[i],points[i+1],done?Brushes.White:Paint(135,255,255,255),done?2.4:1.35));
                }
                if(count>=4)sky.Children.Add(Link(points[0],points[2],Paint(72,255,255,255),1));
                for(int i=0;i<count;i++)
                {
                    int j=first+i;
                    bool hot=j==Word, sung=j<=Word, above=i%2==0;
                    var drift=new TranslateTransform();
                    var node=new Grid {Width=170,Height=110,RenderTransform=drift};
                    drift.BeginAnimation(TranslateTransform.YProperty,Oscillate(-5.5,5.5,1750+i%3*320,i*280));
                    var holder=new Canvas {Width=36,Height=36,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                    var star=CreateDiamondStar(18,18,hot?15:sung?9:6);
                    star.Fill=hot?accent:sung?Brushes.White:Paint(175,255,255,255);
                    if(hot){star.Effect=glow;Pulse(star,18,.92,1.28,700,-1);}
                    holder.Children.Add(star);node.Children.Add(holder);
                    var label=new TextBlock {Text=words[j].Trim(),FontFamily=font,FontSize=hot?28:22,
                        FontWeight=hot?FontWeights.ExtraBold:FontWeights.SemiBold,Foreground=hot?Brushes.White:sung?primary:Paint(185,255,255,255),
                        TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
                        VerticalAlignment=above?VerticalAlignment.Top:VerticalAlignment.Bottom,
                        Margin=new Thickness(0,above?2:0,0,above?0:2),TextTrimming=TextTrimming.CharacterEllipsis};
                    if(hot && newWord)Zoom(label,.86);
                    node.Children.Add(label);
                    Canvas.SetLeft(node,points[i].X-85);Canvas.SetTop(node,points[i].Y-55);
                    sky.Children.Add(node);
                }
                Grid.SetColumn(sky,1);panel.Children.Add(sky);
                return new Viewbox {Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,
                    MaxWidth=full?1180:780,MaxHeight=full?420:265,HorizontalAlignment=HorizontalAlignment.Center,Child=panel};
            }


            static void Leaf(Canvas canvas,Geometry shape,Brush fill,double x,double y,double angle,double amp,int period,int offset)
            {
                var turn=new RotateTransform(angle);
                var leaf=new Path {Data=shape,Fill=fill,RenderTransformOrigin=new Point(0,.5),RenderTransform=turn};
                turn.BeginAnimation(RotateTransform.AngleProperty,Oscillate(angle-amp,angle+amp,period,offset));
                Canvas.SetLeft(leaf,x);Canvas.SetTop(leaf,y);
                canvas.Children.Add(leaf);
            }

            Canvas Branches()
            {
                int first=FirstWord,count=Math.Min(5,words.Length-first);
                double w=overlay?790:800,h=overlay?235:265;
                var canvas=new Canvas {Width=w,Height=h,HorizontalAlignment=HorizontalAlignment.Center};
                var rotate=new RotateTransform();
                var slide=new TranslateTransform();
                var group=new TransformGroup();
                group.Children.Add(rotate);group.Children.Add(slide);
                canvas.RenderTransformOrigin=new Point(.06,.58);
                canvas.RenderTransform=group;
                rotate.BeginAnimation(RotateTransform.AngleProperty,Oscillate(-2.5,2.5,2200,0));
                slide.BeginAnimation(TranslateTransform.XProperty,Oscillate(-7.5,7.5,2200,0));
                double span=w-140, step=count>1?span/(count-1):0, left=h*.64,right=h*.42;
                var stem=new PathGeometry();
                var trunk=new PathFigure {StartPoint=new Point(16,left)};
                trunk.Segments.Add(new BezierSegment(new Point(w*.28,left-38),new Point(w*.62,right+34),new Point(w-34,right),true));
                stem.Figures.Add(trunk);
                canvas.Children.Add(new Path {Data=stem,Stroke=new LinearGradientBrush(Color.FromRgb(138,98,68),Color.FromRgb(92,146,102),0),
                    StrokeThickness=6.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
                canvas.Children.Add(new Path {Data=stem,Stroke=Paint(95,224,198,166),StrokeThickness=1.6,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,RenderTransform=new TranslateTransform(0,-1.6)});
                Geometry shape=Geometry.Parse("M 0,0 C 5,-6 13,-6 17,0 C 13,6 5,6 0,0 Z");
                for(int i=0;i<count;i++)
                {
                    int j=first+i;
                    bool hot=j==Word,sung=j<=Word,above=i%2==0;
                    double t=count>1?(double)i/(count-1):.5;
                    double x=72+(count>1?step*i:span*.5);
                    double y=left+(right-left)*t-Math.Sin(t*Math.PI)*14;
                    double tipX=x+46,tipY=above?h*.22+i%2*10:h*.78-i%2*10;
                    var branch=new PathGeometry();
                    var twig=new PathFigure {StartPoint=new Point(x-18,y)};
                    twig.Segments.Add(new QuadraticBezierSegment(new Point(x+18,y+(above?-36:36)),new Point(tipX,tipY),true));
                    branch.Figures.Add(twig);
                    canvas.Children.Add(new Path {Data=branch,Stroke=sung?
                        (Brush)new LinearGradientBrush(Color.FromRgb(118,168,114),Color.FromRgb(152,232,165),0):Paint(120,122,172,128),
                        StrokeThickness=hot?3.2:sung?2.4:1.7,StrokeEndLineCap=PenLineCap.Round});
                    Leaf(canvas,shape,hot?Paint(235,134,236,158):Paint(sung?175:85,102,186,124),
                        (x+tipX)*.52-4,(y+tipY)*.52,above?-48:42,hot?16:9,1100+i%3*180,i*230);
                    Leaf(canvas,shape,hot?Paint(215,182,250,188):Paint(sung?145:65,88,162,112),
                        tipX-10,tipY+(above?4:-4),above?-14:14,hot?18:11,950+i%2*240,i*370);
                    var pill=new Border {CornerRadius=new CornerRadius(999),
                        Background=hot?Paint(215,126,224,154):Paint(sung?135:45,22,34,28),
                        BorderBrush=hot?Brushes.White:Paint(sung?155:55,160,235,175),
                        BorderThickness=new Thickness(hot?1.5:1),Padding=new Thickness(12,4,12,5)};
                    if(hot)pill.Effect=glow;
                    pill.Child=new TextBlock {Text=words[j].Trim(),FontFamily=font,
                        FontSize=hot?Math.Max(19,size*.56):Math.Max(15,size*.44),
                        FontWeight=hot?FontWeights.ExtraBold:FontWeights.SemiBold,
                        Foreground=hot?Paint(255,10,24,14):sung?Brushes.White:dim,Opacity=sung?1:.65};
                    if(hot && newWord)Zoom(pill,.84);
                    Canvas.SetLeft(pill,Math.Max(6,tipX-42));
                    Canvas.SetTop(pill,above?Math.Max(4,tipY-36):Math.Min(h-40,tipY+8));
                    canvas.Children.Add(pill);
                }
                return canvas;
            }
        }
    }
}
