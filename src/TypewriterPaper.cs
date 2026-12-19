using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sonora
{
    // Style 18 only. Ink is derived from audio time, so pause and seek cannot desynchronise it.
    internal sealed class TypewriterPaper : FrameworkElement
    {
        List<SyncedLyricLine> song;
        int index;
        TimeSpan duration;
        string ink="", previous="";
        readonly Typeface face=new Typeface(new FontFamily("Courier New, Nirmala UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);

        internal static void Show(Panel host,List<SyncedLyricLine> lines,int idx,TimeSpan pos,TimeSpan length)
        {
            var box=host.Children.Count==1?host.Children[0] as Viewbox:null;
            var view=box==null?null:box.Child as TypewriterPaper;
            if(view==null){
                view=new TypewriterPaper { Width=900,Height=630 };
                host.Children.Clear();
                host.Children.Add(new Viewbox {Child=view,Stretch=Stretch.Uniform,
                    StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
            }
            view.song=lines;view.index=idx;view.duration=length;view.Sample(pos);
        }

        internal void Sample(TimeSpan position)
        {
            if(song==null||index<0||index>=song.Count)return;
            string[] words;double[] progress;
            WordTimingHelper.GetWordSweepStates(song,index,position,duration,out words,out progress);
            var text=new StringBuilder();
            for(int i=0;i<words.Length;i++){
                int[] starts=StringInfo.ParseCombiningCharacters(words[i]);
                int count=Math.Max(0,Math.Min(starts.Length,(int)Math.Floor(starts.Length*progress[i]+.0001)));
                if(count>0)text.Append(words[i].Substring(0,count==starts.Length?words[i].Length:starts[count]));
            }
            string prior=index>0?song[index-1].Text:"";
            string value=text.ToString();
            if(value==ink&&prior==previous)return;
            ink=value;previous=prior;InvalidateVisual();
        }

        static Brush Paint(byte r,byte g,byte b){var c=new SolidColorBrush(Color.FromRgb(r,g,b));c.Freeze();return c;}
        FormattedText Text(string s,double size){
            return new FormattedText(s,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,Paint(45,23,45));
        }
        protected override void OnRender(DrawingContext dc)
        {
            // Rounded pink paper, dark roller, pink carriage and three indicator lights.
            dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(213,180,207),Color.FromRgb(191,150,185),120),
                new Pen(Paint(234,214,232),2),new Rect(12,10,876,455),98,98);
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(207,172,199),Color.FromRgb(187,146,181),90),null,new Rect(0,445,900,185));
            dc.PushClip(new RectangleGeometry(new Rect(110,110,680,310)));
            double x=174,y=270;
            if(!string.IsNullOrWhiteSpace(previous)){
                var prev=Text(previous,25);prev.MaxTextWidth=595;prev.MaxTextHeight=88;
                dc.PushOpacity(.72);dc.DrawText(prev,new Point(x,185));dc.Pop();
            }
            // Draw graphemes individually so the carriage follows the actual glyph widths.
            var elements=StringInfo.GetTextElementEnumerator(ink);
            while(elements.MoveNext()){
                string value=(string)elements.Current;
                var glyph=Text(value,29);
                if(x+glyph.WidthIncludingTrailingWhitespace>780){x=174;y+=38;}
                if(y>385){y=347;}
                dc.DrawText(glyph,new Point(x,y));x+=glyph.WidthIncludingTrailingWhitespace;
            }
            dc.DrawRectangle(Paint(45,23,45),null,new Rect(x+1,y+4,2,30));
            dc.Pop();
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(Color.FromRgb(22,16,25),0),new GradientStop(Color.FromRgb(82,66,80),.32),
                new GradientStop(Color.FromRgb(8,7,11),.65),new GradientStop(Color.FromRgb(49,34,48),1)},90),
                new Pen(Paint(35,19,34),3),new Rect(0,441,900,20));
            dc.DrawRoundedRectangle(Paint(24,16,25),null,new Rect(0,434,16,35),3,3);
            dc.DrawRoundedRectangle(Paint(24,16,25),null,new Rect(884,434,16,35),3,3);
            double carriage=Math.Max(65,Math.Min(835,x));
            dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(223,190,215),Color.FromRgb(188,145,177),100),
                new Pen(Paint(163,119,153),1),new Rect(carriage-60,429,120,58),17,17);
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(66,49,63),Color.FromRgb(231,202,222),0),null,new Rect(carriage-4,397,8,32));
            for(int i=0;i<3;i++)dc.DrawRectangle(Paint(41,22,37),null,new Rect(carriage-11,390+i*4,22,2));
            for(int i=0;i<3;i++)dc.DrawEllipse(i==0?Paint(183,152,126):Paint(89,50,71),null,new Point(carriage-33+i*12,450),3.5,3.5);
            // Small paper grain remains static as the lyric clock advances.
            for(int i=0;i<95;i++){
                double px=35+(i*113)%824,py=28+(i*157)%390;
                dc.PushOpacity(.07);dc.DrawEllipse(Paint(71,39,64),null,new Point(px,py),.8,.8);dc.Pop();
            }
        }
    }
}


