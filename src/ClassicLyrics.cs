using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Sonora
{
    // Transparent lyrics over the album or weather layer. A line owns its words
    // for its entire lifetime; highlighting does not rebuild the background.
    internal sealed class ClassicLyrics : Grid
    {
        readonly List<SyncedLyricLine> lines;
        readonly int index,style;
        readonly double size;
        readonly FontFamily font;
        readonly Color accent;
        readonly Brush primary,dim;
        readonly string mainColor,mutedColor;
        readonly List<Border> tiles = new List<Border>();
        readonly List<TextBlock> captions = new List<TextBlock>();
        readonly string previous,next;
        readonly Brush spot,ink;
        int current=-2;

        internal static void Show(Panel host,List<SyncedLyricLine> lines,int idx,int style,double size,
            string font,Color accent,Brush primary,Brush dim,bool overlay,TimeSpan position,TimeSpan duration)
        {
            var box=host.Children.Count==1?host.Children[0] as Viewbox:null;
            var view=box==null?null:box.Child as ClassicLyrics;
            string[] words;
            int word=WordTimingHelper.GetActiveWordIndex(lines,idx,position,duration,out words);
            if(view==null || view.lines!=lines || view.index!=idx || view.style!=style || view.size!=size ||
                view.font.Source!=font || view.accent!=accent || view.mainColor!=primary.ToString() ||
                view.mutedColor!=dim.ToString())
            {
                view=new ClassicLyrics(lines,idx,style,size,font,accent,primary,dim,overlay,words);
                host.Children.Clear();
                host.Children.Add(new Viewbox { Child=view, StretchDirection=StretchDirection.DownOnly,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center });
            }
            view.Highlight(word);
        }

        static SolidColorBrush Paint(byte r,byte g,byte b,byte a=255)
        {
            var brush=new SolidColorBrush(Color.FromArgb(a,r,g,b));brush.Freeze();return brush;
        }

        ClassicLyrics(List<SyncedLyricLine> song,int idx,int id,double em,string face,Color color,
            Brush main,Brush muted,bool overlay,string[] words)
        {
            lines=song;index=idx;style=id;size=em;accent=color;
            primary=main;dim=muted;
            mainColor=main.ToString();mutedColor=muted.ToString();
            font=new FontFamily(string.IsNullOrEmpty(face)?"Segoe UI":face);
            previous=idx>0 && !song[idx-1].IsInstrumental?song[idx-1].Text:"";
            next=idx+1<song.Count && !song[idx+1].IsInstrumental?song[idx+1].Text:"";
            bool weather=VerciLyricsRenderer.IsWeatherStyle(id);
            if(weather){primary=Brushes.White;dim=Paint(255,255,255,167);}
            spot=color.R*.299+color.G*.587+color.B*.114>105?new SolidColorBrush(color):Brushes.White;
            ink=Brushes.Black;
            if(id==2){spot=Paint(108,246,197);primary=Brushes.White;dim=Paint(198,210,223,193);}
            if(id==3)spot=Paint(255,226,140);
            if(id==4)spot=Paint(186,244,151);
            if(id==5){spot=Paint(255,239,172);dim=Paint(255,255,255,190);}
            if(id==7)spot=Paint(138,227,255);
            if(id==10)spot=Paint(255,218,63);
            if(id==13)spot=Paint(213,176,255);
            if(id==14)spot=Paint(255,231,147);
            if(id==18){primary=Paint(44,35,27);dim=Paint(95,78,59,190);spot=Paint(255,222,115);ink=primary;}
            MaxWidth=overlay?780:920;
            var stack=new StackPanel {HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var strip=Words(words);
            if(id==2)
            {
                stack.Width=700;
                var top=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(4,0,0,15) };
                foreach(var c in new[]{Paint(255,102,98),Paint(255,193,77),Paint(94,218,128)})
                    top.Children.Add(new Ellipse {Width=10,Height=10,Fill=c,Margin=new Thickness(0,0,6,0)});
                top.Children.Add(Caption("lyrics.lrc",13,Paint(169,186,206),1));
                stack.Children.Add(top);
                if(!string.IsNullOrWhiteSpace(previous))stack.Children.Add(CodeLine(idx-1,Caption(previous,em*.58,dim,.75)));
                stack.Children.Add(CodeLine(idx,strip));
                if(!string.IsNullOrWhiteSpace(next))stack.Children.Add(CodeLine(idx+1,Caption(next,em*.58,dim,.75)));
                Children.Add(new Border { Background=Paint(14,18,28,232),CornerRadius=new CornerRadius(12),Padding=new Thickness(23,17,23,20),Child=stack });
            }
            else if(id==5)
            {
                stack.Width=708;
                bool right=idx%2==1;
                if(!string.IsNullOrWhiteSpace(previous))stack.Children.Add(Bubble(Caption(previous,em*.56,Brushes.White,.77),!right,false));
                var speech=Bubble(strip,right,true);
                stack.Children.Add(speech);
                if(!string.IsNullOrWhiteSpace(next))stack.Children.Add(Bubble(Caption(next,em*.54,Brushes.White,.72),!right,false));
                Slide(speech,right?24:-24,10);
                Children.Add(stack);
            }
            else
            {
                if(id==3 || id==4)Children.Add(Decorations(id==4));
                if(id==18)
                {
                    stack.Width=700;
                    stack.Children.Add(Caption(song[idx].Timestamp.ToString(@"mm\:ss"),14,dim,1));
                }
                if(!string.IsNullOrWhiteSpace(previous))
                    stack.Children.Add(Caption(previous,Math.Max(13,em*(id==0?.36:.58)),dim,id==0?.52:.78));
                stack.Children.Add(strip);
                if(!string.IsNullOrWhiteSpace(next))
                    stack.Children.Add(Caption(next,Math.Max(13,em*(id==0?.36:.54)),dim,id==0?.61:.86));
                if(id==18)
                {
                    var sheet=new Border { Background=new LinearGradientBrush(Color.FromRgb(254,248,228),Color.FromRgb(231,218,188),90),
                        CornerRadius=new CornerRadius(3),Child=stack, Padding=new Thickness(32,19,32,25), Margin=new Thickness(14),
                        Effect=new DropShadowEffect { ShadowDepth=5, BlurRadius=14,Opacity=.42 } };
                    sheet.LayoutTransform=new RotateTransform(-1.4);
                    Children.Add(sheet);
                }
                else
                {
                    if(id==6){stack.LayoutTransform=new SkewTransform(-8,-5);stack.Margin=new Thickness(17,24,17,24);}
                    if(weather)stack.Effect=new DropShadowEffect {Color=Colors.Black,ShadowDepth=2,BlurRadius=10,Opacity=.65};
                    Children.Add(stack);
                }
                Slide(stack,0,id==18?-12:9);
            }
        }

        TextBlock Caption(string text,double em,Brush brush,double alpha)
        {
            return new TextBlock { Text=text,TextAlignment=style==2?TextAlignment.Left:TextAlignment.Center,
                FontFamily=style==2 || style==18?ThemePalette.MonoFont:font, FontSize=Math.Max(11,em),
                FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap, MaxWidth=style==5?550:680,
                Margin=new Thickness(5,4,5,4),Foreground=brush,Opacity=alpha };
        }

        FrameworkElement CodeLine(int i,FrameworkElement line)
        {
            var row=new DockPanel { Margin=new Thickness(0,4,0,4) };
            var stamp=Caption("["+lines[i].Timestamp.ToString(@"mm\:ss")+"]",size*.54,i==index?spot:Paint(132,144,166),1);
            stamp.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(stamp);row.Children.Add(line);
            return row;
        }

        Border Bubble(FrameworkElement content,bool right,bool lit)
        {
            return new Border { Child=content, MaxWidth=632, HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,
                Background=lit?Paint(53,105,213):Paint(30,32,46,183),Padding=new Thickness(16,7,16,7),
                Margin=new Thickness(4,6,4,6),CornerRadius=new CornerRadius(22,22,right?4:22,right?22:4) };
        }

        static string Symbol(string text)
        {
            switch(text.Trim('!',',','.','?').ToLowerInvariant()){
                case "city":case "street":return "\ud83d\udccd";
                case "light":case "lights":case "shine":return "\u2728";
                case "love":case "heart":return "\u2665";
                case "night":case "moon":case "dark":return "\u263e";
                case "star":case "stars":return "\u2605";
                case "sun":case "day":return "\u2600";
                case "rain":return "\u2602";
                default:return "";
            }
        }

        FrameworkElement Words(string[] tokens)
        {
            var wrap=new WrapPanel { MaxWidth=style==5?580:style==0?680:style==4?578:790,
                HorizontalAlignment=style==2?HorizontalAlignment.Left:HorizontalAlignment.Center,
                Margin=new Thickness(4,style==5?1:8,4,style==5?1:8) };
            int symbols=0;
            for(int i=0;i<tokens.Length;i++)
            {
                string raw=tokens[i].Trim();
                string symbol=(style==0||style==5)&&symbols<2?Symbol(raw):"";
                if(symbol.Length!=0){symbols++;raw+=" "+symbol;}
                var label=new TextBlock {Text=raw,FontFamily=style==2 || style==18?ThemePalette.MonoFont:font,
                    FontSize=size*(style==5?.81:style==2||style==18?.78:.94),FontWeight=FontWeights.Bold,
                    FontStyle=style==0&&i==0&&tokens.Length>2?FontStyles.Italic:FontStyles.Normal,
                    TextWrapping=TextWrapping.Wrap,MaxWidth=wrap.MaxWidth-46};
                var tile=new Border {Child=label,CornerRadius=new CornerRadius(6),Margin=new Thickness(4,3,4,3),
                    VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new Point(.5,.5)};
                if(style==0 || style==18)tile.Padding=new Thickness(7,1,7,3);
                if(style==6 || style==10){
                    tile.Padding=new Thickness(11,4,11,6);
                    tile.BorderThickness=new Thickness(2);
                    tile.BorderBrush=Paint(18,15,27);
                    tile.Effect=new DropShadowEffect { Color=Color.FromRgb(14,10,20),Direction=294,ShadowDepth=6,BlurRadius=1,Opacity=.85 };
                    tile.Margin=new Thickness(6,7,6,9);
                    if(style==10){
                        tile.LayoutTransform=new RotateTransform(i%2==0?-5:4);
                        label.FontFamily=new FontFamily("Impact, Arial Black, Segoe UI");
                        label.Text=raw.ToUpperInvariant();
                    }
                }
                if(style==3 || style==4){
                    var drift=new TranslateTransform();
                    label.RenderTransform=drift;
                    if(SystemParameters.ClientAreaAnimation)
                        drift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-4,4,TimeSpan.FromMilliseconds(1700+i%3*300)){
                            BeginTime=TimeSpan.FromMilliseconds(-370*i),AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
                            EasingFunction=new SineEase {EasingMode=EasingMode.EaseInOut}});
                }
                wrap.Children.Add(tile);tiles.Add(tile);captions.Add(label);
            }
            return wrap;
        }

        void Highlight(int word)
        {
            if(word==current)return;
            current=word;
            for(int i=0;i<tiles.Count;i++){
                var tile=tiles[i];var label=captions[i];
                bool hot=i==word,sung=i<word;
                Brush normal=style==5?Brushes.White:primary;
                label.Foreground=hot?spot:sung?normal:dim;
                if(style==0 || style==18){
                    tile.Background=hot?spot:Brushes.Transparent;
                    if(hot)label.Foreground=ink;
                    if(style==0){
                        label.FontSize=size*(hot?.92:sung?.88:.72);
                        label.FontWeight=hot?FontWeights.Black:FontWeights.Bold;
                        label.Opacity=hot||sung?1:.56;
                        tile.Padding=hot?new Thickness(9,1,9,3):new Thickness(0);
                    }
                }
                if(style==6 || style==10){
                    tile.Background=hot?spot:style==10?Brushes.White:Paint(28,30,43);
                    label.Foreground=hot || style==10?Brushes.Black:Brushes.White;
                    tile.Opacity=hot||sung?1:.73;
                }
                if(style==3 || style==4 || style==7 || style==13 || style==14)
                    label.Effect=hot?new DropShadowEffect {Color=((SolidColorBrush)spot).Color,ShadowDepth=0,BlurRadius=13,Opacity=.73}:null;
                if(hot && SystemParameters.ClientAreaAnimation){
                    var zoom=new ScaleTransform();tile.RenderTransform=zoom;
                    var anim=new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(170)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
                    zoom.BeginAnimation(ScaleTransform.ScaleXProperty,anim);
                    zoom.BeginAnimation(ScaleTransform.ScaleYProperty,anim);
                }
            }
        }

        static void Slide(UIElement target,double x,double y)
        {
            if(!SystemParameters.ClientAreaAnimation)return;
            var shift=new TranslateTransform();
            target.RenderTransform=shift;
            var duration=TimeSpan.FromMilliseconds(240);
            shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(x,0,duration));
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,0,duration)
                {EasingFunction=new QuadraticEase {EasingMode=EasingMode.EaseOut}});
        }

        Canvas Decorations(bool plant)
        {
            var canvas=new Canvas {Width=790,Height=224,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
            if(plant)
            {
                var leaf=Geometry.Parse("M0,0 C5,-17 26,-19 40,-14 C33,3 12,6 0,0 Z");
                var stem=Geometry.Parse("M0,208 Q120,136 79,14 M65,144 Q54,101 11,88 M83,96 Q143,66 159,22");
                for(int k=0;k<2;k++){
                    var branch=new Canvas {Width=790,Height=224,RenderTransform=k==0?Transform.Identity:new MatrixTransform(-1,0,0,-1,790,224)};
                    branch.Children.Add(new Path {Data=stem,Stroke=Paint(152,201,139),StrokeThickness=3});
                    double[] xy={31,185,59,151,19,91,85,72,81,25,126,59,145,40};
                    for(int i=0;i<xy.Length;i+=2){
                        var turn=new RotateTransform();
                        var blade=new Path {Data=leaf,Fill=Paint(174,231,135,208),RenderTransform=turn};
                        Canvas.SetLeft(blade,xy[i]);Canvas.SetTop(blade,xy[i+1]);
                        double a=i%4==0?-70:8;
                        turn.Angle=a;
                        if(SystemParameters.ClientAreaAnimation)turn.BeginAnimation(RotateTransform.AngleProperty,
                            new DoubleAnimation(a-5,a+5,TimeSpan.FromSeconds(2+i*.13)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
                        branch.Children.Add(blade);
                    }
                    canvas.Children.Add(branch);
                }
            }
            else
            {
                for(int r=0;r<2;r++){
                    var path=new Polyline {Stroke=Paint(221,229,255,102),StrokeThickness=1};
                    canvas.Children.Add(path);
                    for(int i=0;i<8;i++){
                        double x=42+i*100,y=(r==0?15:174)+30*(.5+.5*Math.Sin(71*i+r*47));
                        path.Points.Add(new Point(x,y));
                        var star=new Ellipse {Fill=Brushes.White,Width=5,Height=5,Effect=new DropShadowEffect{ShadowDepth=0,BlurRadius=8,Color=accent}};
                        Canvas.SetLeft(star,x-2);Canvas.SetTop(star,y-2);canvas.Children.Add(star);
                    }
                }
            }
            return canvas;
        }
    }
}
