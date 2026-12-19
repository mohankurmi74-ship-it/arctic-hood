using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Sonora
{
    public sealed class LyricWord
    {
        public TimeSpan Timestamp { get; set; }
        public string Text { get; set; }
    }

    internal sealed class PlainLyricTiming
    {
        private string[] source;
        private TimeSpan duration;
        private List<SyncedLyricLine> lines;

        public List<SyncedLyricLine> Get(string[] text, TimeSpan length)
        {
            if (source == text && Math.Abs((duration-length).TotalSeconds)<.25) return lines;
            source = text;
            duration = length;
            lines = new List<SyncedLyricLine>();
            double step = length.TotalSeconds > 0 ? length.TotalSeconds/Math.Max(1,text.Length) : 4;
            for (int i=0; i<text.Length; i++)
                lines.Add(new SyncedLyricLine { Timestamp=TimeSpan.FromSeconds(i*step), Text=text[i] ?? "" });
            return lines;
        }
    }

    public static class LyricsParser
    {
        private static readonly Regex Lines = new Regex(@"\[(\d+):(\d{1,2}(?:\.\d+)?)\]", RegexOptions.Compiled);
        private static readonly Regex Words = new Regex(@"<(\d+):(\d{1,2}(?:\.\d+)?)>", RegexOptions.Compiled);

        private static TimeSpan Time(string min, string sec)
        {
            return TimeSpan.FromMinutes(int.Parse(min, CultureInfo.InvariantCulture))
                 + TimeSpan.FromSeconds(double.Parse(sec, CultureInfo.InvariantCulture));
        }

        public static List<SyncedLyricLine> Parse(string text)
        {
            List<SyncedLyricLine> result = new List<SyncedLyricLine>();
            if (string.IsNullOrEmpty(text)) return result;

            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                MatchCollection stamps = Lines.Matches(raw);
                if (stamps.Count == 0 || stamps[0].Index != 0) continue;
                int end = 0;
                List<TimeSpan> times = new List<TimeSpan>();
                foreach (Match m in stamps)
                {
                    if (m.Index != end) break;
                    times.Add(Time(m.Groups[1].Value, m.Groups[2].Value));
                    end = m.Index + m.Length;
                }
                string body = raw.Substring(end);
                MatchCollection wm = Words.Matches(body);
                List<LyricWord> words = new List<LyricWord>();
                StringBuilder clean = new StringBuilder();
                if (wm.Count > 0)
                {
                    clean.Append(body.Substring(0, wm[0].Index));
                    for (int i = 0; i < wm.Count; i++)
                    {
                        Match m = wm[i];
                        int start = m.Index + m.Length;
                        int stop = i + 1 < wm.Count ? wm[i + 1].Index : body.Length;
                        string part = body.Substring(start, stop - start);
                        clean.Append(part);
                        if (!string.IsNullOrWhiteSpace(part))
                        {
                            words.Add(new LyricWord { Timestamp = Time(m.Groups[1].Value, m.Groups[2].Value), Text = part });
                        }
                    }
                }
                else
                {
                    clean.Append(body);
                }

                string content = clean.ToString().Trim();
                foreach (TimeSpan t in times)
                {
                    result.Add(new SyncedLyricLine
                    {
                        Timestamp = t,
                        Text = content,
                        Words = times.Count == 1 ? words : new List<LyricWord>()
                    });
                }
            }
            result.Sort(delegate(SyncedLyricLine a, SyncedLyricLine b) { return a.Timestamp.CompareTo(b.Timestamp); });
            return result;
        }

        public static int ActiveLine(List<SyncedLyricLine> lines, TimeSpan position)
        {
            int index = -1;
            if (lines != null)
            {
                for (int i = 0; i < lines.Count && lines[i].Timestamp <= position; i++) index = i;
            }
            return index;
        }

        public static int ActiveWord(SyncedLyricLine line, TimeSpan position)
        {
            int index = -1;
            if (line != null && line.Words != null)
            {
                for (int i = 0; i < line.Words.Count; i++)
                {
                    if (line.Words[i].Timestamp <= position) index = i;
                }
            }
            return index;
        }
    }

    /// <summary>
    /// Verci-inspired visual lyric renderer supporting 12 kinetic, geometric, botanical, bubble, 3D, and trance styles.
    /// </summary>
    public static partial class VerciLyricsRenderer
    {
        public static readonly string[] StyleNames = new string[]
        {
            "Kinetic Glow",
            "Fisheye Lens",
            "Codestyle",
            "Constellation",
            "Branches",
            "Message Bubbles",
            "3D Wall",
            "Raindrop Glass",
            "Neon Vinyl Stage",
            "Liquid Wave",
            "Comic Pop",
            "Aurora Wind",
            "Snowfall Frost",
            "Thunderstorm Neon",
            "Golden Sunset",
            "Cherry Blossom Wind",
            "Fireflies & Embers",
            "Karaoke Spotlight",
            "Typewriter Paper",
            "Equalizer Bars",
            "3D Album Cover",
            "3D Lyrics Tracking",
            "Ocean Waves & Mist",
            "Meteor Shower",
            "Matrix Rain",
            "Receipt",
            "Amber Trail"
        };

        public static bool IsWeatherStyle(int styleIndex)
        {
            return styleIndex == 3 || styleIndex == 7 || styleIndex == 11 || styleIndex == 12 || styleIndex == 13 || styleIndex == 14
                || styleIndex == 15 || styleIndex == 16 || styleIndex == 22 || styleIndex == 23
                || styleIndex == 24;
        }

        public static Border Build3DAlbumCoverCard(
            TrackItem track,
            List<SyncedLyricLine> lines,
            int activeIdx,
            int activeWord,
            TimeSpan pos,
            TimeSpan dur,
            Color accentColor,
            double cardSize,
            string fontFamily)
        {
            return Build3DAlbumCoverCard(track, lines, activeIdx, activeWord, pos, dur, accentColor, cardSize, fontFamily, false);
        }

        internal static Border Build3DAlbumCoverCard(TrackItem track, List<SyncedLyricLine> lines, int activeIdx,
            int activeWord, TimeSpan pos, TimeSpan dur, Color accentColor, double cardSize, string fontFamily, bool original)
        {
            SkewTransform skew3d = new SkewTransform(-2.8, 1.4);
            RotateTransform rot3d = new RotateTransform(-1.2);
            ScaleTransform scale3d = new ScaleTransform(1.0, 1.0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(scale3d);
            tg.Children.Add(skew3d);
            tg.Children.Add(rot3d);

            // Subtle continuous idle 3D perspective breathing
            SineEase breathEase = new SineEase { EasingMode = EasingMode.EaseInOut };
            breathEase.Freeze();
            TimeSpan tiltPh = GetSeamlessPhase(6400, 0);
            skew3d.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(-3.2, 2.2, TimeSpan.FromMilliseconds(3200)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = tiltPh, EasingFunction = breathEase });
            skew3d.BeginAnimation(SkewTransform.AngleYProperty, new DoubleAnimation(1.8, -1.6, TimeSpan.FromMilliseconds(3200)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = tiltPh, EasingFunction = breathEase });
            rot3d.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-1.6, 1.6, TimeSpan.FromMilliseconds(3200)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = tiltPh, EasingFunction = breathEase });

            Border card3d = new Border
            {
                Width = cardSize,
                Height = cardSize,
                CornerRadius = new CornerRadius(14),
                BorderBrush = new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, accentColor.R + 40), (byte)Math.Min(255, accentColor.G + 40), (byte)Math.Min(255, accentColor.B + 40))),
                BorderThickness = new Thickness(1.2, 1.2, 5, 7),
                Background = new SolidColorBrush(Color.FromRgb(12, 14, 22)),
                ClipToBounds = true,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = tg,
                Effect = new DropShadowEffect { Color = accentColor, BlurRadius = 26, ShadowDepth = 6, Opacity = 0.52 },
                Cursor = System.Windows.Input.Cursors.Hand
            };

            card3d.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
            {
                Point p = e.GetPosition(card3d);
                double nx = ((p.X / Math.Max(1, card3d.ActualWidth)) - 0.5) * 2.0;
                double ny = ((p.Y / Math.Max(1, card3d.ActualHeight)) - 0.5) * 2.0;
                skew3d.AngleX = -nx * 5.2;
                skew3d.AngleY = ny * 3.8;
                rot3d.Angle = nx * 3.4;
                scale3d.ScaleX = 1.04;
                scale3d.ScaleY = 1.04;
            };
            card3d.MouseLeave += delegate
            {
                skew3d.AngleX = -2.8;
                skew3d.AngleY = 1.4;
                rot3d.Angle = -1.2;
                scale3d.ScaleX = 1.0;
                scale3d.ScaleY = 1.0;
            };

            Grid layers = new Grid();
            Image art = new Image { Stretch = Stretch.UniformToFill };
            if (track != null) AlbumArtFactory.BindArt(art, track.ArtKey, track.ArtworkUrl);
            layers.Children.Add(art);

            // Diagonal glass 3D sheen highlight
            LinearGradientBrush glassGlint = new LinearGradientBrush(Color.FromArgb(62, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 35);
            glassGlint.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.45));
            glassGlint.Freeze();
            layers.Children.Add(new Border { Background = glassGlint, IsHitTestVisible = false });

            // Bottom gradient scrim for crystal-clear tracked lyrics on the cover
            LinearGradientBrush scrim = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0)
            };
            scrim.GradientStops.Add(new GradientStop(Color.FromArgb(15, 0, 0, 0), 0.0));
            scrim.GradientStops.Add(new GradientStop(Color.FromArgb(165, 6, 8, 16), 0.48));
            scrim.GradientStops.Add(new GradientStop(Color.FromArgb(242, 4, 6, 12), 1.0));
            scrim.Freeze();
            layers.Children.Add(new Border { Background = scrim, IsHitTestVisible = false });

            if (original)
            {
                layers.Children.Add(new Border {
                    Background = new SolidColorBrush(Color.FromArgb(165,10,14,24)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(135,accentColor.R,accentColor.G,accentColor.B)),
                    CornerRadius = new CornerRadius(999), BorderThickness = new Thickness(1),
                    Padding = new Thickness(8,3,8,3), Margin = new Thickness(10,10,0,0),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock { Text = "\u25C8 3D COVER LYRICS", FontFamily = ThemePalette.MonoFont,
                        FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                });
            }
            else
            {
                var edition = new TextBlock { Text = "ARCTIC HOOD    /    " + (activeIdx + 1).ToString("D2"),
                    FontFamily = ThemePalette.MonoFont, FontSize = cardSize >= 240 ? 12 : 10,
                    FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(15),
                    Effect = new DropShadowEffect { ShadowDepth = 1, BlurRadius = 6, Opacity = .8 } };
                layers.Children.Add(edition);
            }

            // Tracked lyrics stack anchored on bottom of album cover
            StackPanel lyricOverlay = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(12, 10, 12, 12)
            };

            FontFamily ff = new FontFamily(string.IsNullOrEmpty(fontFamily) ? "Segoe UI" : fontFamily);
            Color glowBright = Color.FromRgb(
                (byte)Math.Min(255, (int)accentColor.R + 100),
                (byte)Math.Min(255, (int)accentColor.G + 100),
                (byte)Math.Min(255, (int)accentColor.B + 100));
            SolidColorBrush curWordBrush = new SolidColorBrush(glowBright); curWordBrush.Freeze();
            SolidColorBrush dimCoverBrush = new SolidColorBrush(Color.FromArgb(135, 255, 255, 255)); dimCoverBrush.Freeze();

            if (lines != null && activeIdx >= 0 && activeIdx < lines.Count)
            {
                if (activeIdx > 0 && !lines[activeIdx - 1].IsInstrumental)
                {
                    lyricOverlay.Children.Add(new TextBlock
                    {
                        Text = lines[activeIdx - 1].Text ?? "",
                        FontFamily = ff,
                        FontSize = cardSize >= 240 ? 12 : 10,
                        Foreground = dimCoverBrush,
                        Opacity = 0.65,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 0, 0, 3)
                    });
                }

                if (lines[activeIdx].IsInstrumental)
                {
                    lyricOverlay.Children.Add(new TextBlock
                    {
                        Text = "♪ Instrumental Break • • •",
                        FontFamily = ff,
                        FontSize = cardSize >= 240 ? 15 : 12.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = curWordBrush
                    });
                }
                else
                {
                    string[] words;
                    int aw = WordTimingHelper.GetActiveWordIndex(lines, activeIdx, pos, dur, out words);
                    TextBlock tb = new TextBlock
                    {
                        FontFamily = ff,
                        FontSize = cardSize >= 240 ? 17 : 13.5,
                        FontWeight = FontWeights.ExtraBold,
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = cardSize >= 240 ? 22 : 17
                    };
                    if (words != null)
                    {
                        for (int i = 0; i < words.Length; i++)
                        {
                            Run r = new Run(words[i]);
                            if (i == aw) r.Foreground = curWordBrush;
                            else if (i < aw) r.Foreground = Brushes.White;
                            else r.Foreground = dimCoverBrush;
                            tb.Inlines.Add(r);
                        }
                    }
                    tb.Width = cardSize - 34;
                    lyricOverlay.Children.Add(new Viewbox { Child=tb, StretchDirection=StretchDirection.DownOnly,
                        MaxHeight=cardSize*.52, HorizontalAlignment=HorizontalAlignment.Left });
                }
            }
            else if (track != null)
            {
                lyricOverlay.Children.Add(new TextBlock
                {
                    Text = track.Title ?? "",
                    FontFamily = ff,
                    FontSize = cardSize >= 240 ? 16 : 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                lyricOverlay.Children.Add(new TextBlock
                {
                    Text = track.Artist ?? "",
                    FontFamily = ff,
                    FontSize = cardSize >= 240 ? 12 : 10.5,
                    Foreground = dimCoverBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            // Sleek bottom progress bar inside cover
            double frac = (dur.TotalSeconds > 1.0) ? Math.Max(0.0, Math.Min(1.0, pos.TotalSeconds / dur.TotalSeconds)) : 0.0;
            Border progTrack = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                Margin = new Thickness(0, 8, 0, 0)
            };
            progTrack.Child = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = Math.Max(8, (cardSize - 24) * frac),
                Background = curWordBrush
            };
            lyricOverlay.Children.Add(progTrack);

            layers.Children.Add(lyricOverlay);
            card3d.Child = layers;
            return card3d;
        }

        public static void RenderFullWeatherBackdrop(Grid layer, double width, double height, int styleIndex, Color accentColor)
        {
            if (layer == null) return;
            layer.Children.Clear();
            layer.Background = null;
            layer.ClipToBounds = true;
            if (!IsWeatherStyle(styleIndex)) return;

            double w = width > 120 ? width : 1060;
            double h = height > 120 ? height : 720;
            Canvas c = new Canvas { Width = w, Height = h, ClipToBounds = true, IsHitTestVisible = false };

            if (styleIndex == 7) // Fullscreen Raindrop Glass — Pouring rain, vertical condensation trails & bottom ripples
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(225, 8, 17, 32), Color.FromArgb(235, 5, 10, 20), 90)
                });
                c.Children.Add(new Border
                {
                    Width = w,
                    Height = h * 0.28,
                    Background = new LinearGradientBrush(Color.FromArgb(85, 115, 185, 235), Color.FromArgb(0, 115, 185, 235), 90)
                });

                for (int r = 0; r < 64; r++)
                {
                    bool heavy = (r % 3 == 0);
                    double startX = (r * 47.0) % (w + 100);
                    double len = heavy ? (34 + (r % 3) * 14) : (16 + (r % 3) * 8);
                    int cyc = heavy ? (680 + (r % 4) * 80) : (980 + (r % 4) * 110);
                    TimeSpan ph = GetSeamlessPhase(cyc, r * 173);

                    Line streak = new Line
                    {
                        X1 = startX,
                        Y1 = -len - 10,
                        X2 = startX - (heavy ? 12 : 7),
                        Y2 = -10,
                        Stroke = new SolidColorBrush(Color.FromArgb(heavy ? (byte)155 : (byte)(52 + (r % 3) * 24), 165, 226, 255)),
                        StrokeThickness = heavy ? 2.1 : 1.1,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    TranslateTransform tt = new TranslateTransform();
                    streak.RenderTransform = tt;
                    tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, h + len + 60, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -45, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    c.Children.Add(streak);
                }

                // Condensation glass beads trickling down faint wet glass streaks
                for (int d = 0; d < 14; d++)
                {
                    double dx = 35 + ((d * 97.0) % Math.Max(80, w - 70));
                    int trickleMs = 4200 + (d % 4) * 850;
                    TimeSpan dPh = GetSeamlessPhase(trickleMs, d * 431);

                    c.Children.Add(new Line
                    {
                        X1 = dx + 4, Y1 = 0, X2 = dx + 4, Y2 = h,
                        Stroke = new SolidColorBrush(Color.FromArgb(20, 200, 235, 255)),
                        StrokeThickness = 1.2
                    });

                    Ellipse bead = new Ellipse
                    {
                        Width = 8.5,
                        Height = 11.5,
                        Fill = new SolidColorBrush(Color.FromArgb(145, 220, 248, 255)),
                        Stroke = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
                        StrokeThickness = 0.8
                    };
                    Canvas.SetLeft(bead, dx);
                    Canvas.SetTop(bead, 0);
                    TranslateTransform bTt = new TranslateTransform();
                    bead.RenderTransform = bTt;
                    bTt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-15, h + 15, TimeSpan.FromMilliseconds(trickleMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = dPh });
                    c.Children.Add(bead);
                }

                // Water splash ripples near bottom window horizon
                for (int s = 0; s < 12; s++)
                {
                    double sx = 45 + ((s * 119.0) % Math.Max(100, w - 90));
                    double sy = h - 26 - (s % 3) * 14;
                    int spMs = 950 + (s % 3) * 180;
                    TimeSpan spPh = GetSeamlessPhase(spMs, s * 290);
                    Ellipse rip = new Ellipse
                    {
                        Width = 34,
                        Height = 10,
                        Stroke = new SolidColorBrush(Color.FromArgb(145, 175, 235, 255)),
                        StrokeThickness = 1.2,
                        RenderTransformOrigin = new Point(0.5, 0.5)
                    };
                    ScaleTransform rs = new ScaleTransform(0.3, 0.3);
                    rip.RenderTransform = rs;
                    Canvas.SetLeft(rip, sx);
                    Canvas.SetTop(rip, sy);
                    rs.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.25, 2.0, TimeSpan.FromMilliseconds(spMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = spPh });
                    rs.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.25, 1.7, TimeSpan.FromMilliseconds(spMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = spPh });
                    rip.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.75, 0.0, TimeSpan.FromMilliseconds(spMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = spPh });
                    c.Children.Add(rip);
                }
            }
            else if (styleIndex == 11) // Fullscreen Aurora Wind
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(230, 5, 18, 28), Color.FromArgb(238, 16, 10, 34), 115)
                });
                SineEase sine = new SineEase { EasingMode = EasingMode.EaseInOut };
                sine.Freeze();

                // Twinkling starry Arctic sky
                for (int st = 0; st < 28; st++)
                {
                    Polygon star = CreateDiamondStar(24 + (st * 137.0) % Math.Max(80, w - 48), 18 + (st * 79.0) % Math.Max(60, h * 0.65), (st % 3 == 0) ? 3.2 : 1.9);
                    star.Fill = Brushes.White;
                    int stMs = 1600 + (st % 4) * 450;
                    star.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.20, 0.85, TimeSpan.FromMilliseconds(stMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(stMs * 2, st * 211), EasingFunction = sine });
                    c.Children.Add(star);
                }

                // 3 wide layered sinuous Aurora Borealis curtains
                Color[] auA = { Color.FromArgb(145, 70, 248, 182), Color.FromArgb(120, 48, 212, 245), Color.FromArgb(115, 175, 110, 255) };
                Color[] auB = { Color.FromArgb(135, 155, 115, 255), Color.FromArgb(120, 95, 245, 195), Color.FromArgb(115, 65, 210, 255) };
                for (int cur = 0; cur < 3; cur++)
                {
                    PathGeometry ag = new PathGeometry();
                    double baseY = h * (0.34 + cur * 0.16);
                    PathFigure af = new PathFigure { StartPoint = new Point(-60, baseY + 40) };
                    af.Segments.Add(new BezierSegment(
                        new Point(w * 0.28, baseY - 120 + cur * 35),
                        new Point(w * 0.66, baseY + 130 - cur * 30),
                        new Point(w + 60, baseY - 25),
                        true));
                    ag.Figures.Add(af);
                    System.Windows.Shapes.Path ribbon = new System.Windows.Shapes.Path
                    {
                        Data = ag,
                        Stroke = new LinearGradientBrush(auA[cur], auB[cur], 0),
                        StrokeThickness = 52 + cur * 18,
                        Opacity = 0.26 - cur * 0.04
                    };
                    TranslateTransform rt = new TranslateTransform();
                    ribbon.RenderTransform = rt;
                    int rMs = 3400 + cur * 800;
                    rt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-22, 22, TimeSpan.FromMilliseconds(rMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(rMs * 2, cur * 700), EasingFunction = sine });
                    c.Children.Add(ribbon);
                }

                // Gliding wind mist streaks across sky
                for (int wm = 0; wm < 18; wm++)
                {
                    double wy = 24 + (wm * 43.0) % Math.Max(60, h - 48);
                    double wx = (wm * 113.0) % Math.Max(100, w - 160);
                    int cyc = 2400 + (wm % 4) * 500;
                    Line breeze = new Line
                    {
                        X1 = wx, Y1 = wy, X2 = wx + 85 + (wm % 3) * 35, Y2 = wy - 8,
                        Stroke = new SolidColorBrush(Color.FromArgb((byte)(44 + (wm % 3) * 20), 145, 252, 220)),
                        StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    TranslateTransform wt = new TranslateTransform();
                    breeze.RenderTransform = wt;
                    wt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-90, 170, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(cyc, wm * 317) });
                    c.Children.Add(breeze);
                }
            }
            else if (styleIndex == 12) // Fullscreen Snowfall Frost
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(230, 14, 28, 52), Color.FromArgb(238, 8, 16, 32), 90)
                });
                c.Children.Add(new Border
                {
                    Width = w, Height = h * 0.22,
                    Background = new LinearGradientBrush(Color.FromArgb(0, 195, 232, 255), Color.FromArgb(58, 195, 232, 255), 90),
                    Margin = new Thickness(0, h * 0.78, 0, 0)
                });

                SineEase snowSine = new SineEase { EasingMode = EasingMode.EaseInOut };
                snowSine.Freeze();
                for (int f = 0; f < 64; f++)
                {
                    bool near = (f % 3 == 0);
                    double sz = near ? (6.5 + (f % 3) * 2.0) : (2.6 + (f % 2) * 1.4);
                    double fx = (f * 53.0) % Math.Max(80, w - 24);
                    int fallMs = near ? (3400 + (f % 4) * 480) : (5200 + (f % 4) * 650);
                    int swayMs = 1500 + (f % 3) * 320;
                    Ellipse flake = new Ellipse
                    {
                        Width = sz, Height = sz,
                        Fill = new SolidColorBrush(Color.FromArgb(near ? (byte)225 : (byte)125, 240, 248, 255))
                    };
                    Canvas.SetLeft(flake, fx);
                    Canvas.SetTop(flake, -18);
                    TranslateTransform ft = new TranslateTransform();
                    flake.RenderTransform = ft;
                    ft.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, h + 36, TimeSpan.FromMilliseconds(fallMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(fallMs, f * 241) });
                    ft.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-28, 28, TimeSpan.FromMilliseconds(swayMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(swayMs * 2, f * 173), EasingFunction = snowSine });
                    c.Children.Add(flake);
                }
            }
            else if (styleIndex == 13) // Fullscreen Thunderstorm Neon
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(235, 16, 10, 32), Color.FromArgb(240, 7, 6, 18), 95)
                });

                // Repeating ambient sheet-lightning flash pulse
                Border flash = new Border
                {
                    Width = w, Height = h,
                    Background = new RadialGradientBrush(Color.FromArgb(95, 175, 140, 255), Color.FromArgb(0, 175, 140, 255))
                };
                DoubleAnimationUsingKeyFrames flashKeys = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(3600, 0) };
                flashKeys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.05, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
                flashKeys.KeyFrames.Add(new LinearDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
                flashKeys.KeyFrames.Add(new LinearDoubleKeyFrame(0.12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420))));
                flashKeys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.05, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3600))));
                flash.BeginAnimation(UIElement.OpacityProperty, flashKeys);
                c.Children.Add(flash);

                // Left & Right branching electric lightning bolts
                double[] boltXs = { w * 0.16, w * 0.84 };
                for (int b = 0; b < 2; b++)
                {
                    double bx = boltXs[b];
                    System.Windows.Shapes.Path bolt = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                            "M {0},0 L {1},{2} L {3},{4} L {5},{6} L {7},{8} L {9},{10}",
                            bx, bx - 28, h * 0.18, bx + 16, h * 0.21, bx - 36, h * 0.45, bx + 12, h * 0.49, bx - 24, h * 0.78)),
                        Stroke = new SolidColorBrush(Color.FromRgb(234, 218, 255)),
                        StrokeThickness = 3.2,
                        StrokeLineJoin = PenLineJoin.Round,
                        Effect = new DropShadowEffect { Color = Color.FromRgb(165, 105, 255), BlurRadius = 24, ShadowDepth = 0, Opacity = 0.95 }
                    };
                    DoubleAnimationUsingKeyFrames bKeys = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(3600, b * 1750) };
                    bKeys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.04, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
                    bKeys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.98, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
                    bKeys.KeyFrames.Add(new LinearDoubleKeyFrame(0.12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360))));
                    bKeys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.04, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3600))));
                    bolt.BeginAnimation(UIElement.OpacityProperty, bKeys);
                    c.Children.Add(bolt);
                }

                for (int r = 0; r < 52; r++)
                {
                    double rx = (r * 49.0) % (w + 100);
                    int cyc = 540 + (r % 4) * 75;
                    TimeSpan ph = GetSeamlessPhase(cyc, r * 149);
                    Line gRain = new Line
                    {
                        X1 = rx, Y1 = -34, X2 = rx - 18, Y2 = 0,
                        Stroke = new SolidColorBrush(Color.FromArgb(110, 195, 175, 255)),
                        StrokeThickness = 1.5
                    };
                    TranslateTransform gt = new TranslateTransform();
                    gRain.RenderTransform = gt;
                    gt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, h + 60, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    gt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -68, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    c.Children.Add(gRain);
                }
            }
            else if (styleIndex == 14) // Fullscreen Golden Sunset
            {
                LinearGradientBrush skySunset = new LinearGradientBrush(Color.FromArgb(232, 42, 14, 34), Color.FromArgb(238, 175, 74, 42), 90);
                skySunset.GradientStops.Add(new GradientStop(Color.FromArgb(242, 232, 148, 66), 0.98));
                layer.Children.Add(new Border { Background = skySunset });

                double sunSize = Math.Min(w, h) * 0.48;
                Ellipse sunOrb = new Ellipse
                {
                    Width = sunSize, Height = sunSize,
                    Fill = new RadialGradientBrush(Color.FromArgb(155, 255, 230, 148), Color.FromArgb(0, 255, 165, 80))
                };
                Canvas.SetLeft(sunOrb, w * 0.5 - sunSize * 0.5);
                Canvas.SetTop(sunOrb, h - sunSize * 0.55);
                c.Children.Add(sunOrb);

                // Slow rotating sunbeam rays across twilight sky
                Canvas rayWheel = new Canvas
                {
                    Width = sunSize * 2.2, Height = sunSize * 2.2,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    Opacity = 0.16
                };
                RotateTransform raySpin = new RotateTransform();
                rayWheel.RenderTransform = raySpin;
                raySpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(36)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(36000, 0) });
                for (int ray = 0; ray < 8; ray++)
                {
                    Polygon beam = new Polygon
                    {
                        Points = new PointCollection { new Point(sunSize * 1.1, sunSize * 1.1), new Point(sunSize * 0.96, 0), new Point(sunSize * 1.24, 0) },
                        Fill = new LinearGradientBrush(Color.FromArgb(210, 255, 236, 170), Color.FromArgb(0, 255, 195, 120), 90),
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        RenderTransform = new RotateTransform(ray * 45, sunSize * 1.1, sunSize * 1.1)
                    };
                    rayWheel.Children.Add(beam);
                }
                Canvas.SetLeft(rayWheel, w * 0.5 - sunSize * 1.1);
                Canvas.SetTop(rayWheel, h - sunSize * 1.15);
                c.Children.Add(rayWheel);

                for (int cl = 0; cl < 8; cl++)
                {
                    int cMs = 6400 + (cl % 3) * 1400;
                    Border cloud = new Border
                    {
                        Width = 220 + (cl % 3) * 80, Height = 36 + (cl % 2) * 14,
                        CornerRadius = new CornerRadius(999),
                        Background = new SolidColorBrush(Color.FromArgb((byte)(30 + (cl % 3) * 14), 255, 224, 200))
                    };
                    Canvas.SetLeft(cloud, (cl * 165.0) % Math.Max(200, w - 180));
                    Canvas.SetTop(cloud, 36 + (cl % 4) * (h * 0.14));
                    TranslateTransform ct = new TranslateTransform();
                    cloud.RenderTransform = ct;
                    ct.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-80, 110, TimeSpan.FromMilliseconds(cMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(cMs * 2, cl * 700) });
                    c.Children.Add(cloud);
                }
            }
            else if (styleIndex == 15) // Fullscreen Cherry Blossom Wind
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(230, 24, 15, 36), Color.FromArgb(238, 48, 22, 54), 105)
                });
                SineEase sine = new SineEase { EasingMode = EasingMode.EaseInOut };
                sine.Freeze();
                c.Children.Add(new Ellipse { Width=w, Height=h*.78,
                    Fill=new RadialGradientBrush(Color.FromArgb(82,229,113,158),Color.FromArgb(0,220,91,150)) });
                Geometry petalShape = Geometry.Parse("M 0,0 C 5,-6 13,-4 15,1 C 11,6 4,5 0,0 Z");

                for (int p = 0; p < 42; p++)
                {
                    bool near = (p % 3 == 0);
                    double sx = (p * 57.0) % Math.Max(100, w - 20);
                    int fallMs = near ? (4200 + (p % 4) * 550) : (6000 + (p % 4) * 700);
                    int spinMs = 1800 + (p % 3) * 420;
                    TimeSpan ph = GetSeamlessPhase(fallMs, p * 271);

                    System.Windows.Shapes.Path petal = new System.Windows.Shapes.Path
                    {
                        Data = petalShape,
                        Fill = new SolidColorBrush(Color.FromArgb(near ? (byte)220 : (byte)135, 255, (byte)(172 + (p % 3) * 20), (byte)(206 + (p % 2) * 22))),
                        RenderTransformOrigin = new Point(0.5, 0.5)
                    };
                    TransformGroup ptg = new TransformGroup();
                    RotateTransform prt = new RotateTransform(0);
                    ScaleTransform psc = new ScaleTransform(near ? 1.15 : 0.78, near ? 1.15 : 0.78);
                    TranslateTransform ptt = new TranslateTransform();
                    ptg.Children.Add(psc);
                    ptg.Children.Add(prt);
                    ptg.Children.Add(ptt);
                    petal.RenderTransform = ptg;

                    Canvas.SetLeft(petal, sx);
                    double initial = (p * .61803 % 1) * h;
                    Canvas.SetTop(petal, initial);
                    ptt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-20-initial, h+20-initial, TimeSpan.FromMilliseconds(fallMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    ptt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-40, 140, TimeSpan.FromMilliseconds(fallMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    prt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-28, 38, TimeSpan.FromMilliseconds(spinMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(spinMs * 2, p * 193), EasingFunction = sine });
                    c.Children.Add(petal);
                }
            }
            else if (styleIndex == 16) // Fullscreen Fireflies & Embers
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(235, 10, 18, 16), Color.FromArgb(240, 6, 10, 9), 90)
                });
                SineEase sine = new SineEase { EasingMode = EasingMode.EaseInOut };
                sine.Freeze();

                var haze=new Ellipse {Width=w*1.4,Height=h,
                    Fill=new RadialGradientBrush(Color.FromArgb(105,48,109,78),Color.FromArgb(0,55,118,62))};
                Canvas.SetLeft(haze,-.2*w); Canvas.SetTop(haze,.25*h); c.Children.Add(haze);
                // Two stationary forest silhouettes give depth without a second animated layer.
                for(int level=0;level<2;level++)
                {
                    var forest=new StreamGeometry();
                    using(var g=forest.Open())
                    {
                        for(int n=0;n<58;n++)
                        {
                            double x=w*n/57;
                            double high=h*(.06+.14*(.5+.5*Math.Sin(n*45+level))+.21*Math.Pow(Math.Abs(x/w-.5)*2,3))*(1-level*.32);
                            for(int j=0;j<4;j++)
                            {
                                double y=h-high+j*high*.19,r=w*(.008+.004*j);
                                g.BeginFigure(new Point(x,y),true,true);
                                g.LineTo(new Point(x-r,y+high*.46),false,false);
                                g.LineTo(new Point(x+r,y+high*.46),false,false);
                            }
                        }
                    }
                    forest.FillRule=FillRule.Nonzero;forest.Freeze();
                    c.Children.Add(new System.Windows.Shapes.Path {Data=forest,
                        Fill=new SolidColorBrush(level==0?Color.FromArgb(103,3,26,26):Color.FromArgb(156,3,14,17))});
                }
                for (int e = 0; e < 56; e++)
                {
                    bool big = (e % 4 == 0);
                    double sz = big ? 33.0 : (5.5 + (e % 3) * 2.0);
                    double ex = (e * 63.0) % Math.Max(80, w - 30);
                    int floatMs = 4200 + (e % 5) * 850;
                    int swayMs = 1900 + (e % 3) * 400;
                    int glowMs = 1300 + (e % 4) * 380;

                    Ellipse firefly = new Ellipse
                    {
                        Width = sz, Height = sz,
                        Fill = new RadialGradientBrush(new GradientStopCollection {
                            new GradientStop(Color.FromRgb(255,241,143),0),
                            new GradientStop(Color.FromArgb(235,255,215,82),.11),
                            new GradientStop(Color.FromArgb(72,255,189,57),.27),
                            new GradientStop(Color.FromArgb(0,255,165,45),1) })
                    };
                    Canvas.SetLeft(firefly, ex);
                    double initial = h*(e*.61803%1);
                    Canvas.SetTop(firefly, initial);

                    TranslateTransform ett = new TranslateTransform();
                    firefly.RenderTransform = ett;
                    ett.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(h+12-initial, -24-initial, TimeSpan.FromMilliseconds(floatMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(floatMs, e * 313) });
                    ett.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-26, 26, TimeSpan.FromMilliseconds(swayMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(swayMs * 2, e * 197), EasingFunction = sine });
                    firefly.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.16, 0.96, TimeSpan.FromMilliseconds(glowMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(glowMs * 2, e * 149), EasingFunction = sine });
                    c.Children.Add(firefly);
                }
            }
            else if (styleIndex == 3) // Fullscreen Cosmos Backdrop for Constellation
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(236, 5, 8, 22), Color.FromArgb(242, 14, 10, 32), 115)
                });
                c.Children.Add(new Ellipse
                {
                    Width = w * 0.55, Height = h * 0.55,
                    Fill = new RadialGradientBrush(Color.FromArgb(46, accentColor.R, accentColor.G, accentColor.B), Color.FromArgb(0, accentColor.R, accentColor.G, accentColor.B)),
                    Margin = new Thickness(w * 0.12, h * 0.08, 0, 0)
                });
                SineEase stSine = new SineEase { EasingMode = EasingMode.EaseInOut };
                stSine.Freeze();
                for (int st = 0; st < 42; st++)
                {
                    Polygon star = CreateDiamondStar(20 + (st * 131.0) % Math.Max(80, w - 40), 16 + (st * 79.0) % Math.Max(60, h - 32), (st % 4 == 0) ? 3.8 : 2.1);
                    star.Fill = Brushes.White;
                    int ms = 1400 + (st % 5) * 420;
                    star.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.18, 0.90, TimeSpan.FromMilliseconds(ms)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(ms * 2, st * 211), EasingFunction = stSine });
                    c.Children.Add(star);
                }
            }
            else if (styleIndex == 22) // Fullscreen Ocean Waves & Mist
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(230, 8, 22, 38), Color.FromArgb(238, 6, 48, 64), 90)
                });
                SineEase wSine = new SineEase { EasingMode = EasingMode.EaseInOut };
                wSine.Freeze();
                Ellipse moon = new Ellipse { Width = 96, Height = 96, Fill = new RadialGradientBrush(Color.FromArgb(145, 220, 245, 255), Color.FromArgb(0, 145, 210, 255)) };
                Canvas.SetLeft(moon, w * 0.78); Canvas.SetTop(moon, h * 0.12);
                c.Children.Add(moon);

                for (int wv = 0; wv < 3; wv++)
                {
                    double baseY = h * (0.64 + wv * 0.11);
                    PathGeometry wg = new PathGeometry();
                    PathFigure wf = new PathFigure { StartPoint = new Point(-120, baseY) };
                    wf.Segments.Add(new BezierSegment(new Point(w * 0.25, baseY - 36), new Point(w * 0.65, baseY + 38), new Point(w + 140, baseY - 12), true));
                    wg.Figures.Add(wf);
                    System.Windows.Shapes.Path wave = new System.Windows.Shapes.Path
                    {
                        Data = wg,
                        Stroke = new LinearGradientBrush(Color.FromArgb((byte)(145 - wv * 25), 95, 228, 245), Color.FromArgb((byte)(125 - wv * 25), 55, 165, 225), 0),
                        StrokeThickness = 18 + wv * 14,
                        Opacity = 0.42
                    };
                    TranslateTransform wt = new TranslateTransform();
                    wave.RenderTransform = wt;
                    int wMs = 3200 + wv * 700;
                    wt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-55, 55, TimeSpan.FromMilliseconds(wMs)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(wMs * 2, wv * 600), EasingFunction = wSine });
                    c.Children.Add(wave);
                }
                for (int m = 0; m < 18; m++)
                {
                    int mMs = 2800 + (m % 4) * 550;
                    Ellipse spray = new Ellipse { Width = 5 + (m % 3) * 2, Height = 5 + (m % 3) * 2, Fill = new SolidColorBrush(Color.FromArgb(125, 200, 248, 255)) };
                    Canvas.SetLeft(spray, (m * 71.0) % Math.Max(80, w - 40)); Canvas.SetTop(spray, h * 0.72);
                    TranslateTransform mt = new TranslateTransform();
                    spray.RenderTransform = mt;
                    mt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -h * 0.35, TimeSpan.FromMilliseconds(mMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(mMs, m * 230) });
                    spray.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.75, 0.0, TimeSpan.FromMilliseconds(mMs)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = GetSeamlessPhase(mMs, m * 230) });
                    c.Children.Add(spray);
                }
            }
            else if (styleIndex == 23) // Fullscreen Meteor Shower
            {
                layer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(238, 6, 8, 24), Color.FromArgb(242, 16, 10, 38), 115)
                });
                var nebula=new Ellipse {Width=w*1.42,Height=h*.95,
                    Fill=new RadialGradientBrush(Color.FromArgb(108,81,62,139),Color.FromArgb(0,66,64,139))};
                Canvas.SetLeft(nebula,-w*.3);Canvas.SetTop(nebula,h*.25);c.Children.Add(nebula);
                for (int st = 0; st < 74; st++)
                {
                    Polygon star = CreateDiamondStar(24 + (st * 119.0) % Math.Max(80, w - 48), 20 + (st * 73.0) % Math.Max(60, h - 40), (st % 4 == 0) ? 3.2 : 1.8);
                    star.Fill = new SolidColorBrush(Color.FromArgb((byte)(100 + (st % 3) * 50), 235, 245, 255));
                    c.Children.Add(star);
                }
                for (int mt = 0; mt < 14; mt++)
                {
                    double mx = (mt * .618 % 1.0) * w * 1.38;
                    double my = (mt*.38196%1)*h;
                    int cyc = 1500 + (mt % 4) * 320;
                    TimeSpan ph = GetSeamlessPhase(cyc, mt * 310);
                    Line meteor = new Line
                    {
                        X1 = mx, Y1 = my, X2 = mx - 68, Y2 = my + 48,
                        Stroke = new LinearGradientBrush(Color.FromArgb(0, 140, 225, 255), Color.FromArgb(240, 255, 255, 255), 45),
                        StrokeThickness = (mt % 3 == 0) ? 2.6 : 1.7,
                        StrokeEndLineCap = PenLineCap.Round
                    };
                    TranslateTransform tt = new TranslateTransform();
                    meteor.RenderTransform = tt;
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(120, -w * 0.55, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-60-my, h*1.15-my, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    meteor.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(cyc)) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = ph });
                    c.Children.Add(meteor);
                }
            }
            else if (styleIndex == 24)
            {
                layer.Background = Brushes.Black;
                for (int i = 0; i < 3; i++)
                {
                    var tile = MatrixTile(i);
                    var offset = new TranslateTransform();
                    var texture = new ImageBrush(tile) { TileMode = TileMode.Tile, Stretch = Stretch.Fill,
                        ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0,0,tile.Width,tile.Height) };
                    texture.Freeze();
                    var strip = new Rectangle { Width=w, Height=h+tile.Height, Fill=texture, RenderTransform=offset };
                    Canvas.SetTop(strip,-tile.Height);
                    c.Children.Add(strip);
                    if (SystemParameters.ClientAreaAnimation)
                        offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,tile.Height,
                            TimeSpan.FromSeconds(10-i*2.4)) { RepeatBehavior=RepeatBehavior.Forever });
                }
                c.Children.Add(new Rectangle { Width=w, Height=h, Fill=new RadialGradientBrush(
                    Color.FromArgb(201,1,10,7),Color.FromArgb(85,1,17,10)) });
            }

            layer.Children.Add(c);
        }

        private static TimeSpan GetSeamlessPhase(int periodMs, int extraOffsetMs)
        {
            if (periodMs <= 0) return TimeSpan.Zero;
            long ticks = (long)(Environment.TickCount & 0x7FFFFFFF) + extraOffsetMs;
            return TimeSpan.FromMilliseconds(-(ticks % periodMs));
        }

        // Compose the glyphs just once. WPF scrolls three repeating textures without
        // formatting text on every frame, including while the active word changes.
        static readonly BitmapSource[] matrixTiles = new BitmapSource[3];
        internal static BitmapSource MatrixTile(int layer)
        {
            if (matrixTiles[layer]!=null) return matrixTiles[layer];
            const int width=576, height=576;
            var visual=new DrawingVisual();
            var font=new Typeface("Consolas");
            var random=new Random(91+layer);
            string alphabet="0123456789ABCDEF<>/$%+*";
            using (var dc=visual.RenderOpen())
            {
                for(int x=layer*24;x<width;x+=72)
                {
                    int y=random.Next(height);
                    for(int n=0;n<2;n++)
                    {
                        int length=random.Next(7,15);
                        for(int j=0;j<length;j++)
                        {
                            double fade=(double)(length-j)/length;
                            var col=j==0 ? Color.FromArgb(185,168,255,213) :
                                Color.FromArgb((byte)(175*fade),15,239,124);
                            var glyph=new FormattedText(alphabet[random.Next(alphabet.Length)].ToString(),
                                CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,14+layer,
                                new SolidColorBrush(col),1);
                            int top=(y+height+288*n-19*j)%height;
                            dc.DrawText(glyph,new Point(x,top));
                            if(top+glyph.Height>height)dc.DrawText(glyph,new Point(x,top-height));
                        }
                    }
                }
            }
            var tile=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            tile.Render(visual);
            tile.Freeze();
            return matrixTiles[layer]=tile;
        }

        // Keep the housing, tear and footer still while the rows travel down the paper.
        private sealed class ReceiptFeed
        {
            const double Pitch = 46;
            readonly Canvas rows = new Canvas();
            readonly TranslateTransform roll = new TranslateTransform();
            readonly Dictionary<int,Grid> visible = new Dictionary<int,Grid>();
            readonly Brush highlight = new SolidColorBrush(Color.FromRgb(222,235,177));
            readonly Brush upcoming = new SolidColorBrush(Color.FromRgb(87,96,75));
            internal readonly List<SyncedLyricLine> Song;
            internal readonly TimeSpan Duration;
            internal readonly string Title;
            internal readonly double Width;
            internal readonly Grid Window;
            int current=-1, word=-2;
            bool moving;
            double begin,end;

            internal ReceiptFeed(List<SyncedLyricLine> lines, TimeSpan duration, string title,double width)
            {
                Song=lines; Duration=duration; Title=title; Width=width;
                Window=new Grid { Height=Pitch*3,Width=width, ClipToBounds=true };
                rows.RenderTransform=roll;
                Window.Children.Add(rows);
            }

            internal void Update(int index,int nextWord,TimeSpan position)
            {
                if(current!=index)
                {
                    moving=false;
                    current=index; word=-2;
                    begin=Song[index].Timestamp.TotalSeconds;
                    end=index+1<Song.Count?Song[index+1].Timestamp.TotalSeconds:Duration.TotalSeconds;
                    if(end<=begin)end=begin+4;
                    foreach(int i in new List<int>(visible.Keys))
                    {
                        if(i>=index-2 && i<=index+1) continue;
                        rows.Children.Remove(visible[i]);
                        visible.Remove(i);
                    }
                    for(int i=Math.Max(0,index-2);i<=Math.Min(Song.Count-1,index+1);i++)
                    {
                        Grid line;
                        if(!visible.TryGetValue(i,out line))
                        {
                            string lyric=Song[i].IsInstrumental?"\u2022   \u2022   \u2022":Song[i].Text??"";
                            line=ReceiptRow((i+1).ToString("00")+"x",lyric,Song[i].Timestamp.ToString(@"mm\:ss"),Width);
                            visible.Add(i,line);
                            rows.Children.Add(line);
                        }
                        Canvas.SetTop(line,(index-i)*Pitch);
                        line.Background=i==index?highlight:Brushes.Transparent;
                        if(i!=index) ColorWords(line,int.MaxValue);
                    }
                    // Start the row transition from the current playback position;
                    // snapping to the line boundary makes both stage styles appear frozen.
                    Move(position,true);
                }
                if(nextWord!=word)
                {
                    word=nextWord;
                    ColorWords(visible[index],word);
                }
            }

            void ColorWords(Grid row,int selected)
            {
                var runs=(List<Run>)row.Tag;
                for(int j=0;j<runs.Count;j++)
                {
                    runs[j].Background=j==selected?Brushes.Black:Brushes.Transparent;
                    runs[j].Foreground=j==selected?Brushes.White:j<selected?Brushes.Black:upcoming;
                }
            }

            internal void Move(TimeSpan pos,bool play)
            {
                if(current<0)return;
                double remaining=Math.Max(0,end-pos.TotalSeconds);
                double y=Pitch*Math.Max(0,1-remaining/(end-begin));
                play=play && remaining>.01 && SystemParameters.ClientAreaAnimation;
                // One animation per lyric row. Restarting it on every clock
                // sample makes the receipt visibly pause at irregular intervals.
                if(play && moving)return;
                moving=play;
                roll.BeginAnimation(TranslateTransform.YProperty,null);
                if(play)
                {
                    roll.Y=y;
                    roll.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(y,Pitch,TimeSpan.FromSeconds(remaining)));
                }
                else roll.Y=y;
            }
        }

        internal static void Sample(Panel host,TimeSpan position,bool playing)
        {
            var box=host.Children.Count==1?host.Children[0] as Viewbox:null;
            var receipt=box==null?null:box.Tag as ReceiptFeed;
            if(receipt!=null)receipt.Move(position,playing);
            else if(box!=null&&box.Child is TypewriterPaper)((TypewriterPaper)box.Child).Sample(position);
            else LyricScene.Sample(host,position,playing);
        }

        private static Grid ReceiptRow(string number, string lyric, string time, double width)
        {
            bool active=number.Length==0;
            Grid row = new Grid { Width=width,Height=active?38:45,ClipToBounds=true };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            TextBlock lineNumber = new TextBlock { Text = number, FontFamily = ThemePalette.MonoFont, FontSize = active ? 14 : 12,
                FontWeight = active ? FontWeights.Black : FontWeights.Normal, Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(lineNumber);

            StackPanel middle = new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin = new Thickness(0, 3, 5, 3) };
            TextBlock label = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = active ? 14 : 12,
                FontWeight = active ? FontWeights.Bold : FontWeights.Medium, Foreground = Brushes.Black,
                TextWrapping = TextWrapping.Wrap, MaxWidth = width - 115 };
            var runs=new List<Run>();
            row.Tag=runs;
            foreach(string token in Regex.Split(lyric.Trim(),@"\s+"))
            {
                if(runs.Count>0)label.Inlines.Add(new Run(" "));
                var run=new Run(token){ FontWeight=FontWeights.Bold };
                runs.Add(run);
                label.Inlines.Add(run);
            }
            label.FontSize=active?15:14;
            label.Width=width-115;
            middle.Children.Add(new Viewbox { Child=label,MaxHeight=active?25:33,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Left });
            Grid dashClip = new Grid { Height = 5, ClipToBounds = true, Margin = new Thickness(0, 2, 0, 0) };
            Line dash = new Line { X1 = 0, Y1 = 0, X2 = 1, Y2 = 0, Stretch = Stretch.Fill,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center,
                Stroke = Brushes.Black, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 1, 3 } };
            dashClip.Children.Add(dash);
            middle.Children.Add(dashClip);
            Grid.SetColumn(middle, 1); row.Children.Add(middle);
            TextBlock amount = new TextBlock { Text = time, FontFamily = ThemePalette.MonoFont, FontSize = active ? 14 : 12,
                FontWeight = active ? FontWeights.Black : FontWeights.Medium, Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(amount, 2); row.Children.Add(amount);
            return row;
        }

        private sealed class HostRenderState
        {
            public int StyleIndex = -1;
            public int LineIndex = -1;
            public List<SyncedLyricLine> Source;
        }

        private static readonly ConditionalWeakTable<Panel, HostRenderState> _hostStates = new ConditionalWeakTable<Panel, HostRenderState>();

        private static Polygon CreateDiamondStar(double cx, double cy, double outerR)
        {
            double inner = outerR * 0.28;
            Polygon poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(cx, cy - outerR),
                    new Point(cx + inner, cy - inner),
                    new Point(cx + outerR, cy),
                    new Point(cx + inner, cy + inner),
                    new Point(cx, cy + outerR),
                    new Point(cx - inner, cy + inner),
                    new Point(cx - outerR, cy),
                    new Point(cx - inner, cy - inner)
                }
            };
            return poly;
        }

        public static void Render(
            Panel host,
            List<SyncedLyricLine> lines,
            int activeIdx,
            TimeSpan pos,
            TimeSpan trackDuration,
            int styleIndex,
            double fontSize,
            string fontFamily,
            Color accentColor,
            Color deepColor,
            Brush primaryBrush,
            Brush dimBrush,
            bool isOverlay)
        {
            Render(host, lines, activeIdx, pos, trackDuration, styleIndex, fontSize, fontFamily, accentColor, deepColor, primaryBrush, dimBrush, isOverlay, null, null);
        }

        public static void Render(
            Panel host,
            List<SyncedLyricLine> lines,
            int activeIdx,
            TimeSpan pos,
            TimeSpan trackDuration,
            int styleIndex,
            double fontSize,
            string fontFamily,
            Color accentColor,
            Color deepColor,
            Brush primaryBrush,
            Brush dimBrush,
            bool isOverlay,
            string trackSubtitle,
            TrackItem currentTrack)
        {
            Render(host, lines, activeIdx, pos, trackDuration, styleIndex, fontSize, fontFamily, accentColor, deepColor, primaryBrush, dimBrush, isOverlay, trackSubtitle, currentTrack, false);
        }

        public static void Render(
            Panel host,
            List<SyncedLyricLine> lines,
            int activeIdx,
            TimeSpan pos,
            TimeSpan trackDuration,
            int styleIndex,
            double fontSize,
            string fontFamily,
            Color accentColor,
            Color deepColor,
            Brush primaryBrush,
            Brush dimBrush,
            bool isOverlay,
            string trackSubtitle,
            TrackItem currentTrack,
            bool fullBackdropActive)
        {
            if (lines == null || lines.Count == 0 || activeIdx < 0 || activeIdx >= lines.Count)
            {
                host.Children.Clear();
                return;
            }
            if (styleIndex == 25)
            {
                string[] tokens;
                int word = WordTimingHelper.GetActiveWordIndex(lines,activeIdx,pos,trackDuration,out tokens);
                ShowReceipt(host,lines,activeIdx,word,pos,trackDuration,currentTrack,isOverlay);
                return;
            }
            if (styleIndex == 18)
            {
                TypewriterPaper.Show(host,lines,activeIdx,pos,trackDuration);
                return;
            }
            if (!lines[activeIdx].IsInstrumental && IsOriginalStyle(styleIndex))
            {
                OriginalLine.Show(host,lines,activeIdx,pos,trackDuration,styleIndex,fontSize,fontFamily,
                    accentColor,primaryBrush,dimBrush,isOverlay,trackSubtitle,fullBackdropActive);
                return;
            }
            if (!lines[activeIdx].IsInstrumental && LyricScene.Supports(styleIndex))
            {
                LyricScene.Show(host,lines,activeIdx,pos,trackDuration,styleIndex,fontSize,fontFamily,accentColor,primaryBrush,dimBrush,isOverlay,currentTrack);
                return;
            }
            if (!lines[activeIdx].IsInstrumental && styleIndex!=20)
            {
                ClassicLyrics.Show(host,lines,activeIdx,styleIndex,fontSize,fontFamily,accentColor,primaryBrush,dimBrush,isOverlay,pos,trackDuration);
                return;
            }
            // Keep host updates lightweight: only clear after the active-line/word
            // sampling has selected the renderer path.
            host.Children.Clear();

            if (lines[activeIdx].IsInstrumental)
            {
                host.Children.Add(BuildInstrumentalDots(accentColor, Math.Max(20, fontSize * 0.65), true));
                return;
            }

            string[] words;
            int activeWord = WordTimingHelper.GetActiveWordIndex(lines, activeIdx, pos, trackDuration, out words);
            HostRenderState renderState = _hostStates.GetOrCreateValue(host);
            var layout = new Grid { MaxWidth = isOverlay ? 800 : 930, UseLayoutRounding = true };
            var fit = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = layout };
            host.Children.Add(fit);
            host = layout;
            bool isNewLine = renderState.StyleIndex != styleIndex || renderState.LineIndex != activeIdx || renderState.Source != lines;
            renderState.Source = lines;
            renderState.StyleIndex = styleIndex;
            renderState.LineIndex = activeIdx;

            if (isNewLine && SystemParameters.ClientAreaAnimation)
            {
                var enter = new TranslateTransform();
                fit.RenderTransform = enter;
                enter.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(5, 0, TimeSpan.FromMilliseconds(165))
                    { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                fit.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.76,1,TimeSpan.FromMilliseconds(145)));
            }

            if (styleIndex == 20) // 3D Album Cover — Giant centered interactive 3D Album Cover with live word-by-word tracking
            {
                double bigSz = isOverlay ? 275 : 360;
                var covStage = new Grid { Width=bigSz*1.66, Height=bigSz*1.21 };
                for(int j=2; j>=1; j--)
                {
                    var sleeve = new Border { Width=bigSz*.91, Height=bigSz*.91, CornerRadius=new CornerRadius(12),
                        BorderThickness=new Thickness(1), BorderBrush=new SolidColorBrush(Color.FromArgb(120,255,255,255)),
                        Background=new LinearGradientBrush(accentColor,deepColor,115), Opacity=j==2?.42:.83,
                        RenderTransformOrigin=new Point(.5,.5), RenderTransform=new RotateTransform(j==2?-11:9),
                        Margin=new Thickness(j==2?-bigSz*.43:bigSz*.43,0,0,0) };
                    covStage.Children.Add(sleeve);
                }
                covStage.Children.Add(Build3DAlbumCoverCard(currentTrack,lines,activeIdx,activeWord,pos,trackDuration,accentColor,bigSz,fontFamily));
                host.Children.Add(covStage);
                return;
            }

        }

        static void ShowReceipt(Panel host,List<SyncedLyricLine> lines,int activeIdx,int activeWord,
            TimeSpan pos,TimeSpan trackDuration,TrackItem currentTrack,bool isOverlay)
        {
                double receiptWidth = isOverlay ? 430 : 510;
                string song=currentTrack==null?"SONG":currentTrack.Title??"SONG";
                var box=host.Children.Count==1?host.Children[0] as Viewbox:null;
                var feed=box==null?null:box.Tag as ReceiptFeed;
                if(feed!=null && feed.Song==lines && feed.Title==song && (int)feed.Duration.TotalSeconds==(int)trackDuration.TotalSeconds && feed.Width==receiptWidth-38)
                {
                    feed.Update(activeIdx,activeWord,pos);
                    return;
                }
                host.Children.Clear();
                feed=new ReceiptFeed(lines,trackDuration,song,receiptWidth-38);
                feed.Update(activeIdx,activeWord,pos);
                Grid receipt = new Grid { Width = receiptWidth + 42, HorizontalAlignment = HorizontalAlignment.Center };
                receipt.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
                receipt.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                Border slotShadow = new Border { Width = receiptWidth + 12, Height = 36,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                    Background = new LinearGradientBrush(Color.FromRgb(146, 148, 154), Color.FromRgb(244, 245, 248), 90),
                    CornerRadius = new CornerRadius(13), Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 14, ShadowDepth = 7, Opacity = 0.55 } };
                receipt.Children.Add(slotShadow);
                Border housing = new Border { Width = receiptWidth - 18, Height = 18,
                    Background = new SolidColorBrush(Color.FromRgb(15, 17, 20)), CornerRadius = new CornerRadius(9),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(housing, 0); receipt.Children.Add(housing);
                Border led = new Border { Width = 35, Height = 5, CornerRadius = new CornerRadius(3),
                    Background = new SolidColorBrush(Color.FromRgb(197, 255, 52)),
                    Effect = new DropShadowEffect { Color = Color.FromRgb(197, 255, 52), BlurRadius = 12, ShadowDepth = 0, Opacity = 1 },
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 36, 0) };
                Grid.SetRow(led, 0); receipt.Children.Add(led);

                StackPanel paper = new StackPanel { Width = receiptWidth, Background = new SolidColorBrush(Color.FromRgb(247, 247, 241)),
                    HorizontalAlignment = HorizontalAlignment.Center, Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 17, ShadowDepth = 9, Opacity = 0.42 } };
                paper.Children.Add(new TextBlock { Text = "ARCTIC HOOD  /  LYRICS", FontFamily = ThemePalette.MonoFont,
                    FontSize = 18, FontWeight = FontWeights.Black, Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Center, Margin = new Thickness(18, 20, 18, 4) });
                paper.Children.Add(new TextBlock { Text = (currentTrack != null ? currentTrack.Title : "NOW PLAYING") ?? "NOW PLAYING",
                    FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(20, 0, 20, 14) });
                double rowWidth = receiptWidth - 38;
                paper.Children.Add(feed.Window);
                paper.Children.Add(new Border { Height=1, Background=Brushes.Black, Margin=new Thickness(19,8,19,6) });
                string total = "$" + ((int)Math.Max(0, trackDuration.TotalMinutes)).ToString("00", CultureInfo.InvariantCulture)
                    + "." + Math.Max(0, trackDuration.Seconds).ToString("00", CultureInfo.InvariantCulture);
                Grid footer = ReceiptRow("", "TOTAL " + song.ToUpperInvariant(), total, rowWidth);
                footer.Margin = new Thickness(19, 0, 19, 14);
                paper.Children.Add(footer);
                var barcode = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center,
                    Margin=new Thickness(0,0,0,12) };
                for (int j=0; j<54; j++)
                    barcode.Children.Add(new Border { Background=Brushes.Black, Height=18, Width=1+(song.Length+17*j*j)%4,
                        Margin=new Thickness(0,0,1+j%2,0) });
                paper.Children.Add(barcode);
                Grid.SetRow(paper, 1); receipt.Children.Add(paper);

                // The paper and its tear use the same width and center alignment.
                Polygon tear = new Polygon { Width = receiptWidth, Height = 12,
                    Fill = new SolidColorBrush(Color.FromRgb(247, 247, 241)), Stretch = Stretch.Fill,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, -11), IsHitTestVisible = false };
                PointCollection teeth = new PointCollection { new Point(0, 0), new Point(receiptWidth, 0) };
                for (int x = (int)receiptWidth; x >= 0; x -= 10)
                    teeth.Add(new Point(x, (x / 10) % 2 == 0 ? 11 : 4));
                tear.Points = teeth;
                Grid.SetRow(tear, 1); receipt.Children.Add(tear);
                receipt.Margin=new Thickness(0,0,0,12);
                host.Children.Add(new Viewbox { Child=receipt, Tag=feed, StretchDirection=StretchDirection.DownOnly,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center });
        }

        internal static FrameworkElement LyricsStatus(bool loading, Color accent)
        {
            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (loading) panel.Children.Add(BuildInstrumentalDots(accent, 28, true));
            panel.Children.Add(new TextBlock { Text = loading ? "Finding lyrics" : "No lyrics available",
                FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center });
            if (!loading) panel.Children.Add(new TextBlock { Text = "You can load an LRC file in Stage settings.",
                FontSize = 13, Foreground = Brushes.White, Opacity = .72, Margin = new Thickness(0,6,0,0),
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
            return panel;
        }

        public static StackPanel BuildInstrumentalDots(Color accentColor, double dotSize, bool centered)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                Margin = new Thickness(0, 12, 0, 12)
            };
            double phase = (Environment.TickCount % 1600) / 1600.0;
            for (int i = 0; i < 3; i++)
            {
                double wave = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin((phase * Math.PI * 2.0) - (i * 0.9)));
                Ellipse dot = new Ellipse
                {
                    Width = Math.Max(7, dotSize * 0.34),
                    Height = Math.Max(7, dotSize * 0.34),
                    Fill = Brushes.White,
                    Opacity = wave,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                dot.Effect = new DropShadowEffect { Color = accentColor, BlurRadius = 10, ShadowDepth = 0, Opacity = wave * 0.7 };
                if (SystemParameters.ClientAreaAnimation)
                    dot.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.26,1,TimeSpan.FromMilliseconds(510))
                    { BeginTime=TimeSpan.FromMilliseconds(-i*180),AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever });
                row.Children.Add(dot);
            }
            return row;
        }

        /// <summary>
        /// Draws a Better Lyrics style karaoke line: smooth word sweep gradient, active glow,
        /// inline romanization and translation, duet alignment, and depth fade for inactive lines.
        /// </summary>
        public static Border BuildKaraokeLinePanel(
            List<SyncedLyricLine> lines,
            int index,
            int activeIdx,
            TimeSpan pos,
            TimeSpan trackDuration,
            YtmThemePreset themePreset,
            double fontSize,
            string fontFamily,
            Color accentColor,
            bool showRoman,
            bool showTrans,
            bool centered,
            Action onClickSeek)
        {
            SyncedLyricLine line = lines[index];
            bool isActive = index == activeIdx;
            bool isPast = index < activeIdx;
            bool isSecondAgent = !string.IsNullOrEmpty(line.Agent) && line.Agent == "v2";

            HorizontalAlignment hAlign = centered
                ? HorizontalAlignment.Center
                : (isSecondAgent ? HorizontalAlignment.Right : HorizontalAlignment.Left);

            Border container = new Border
            {
                Padding = new Thickness(centered ? 14 : 6, isActive ? 10 : 6, centered ? 14 : 6, isActive ? 12 : 8),
                Margin = new Thickness(0, 0, 0, isActive ? 14 : 8),
                CornerRadius = new CornerRadius(12),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = hAlign,
                Background = isActive
                    ? new SolidColorBrush(Color.FromArgb(themePreset != null && themePreset.GlassSurfaces ? (byte)26 : (byte)16, 255, 255, 255))
                    : Brushes.Transparent
            };

            StackPanel stack = new StackPanel { HorizontalAlignment = hAlign };
            if (line.IsInstrumental)
            {
                if (isActive)
                {
                    stack.Children.Add(BuildInstrumentalDots(accentColor, fontSize * 0.75, centered));
                }
                else
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = "♪   • • •",
                        FontFamily = ThemePalette.BodyFont,
                        FontSize = 14,
                        Foreground = new SolidColorBrush(Color.FromArgb(isPast ? (byte)65 : (byte)115, 255, 255, 255)),
                        Margin = new Thickness(0, 4, 0, 4)
                    });
                }
                container.Child = stack;
                if (onClickSeek != null) container.MouseLeftButtonUp += delegate { onClickSeek(); };
                return container;
            }

            FontFamily ff = new FontFamily(string.IsNullOrEmpty(fontFamily) ? "Segoe UI Variable Display, Segoe UI" : fontFamily);
            double dimAlpha = themePreset != null ? Math.Max(0.18, Math.Min(0.65, themePreset.DimAlpha)) : 0.32;
            bool useGlow = themePreset == null || themePreset.GlowActiveWords;

            if (isActive)
            {
                string[] tokens;
                double[] sweep;
                WordTimingHelper.GetWordSweepStates(lines, activeIdx, pos, trackDuration, out tokens, out sweep);

                WrapPanel wordsWrap = new WrapPanel { HorizontalAlignment = hAlign };
                double activeWordFontSize = fontSize * 1.07;

                for (int w = 0; w < tokens.Length; w++)
                {
                    double p = sweep[w];
                    Brush wordBrush;
                    if (p >= 0.98)
                    {
                        wordBrush = Brushes.White;
                    }
                    else if (p <= 0.02)
                    {
                        wordBrush = new SolidColorBrush(Color.FromArgb(115, 255, 255, 255));
                    }
                    else
                    {
                        // Smooth Better Lyrics left-to-right sweep gradient across the word glyphs
                        double edge = Math.Min(1.0, p + 0.14);
                        LinearGradientBrush gb = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                        gb.GradientStops.Add(new GradientStop(Colors.White, 0.0));
                        gb.GradientStops.Add(new GradientStop(Colors.White, Math.Max(0.0, p - 0.03)));
                        gb.GradientStops.Add(new GradientStop(Color.FromArgb(125, 255, 255, 255), edge));
                        gb.GradientStops.Add(new GradientStop(Color.FromArgb(110, 255, 255, 255), 1.0));
                        gb.Freeze();
                        wordBrush = gb;
                    }

                    TextBlock wt = new TextBlock
                    {
                        Text = tokens[w],
                        FontFamily = ff,
                        FontSize = activeWordFontSize,
                        FontWeight = FontWeights.Bold,
                        Foreground = wordBrush,
                        Margin = new Thickness(0, p > 0.05 && p < 0.95 ? -1.5 : 0, 0, 0)
                    };
                    if (useGlow && p > 0.04)
                    {
                        wt.Effect = new DropShadowEffect
                        {
                            Color = accentColor,
                            BlurRadius = p < 0.98 ? 16 : 9,
                            ShadowDepth = 0,
                            Opacity = p < 0.98 ? 0.72 : 0.35
                        };
                    }
                    wordsWrap.Children.Add(wt);
                }

                // Background vocals (x-bg) if present in TTML
                if (line.Parts != null)
                {
                    StringBuilder bgSb = new StringBuilder();
                    foreach (LyricLinePart pt in line.Parts)
                    {
                        if (pt.IsBgVocal) bgSb.Append(pt.Text);
                    }
                    string bgTxt = bgSb.ToString().Trim();
                    if (!string.IsNullOrEmpty(bgTxt))
                    {
                        stack.Children.Add(wordsWrap);
                        stack.Children.Add(new TextBlock
                        {
                            Text = "(" + bgTxt + ")",
                            FontFamily = ff,
                            FontSize = Math.Max(14, fontSize * 0.66),
                            FontStyle = FontStyles.Italic,
                            Foreground = new SolidColorBrush(Color.FromArgb(175, 255, 255, 255)),
                            TextWrapping = TextWrapping.Wrap,
                            Margin = new Thickness(0, 3, 0, 0),
                            TextAlignment = centered ? TextAlignment.Center : (isSecondAgent ? TextAlignment.Right : TextAlignment.Left)
                        });
                    }
                    else
                    {
                        stack.Children.Add(wordsWrap);
                    }
                }
                else
                {
                    stack.Children.Add(wordsWrap);
                }
            }
            else
            {
                int distance = Math.Abs(index - activeIdx);
                double baseOpacity = isPast
                    ? Math.Max(0.18, dimAlpha * 0.85)
                    : Math.Max(0.24, (dimAlpha + 0.24) - Math.Min(0.24, (distance - 1) * 0.06));

                TextBlock lineTb = new TextBlock
                {
                    Text = line.Text ?? "",
                    FontFamily = ff,
                    FontSize = Math.Max(17, fontSize * 0.88),
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Opacity = baseOpacity,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = centered ? TextAlignment.Center : (isSecondAgent ? TextAlignment.Right : TextAlignment.Left)
                };
                stack.Children.Add(lineTb);
            }

            if (showRoman && !string.IsNullOrEmpty(line.Romanization))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = line.Romanization,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = Math.Max(13, fontSize * 0.50),
                    FontWeight = FontWeights.Medium,
                    Foreground = Brushes.White,
                    Opacity = isActive ? 0.72 : 0.36,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0),
                    TextAlignment = centered ? TextAlignment.Center : (isSecondAgent ? TextAlignment.Right : TextAlignment.Left)
                });
            }

            if (showTrans && !string.IsNullOrEmpty(line.Translation))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = line.Translation,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = Math.Max(14, fontSize * 0.56),
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(220, 235, 255)),
                    Opacity = isActive ? 0.82 : 0.42,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0),
                    TextAlignment = centered ? TextAlignment.Center : (isSecondAgent ? TextAlignment.Right : TextAlignment.Left)
                });
            }

            container.Child = stack;
            if (onClickSeek != null) container.MouseLeftButtonUp += delegate { onClickSeek(); };
            return container;
        }
    }

    public sealed class LyricsWindow : Window
    {
        private readonly AudioEngine audio;
        private readonly AppSettings preferences;
        private readonly DispatcherTimer timer;
        private readonly TextBlock title, status, offsetText;
        private readonly StackPanel stageHost;
        private readonly Border coverFocusPanel;
        private readonly Grid coverFocus3DHost;
        private readonly Grid weatherBackdropLayer;
        private readonly Image bgCoverImage, centerCoverImage;
        private readonly Ellipse tranceOrbA, tranceOrbB;
        private readonly TranslateTransform tranceMoveA, tranceMoveB;
        private readonly Brush tranceFillA, tranceFillB;
        private string lastWeatherBackdropKey;
        private readonly TextBlock coverTitleText, coverArtistText;
        private readonly WrapPanel topToolbar;
        private readonly Button playBtn, coverToggleBtn, settingsToggleBtn;
        private readonly ComboBox stylePicker;
        private readonly ComboBox displayPicker;
        private readonly CheckBox keepAwake, matchAlbum;
        private Brush customPrimary, customSecondary, customHighlight;
        private Color albumAccent = Color.FromRgb(255, 118, 54);
        private Color albumDeep = Color.FromRgb(18, 22, 32);
        private bool awakeSet;
        private bool showCoverFocus;
        private bool showTopSettings;

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);

        private readonly List<SyncedLyricLine> demo = LyricsParser.Parse(
            "[00:00.00]<00:00.00>Where <00:00.55>are <00:01.00>you <00:01.55>now\n" +
            "[00:02.60]<00:02.60>Fillin' <00:03.25>me <00:03.95>up\n" +
            "[00:05.20]<00:05.20>We <00:05.65>were <00:06.10>too <00:06.55>close <00:07.05>to <00:07.45>the <00:07.90>stars\n" +
            "[00:10.00]");

        private DateTime demoStart;
        private bool preview;
        private bool fullScreen;
        private LyricsOverlay overlay;
        private string lastTrackId;
        private string lastArtUrl;
        private double fontSize = 52;
        private int fontIndex, palette, offsetMs;
        private readonly string[] fonts = { "Segoe UI", "Calibri", "Arial", "Segoe UI Variable Display, Segoe UI", "Georgia", "Consolas", "Trebuchet MS" };
        private readonly string[] backgrounds = { "#0A0A0D", "#181024", "#0E1E19", "#141414", "#F4EDE8" };

        public LyricsWindow(AudioEngine engine) : this(engine, new AppSettings()) { }

        public LyricsWindow(AudioEngine engine, AppSettings settings)
        {
            preferences = settings ?? new AppSettings();
            fontIndex = Math.Max(0, Math.Min(fonts.Length - 1, preferences.LyricsFont));
            palette = Math.Max(0, Math.Min(backgrounds.Length - 1, preferences.LyricsPalette));
            offsetMs = preferences.LyricsOffsetMs;
            if (preferences.LyricsSize >= 24 && preferences.LyricsSize <= 110) fontSize = preferences.LyricsSize;
            customPrimary = ReadBrush(preferences.LyricsPrimaryColor);
            customSecondary = ReadBrush(preferences.LyricsSecondaryColor);
            customHighlight = ReadBrush(preferences.LyricsHighlightColor);

            audio = engine;
            Icon = Brand.Logo();
            Title = "Arctic hood | Lyrics Stage";
            Width = 1060;
            Height = 720;
            MinWidth = 640;
            MinHeight = 460;
            Background = new SolidColorBrush(Color.FromRgb(10, 10, 14));

            Grid shell = new Grid { ClipToBounds = true };

            // Layer 0: Blurred Album Art + Live Orbiting Trance Aurora Orbs (GPU cached, 60fps fluid)
            Grid bgLayer = new Grid { IsHitTestVisible = false, CacheMode = new BitmapCache() };
            bgCoverImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                Opacity = 0.56,
                Effect = new BlurEffect { Radius = 76, RenderingBias = RenderingBias.Performance }
            };
            Border bgScrim = new Border { Background = new SolidColorBrush(Color.FromArgb(148, 6, 6, 10)) };
            bgLayer.Children.Add(bgCoverImage);
            bgLayer.Children.Add(bgScrim);
            shell.Children.Add(bgLayer);

            // Living Trance Glass Orbs (hardware-accelerated TranslateTransform orbit)
            tranceMoveA = new TranslateTransform(-140, -90);
            RadialGradientBrush rbA = new RadialGradientBrush(Color.FromArgb(130, albumAccent.R, albumAccent.G, albumAccent.B), Color.FromArgb(0, albumAccent.R, albumAccent.G, albumAccent.B));
            tranceFillA = rbA;
            tranceOrbA = new Ellipse
            {
                Width = 640,
                Height = 640,
                Fill = tranceFillA,
                Opacity = 0.52,
                IsHitTestVisible = false,
                RenderTransform = tranceMoveA,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            tranceMoveB = new TranslateTransform(160, 110);
            RadialGradientBrush rbB = new RadialGradientBrush(Color.FromArgb(120, 145, 70, 255), Color.FromArgb(0, 145, 70, 255));
            tranceFillB = rbB;
            tranceOrbB = new Ellipse
            {
                Width = 560,
                Height = 560,
                Fill = tranceFillB,
                Opacity = 0.44,
                IsHitTestVisible = false,
                RenderTransform = tranceMoveB,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            shell.Children.Add(tranceOrbA);
            shell.Children.Add(tranceOrbB);

            // Full-Screen Weather & Atmospheric Backdrop Layer (covers 100% of Stage View behind lyrics!)
            weatherBackdropLayer = new Grid { IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            shell.Children.Add(weatherBackdropLayer);
            SizeChanged += delegate { RefreshStageWeatherBackdrop(); };
            Loaded += delegate { RefreshStageWeatherBackdrop(); };

            // Layer 1: Foreground Stage
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            topToolbar = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(18, 12, 18, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            stylePicker = new ComboBox { Width = 175, Margin = new Thickness(3), VerticalContentAlignment = VerticalAlignment.Center };
            for (int i = 0; i < VerciLyricsRenderer.StyleNames.Length; i++) stylePicker.Items.Add(VerciLyricsRenderer.StyleNames[i]);
            stylePicker.SelectedIndex = Math.Max(0, Math.Min(VerciLyricsRenderer.StyleNames.Length - 1, preferences.LyricsStyle));
            stylePicker.SelectionChanged += delegate { ForceUpdate(); };
            topToolbar.Children.Add(stylePicker);

            AddButton(topToolbar, "A-", delegate { fontSize = Math.Max(24, fontSize - 5); ForceUpdate(); });
            AddButton(topToolbar, "A+", delegate { fontSize = Math.Min(110, fontSize + 5); ForceUpdate(); });
            AddButton(topToolbar, "Font", delegate { fontIndex = (fontIndex + 1) % fonts.Length; ForceUpdate(); });
            AddButton(topToolbar, "Backdrop", delegate { palette = (palette + 1) % backgrounds.Length; ForceUpdate(); });
            AddButton(topToolbar, "Preview", delegate { preview = !preview; demoStart = DateTime.UtcNow; ForceUpdate(); });
            AddButton(topToolbar, "Load LRC", delegate { LoadLrc(); });
            AddButton(topToolbar, "-0.25s", delegate { offsetMs -= 250; preferences.LyricsOffsetMs = offsetMs; ForceUpdate(); });
            AddButton(topToolbar, "+0.25s", delegate { offsetMs += 250; preferences.LyricsOffsetMs = offsetMs; ForceUpdate(); });
            offsetText = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, FontFamily = ThemePalette.MonoFont, FontSize = 11 };
            topToolbar.Children.Add(offsetText);

            displayPicker = new ComboBox { Width = 96, Margin = new Thickness(3), ToolTip = "Choose display for click-through desktop overlay" };
            for (int i = 0; i < System.Windows.Forms.Screen.AllScreens.Length; i++) displayPicker.Items.Add("Display " + (i + 1));
            displayPicker.SelectedIndex = 0;
            topToolbar.Children.Add(displayPicker);

            matchAlbum = new CheckBox { Content = "Match album cover", Margin = new Thickness(8, 4, 6, 4), VerticalAlignment = VerticalAlignment.Center, IsChecked = preferences.LyricsMatchAlbum, Foreground = Brushes.White };
            matchAlbum.Checked += delegate { ForceUpdate(); };
            matchAlbum.Unchecked += delegate { ForceUpdate(); };
            topToolbar.Children.Add(matchAlbum);

            AddButton(topToolbar, "Text Color", delegate { customPrimary = ChooseColor(customPrimary); ForceUpdate(); });
            AddButton(topToolbar, "Reset", delegate { customPrimary = customSecondary = customHighlight = null; ForceUpdate(); });

            keepAwake = new CheckBox { Content = "Keep awake", Margin = new Thickness(6, 4, 6, 4), VerticalAlignment = VerticalAlignment.Center, IsChecked = preferences.LyricsKeepAwake, Foreground = Brushes.LightGray };
            topToolbar.Children.Add(keepAwake);
            Grid.SetRow(topToolbar, 0);
            root.Children.Add(topToolbar);

            // Center Stage: Switches cleanly between Verci Kinetic Lyrics & Lumn Album Cover Player (Photo 4)
            Grid centerArea = new Grid { Margin = new Thickness(32, 12, 32, 12) };

            StackPanel lyricsCenterWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            title = new TextBlock { FontSize = 13, FontFamily = ThemePalette.BodyFont, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 20), Opacity = 0.72, TextWrapping = TextWrapping.Wrap };
            stageHost = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            lyricsCenterWrap.Children.Add(title);
            lyricsCenterWrap.Children.Add(stageHost);
            centerArea.Children.Add(new Viewbox { Child=lyricsCenterWrap, StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center });

            // Photo 4 Lumn Centered Square Album Cover Panel with Live 3D Tracked Lyrics
            coverFocusPanel = new Border { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            StackPanel coverStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            coverFocus3DHost = new Grid { Width = 300, Height = 300, Margin = new Thickness(0, 0, 0, 16) };
            centerCoverImage = new Image { Stretch = Stretch.UniformToFill };
            coverTitleText = new TextBlock { FontFamily = ThemePalette.HeadlineFont, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };
            coverArtistText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 14, Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            coverStack.Children.Add(coverFocus3DHost);
            coverStack.Children.Add(coverTitleText);
            coverStack.Children.Add(coverArtistText);
            coverFocusPanel.Child = coverStack;
            centerArea.Children.Add(coverFocusPanel);

            Grid.SetRow(centerArea, 1);
            root.Children.Add(centerArea);

            // Bottom Layer: Minimal Frosted Circular Player Controls (Exact Photo 4 & 5 Aesthetic!)
            StackPanel bottomDock = new StackPanel { Margin = new Thickness(0, 4, 0, 22), HorizontalAlignment = HorizontalAlignment.Center };

            StackPanel row1 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
            row1.Children.Add(MakeRoundBtn("↺", "Back 10s", 34, delegate { audio.Seek(audio.CurrentPosition - TimeSpan.FromSeconds(10)); }));
            row1.Children.Add(MakeRoundBtn("⏮", "Previous track", 36, delegate { audio.Previous(); }));
            playBtn = MakeRoundBtn("⏸", "Play / Pause", 46, delegate { audio.TogglePlay(); });
            playBtn.FontSize = 16;
            row1.Children.Add(playBtn);
            row1.Children.Add(MakeRoundBtn("⏭", "Next track", 36, delegate { audio.Next(); }));
            row1.Children.Add(MakeRoundBtn("↻", "Forward 10s", 34, delegate { audio.Seek(audio.CurrentPosition + TimeSpan.FromSeconds(10)); }));
            bottomDock.Children.Add(row1);

            StackPanel row2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            coverToggleBtn = MakeRoundBtn("▣", "Switch between Lyrics Stage & Cover Focus", 32, delegate
            {
                showCoverFocus = !showCoverFocus;
                lyricsCenterWrap.Visibility = showCoverFocus ? Visibility.Collapsed : Visibility.Visible;
                coverFocusPanel.Visibility = showCoverFocus ? Visibility.Visible : Visibility.Collapsed;
                if (stylePicker.SelectedIndex == AmberTrail.StyleIndex) ForceUpdate();
            });
            row2.Children.Add(coverToggleBtn);
            row2.Children.Add(MakeRoundBtn("✦", "Cycle Verci Lyric Style", 32, delegate
            {
                stylePicker.SelectedIndex = (stylePicker.SelectedIndex + 1) % VerciLyricsRenderer.StyleNames.Length;
                ForceUpdate();
            }));
            row2.Children.Add(MakePillBtn("🌧 Weather", "Cycle Fullscreen Weather & Sky Scenes", delegate
            {
                int[] wStyles = new int[] { 7, 11, 12, 13, 14, 15, 16, 22, 23 };
                int cur = stylePicker.SelectedIndex;
                int nextIdx = wStyles[0];
                for (int i = 0; i < wStyles.Length; i++)
                {
                    if (wStyles[i] == cur)
                    {
                        nextIdx = wStyles[(i + 1) % wStyles.Length];
                        break;
                    }
                }
                stylePicker.SelectedIndex = nextIdx;
                ForceUpdate();
            }));
            row2.Children.Add(MakeRoundBtn("◫", "Toggle Desktop Click-Through Overlay", 32, delegate
            {
                if (overlay == null)
                {
                    overlay = new LyricsOverlay(
                        audio,
                        delegate { return stylePicker.SelectedIndex; },
                        delegate { return fontSize; },
                        delegate { return fonts[fontIndex]; },
                        delegate { return offsetMs; },
                        displayPicker.SelectedIndex,
                        delegate { return customPrimary ?? Brushes.White; },
                        delegate { return customSecondary ?? new SolidColorBrush(Color.FromArgb(155, 255, 255, 255)); },
                        delegate { return albumAccent; },
                        delegate { return albumDeep; });
                    overlay.Show();
                    overlay.Closed += delegate { overlay = null; };
                }
                else
                {
                    overlay.Close();
                }
            }));

            settingsToggleBtn = MakePillBtn("Settings", "Show / hide style & offset bar", delegate
            {
                showTopSettings = !showTopSettings;
                topToolbar.Visibility = showTopSettings ? Visibility.Visible : Visibility.Collapsed;
            });
            row2.Children.Add(settingsToggleBtn);

            row2.Children.Add(MakeRoundBtn("⛶", "Toggle Fullscreen Stage (Esc to exit)", 32, delegate { ToggleFullScreen(); }));
            status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), FontFamily = ThemePalette.MonoFont, FontSize = 10, Opacity = 0.72 };
            row2.Children.Add(status);

            bottomDock.Children.Add(row2);
            var controls = new Viewbox { Child = bottomDock, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(12,0,12,0) };
            Grid.SetRow(controls, 2);
            root.Children.Add(controls);

            shell.Children.Add(root);
            Content = shell;

            KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape && fullScreen) ToggleFullScreen();
                else if (e.Key == System.Windows.Input.Key.F11) ToggleFullScreen();
            };

            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += delegate { Update(); };
            timer.Start();

            Closed += delegate
            {
                timer.Stop();
                if (overlay != null) overlay.Close();
                preferences.LyricsStyle = stylePicker.SelectedIndex;
                preferences.LyricsFont = fontIndex;
                preferences.LyricsPalette = palette;
                preferences.LyricsSize = fontSize;
                preferences.LyricsKeepAwake = keepAwake.IsChecked == true;
                preferences.LyricsMatchAlbum = matchAlbum.IsChecked == true;
                preferences.LyricsOffsetMs = offsetMs;
                preferences.LyricsPrimaryColor = BrushString(customPrimary);
                preferences.LyricsSecondaryColor = BrushString(customSecondary);
                preferences.LyricsHighlightColor = BrushString(customHighlight);
                if (awakeSet) SetThreadExecutionState(0x80000000);
                preferences.Save();
            };

            Update();
        }

        private Button MakeRoundBtn(string glyph, string tip, double size, RoutedEventHandler onClick)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(size / 2.0));
            border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(145, 38, 36, 44)));
            border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;

            Button b = new Button
            {
                Content = glyph,
                ToolTip = tip,
                Width = size,
                Height = size,
                Margin = new Thickness(5, 0, 5, 0),
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = tpl
            };
            b.Click += onClick;
            return b;
        }

        private Button MakePillBtn(string label, string tip, RoutedEventHandler onClick)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(999));
            border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(145, 38, 36, 44)));
            border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.PaddingProperty, new Thickness(14, 0, 14, 0));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;

            Button b = new Button
            {
                Content = label,
                ToolTip = tip,
                Height = 32,
                Margin = new Thickness(5, 0, 5, 0),
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Template = tpl
            };
            b.Click += onClick;
            return b;
        }

        private void ForceUpdate()
        {
            lastFrame = null;
            lastWeatherBackdropKey = null;
            Update();
        }

        private void RefreshStageWeatherBackdrop()
        {
            if (weatherBackdropLayer == null) return;
            int styleIdx = Math.Max(0, stylePicker.SelectedIndex);
            if (styleIdx == AmberTrail.StyleIndex && !showCoverFocus)
            {
                lastWeatherBackdropKey = null;
                return;
            }
            double w = ActualWidth > 100 ? ActualWidth : Width;
            double h = ActualHeight > 100 ? ActualHeight : Height;
            string wKey = styleIdx + "|" + ((int)w) + "|" + ((int)h) + "|" + albumAccent.ToString();
            if (wKey == lastWeatherBackdropKey) return;
            lastWeatherBackdropKey = wKey;
            VerciLyricsRenderer.RenderFullWeatherBackdrop(weatherBackdropLayer, w, h, styleIdx, albumAccent);
        }

        private static Brush ReadBrush(string value)
        {
            try { return string.IsNullOrEmpty(value) ? null : ThemePalette.BrushFromHex(value); } catch { return null; }
        }

        private static string BrushString(Brush value) { return value == null ? null : value.ToString(); }

        private static Brush ChooseColor(Brush old)
        {
            using (System.Windows.Forms.ColorDialog dialog = new System.Windows.Forms.ColorDialog())
            {
                SolidColorBrush solid = old as SolidColorBrush;
                if (solid != null) dialog.Color = System.Drawing.Color.FromArgb(solid.Color.R, solid.Color.G, solid.Color.B);
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return old;
                return ThemePalette.BrushFromHex(string.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B));
            }
        }

        private void ToggleFullScreen()
        {
            fullScreen = !fullScreen;
            if (fullScreen)
            {
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None;
                WindowState = WindowState.Maximized;
            }
            else
            {
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.SingleBorderWindow;
            }
        }

        private Button AddButton(Panel panel, string text, RoutedEventHandler action)
        {
            Button b = new Button
            {
                Content = text,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(2),
                Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += action;
            panel.Children.Add(b);
            return b;
        }

        private void LoadLrc()
        {
            TrackItem t = audio.CurrentTrack;
            if (t == null) { MessageBox.Show("Choose a track first."); return; }
            OpenFileDialog dialog = new OpenFileDialog { Filter = "LRC lyrics (*.lrc)|*.lrc|Text files (*.txt)|*.txt", Title = "Choose timed LRC lyrics" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                List<SyncedLyricLine> lines = LyricsParser.Parse(File.ReadAllText(dialog.FileName, Encoding.UTF8));
                if (lines.Count == 0) { MessageBox.Show("No timed lyrics were found. Choose an LRC file with timestamps."); return; }
                t.SyncedLyrics = lines;
                t.LyricsLoaded = true;
                t.LyricsSource = "Local LRC";
                offsetMs = 0;
                ForceUpdate();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not read lyrics: " + ex.Message);
            }
        }

        private readonly PlainLyricTiming plainTiming = new PlainLyricTiming();
        private string lastFrame;
        private object lastLyricData;

        private void Update()
        {
            TrackItem t = audio.CurrentTrack;
            string trackId = t == null ? null : t.Id;
            string artUrl = t == null ? null : t.ArtworkUrl;
            if (trackId != lastTrackId || artUrl != lastArtUrl)
            {
                lastTrackId = trackId;
                lastArtUrl = artUrl;
                if (t != null)
                {
                    AlbumArtFactory.BindArt(bgCoverImage, t.ArtKey, t.ArtworkUrl);
                    AlbumArtFactory.BindArt(centerCoverImage, t.ArtKey, t.ArtworkUrl);
                    coverTitleText.Text = t.Title ?? "";
                    coverArtistText.Text = t.Artist ?? "";
                    ThemePalette.ExtractAlbumColorsAsync(t.ArtKey, t.ArtworkUrl, delegate(Color c1, Color c2)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (audio.CurrentTrack != t) return;
                            albumAccent = c1;
                            albumDeep = c2;
                            ForceUpdate();
                        }));
                    });
                }
            }

            List<SyncedLyricLine> lines = preview ? demo : (t == null ? null : t.SyncedLyrics);
            TimeSpan pos = preview
                ? TimeSpan.FromSeconds((DateTime.UtcNow - demoStart).TotalSeconds % 12)
                : audio.CurrentPosition + TimeSpan.FromMilliseconds(offsetMs);

            int activeLine = LyricsParser.ActiveLine(lines, pos);
            TimeSpan songDuration = preview ? TimeSpan.FromSeconds(12) : audio.CurrentDuration;
            bool estimated = !preview && t != null && (lines == null || lines.Count == 0) && t.LyricsLines != null && t.LyricsLines.Length > 0;
            if (estimated)
            {
                lines = plainTiming.Get(t.LyricsLines, songDuration);
                activeLine = LyricsParser.ActiveLine(lines, pos);
            }
            string[] wDummy;
            int activeWord = WordTimingHelper.GetActiveWordIndex(lines, activeLine, pos, songDuration, out wDummy);

            string key = string.Join("|", preview, trackId, t == null ? null : t.LyricsSource, t != null && t.LyricsLoaded, activeLine, activeWord,
                audio.IsPlaying, stylePicker.SelectedIndex, fontSize, fontIndex, palette, offsetMs,
                matchAlbum.IsChecked, customPrimary, customSecondary, customHighlight, albumAccent.ToString());

            // Continuous 60fps hypnotic trance orb orbit + audio-reactive breathe
            double secTick = Environment.TickCount / 1000.0;
            float peak = OutputMeter.GetPeak();
            double amp = audio.IsPlaying ? (1.0 + peak * 0.45) : 0.72;
            tranceMoveA.X = Math.Sin(secTick * 0.42) * 210.0;
            tranceMoveA.Y = Math.Cos(secTick * 0.31) * 130.0;
            tranceMoveB.X = Math.Cos(secTick * 0.37) * 220.0;
            tranceMoveB.Y = Math.Sin(secTick * 0.29) * 140.0;
            tranceOrbA.Opacity = Math.Min(0.75, 0.38 * amp);
            tranceOrbB.Opacity = Math.Min(0.68, 0.32 * amp);

            object lyricData = lines != null && lines.Count > 0 ? (object)lines : t == null ? null : t.LyricsLines;
            VerciLyricsRenderer.Sample(stageHost,pos,preview || audio.IsPlaying);
            if (key == lastFrame && object.ReferenceEquals(lastLyricData, lyricData)) return;
            lastFrame = key;
            lastLyricData = lyricData;
            RefreshStageWeatherBackdrop();

            RadialGradientBrush rA = tranceFillA as RadialGradientBrush;
            if (rA != null && rA.GradientStops.Count >= 2)
            {
                rA.GradientStops[0].Color = Color.FromArgb(145, albumAccent.R, albumAccent.G, albumAccent.B);
                rA.GradientStops[1].Color = Color.FromArgb(0, albumAccent.R, albumAccent.G, albumAccent.B);
            }

            bool useAlbum = matchAlbum.IsChecked == true;
            Background = customHighlight != null
                ? customHighlight
                : (useAlbum ? ThemePalette.BuildBackdropBrush(albumAccent, albumDeep) : ThemePalette.BrushFromHex(backgrounds[palette]));

            bool isLightBg = !useAlbum && customHighlight == null && palette == 4;
            Brush primary = customPrimary ?? (isLightBg ? Brushes.Black : Brushes.White);
            Brush muted = customSecondary ?? (isLightBg ? Brushes.DimGray : new SolidColorBrush(Color.FromArgb(155, 255, 255, 255)));

            title.Foreground = muted;
            status.Foreground = muted;
            offsetText.Foreground = muted;
            offsetText.Text = string.Format("Offset {0:+0.00;-0.00;0.00}s", offsetMs / 1000.0);

            bool stayAwake = keepAwake.IsChecked == true && audio.IsPlaying;
            if (stayAwake != awakeSet)
            {
                SetThreadExecutionState(stayAwake ? 0x80000002u : 0x80000000u);
                awakeSet = stayAwake;
            }

            if (activeLine < 0 || stylePicker.SelectedIndex == AmberTrail.StyleIndex) stageHost.Children.Clear();

            if (stylePicker.SelectedIndex == AmberTrail.StyleIndex && !showCoverFocus)
            {
                var walk = AmberTrail.Attach(weatherBackdropLayer, audio, () => preview ? 0 : offsetMs,
                    () => preview ? (DateTime.UtcNow - demoStart).TotalSeconds % 12 : audio.CurrentPosition.TotalSeconds, true);
                walk.SetSong(lines, null, songDuration);
                title.Text = "";
                status.Foreground = Brushes.White;
                status.Text = preview ? "Amber Trail   /   Preview" : t == null ? "Choose a song to begin" :
                    t.Title + (estimated ? "   /   Estimated timing" : lines == null || lines.Count == 0 ? (t.LyricsLines == null || t.LyricsLines.Length == 0 ? "   /   Lyrics unavailable" : "   /   Estimated timing") : "");
                playBtn.Content = audio.IsPlaying ? "\u275A\u275A" : "\u25B6";
                return;
            }

            if (preview)
            {
                title.Text = "VERCI  •  STAGE PREVIEW";
                if (activeLine >= 0)
                {
                    VerciLyricsRenderer.Render(stageHost, lines, activeLine, pos, TimeSpan.FromSeconds(12),
                        stylePicker.SelectedIndex, fontSize, fonts[fontIndex], albumAccent, albumDeep, primary, muted, false, "Piccadilly Circus, London", t, true);
                }
                status.Text = VerciLyricsRenderer.StyleNames[Math.Max(0, stylePicker.SelectedIndex)];
                return;
            }

            if (t == null)
            {
                title.Text = "ARCTIC HOOD";
                stageHost.Children.Add(new TextBlock { Text = "Choose a song to begin", FontSize = 26, FontWeight = FontWeights.Bold, Foreground = primary });
                status.Text = "";
                return;
            }

            title.Text = (t.Title ?? "") + "  •  " + (t.Artist ?? "");
            playBtn.Content = audio.IsPlaying ? "⏸" : "▶";

            if (lines == null || lines.Count == 0)
            {
                bool loading = !t.LyricsLoaded && !string.IsNullOrEmpty(t.VideoId);
                stageHost.Children.Add(VerciLyricsRenderer.LyricsStatus(loading, albumAccent));
                status.Text = loading ? "Loading" : "Lyrics unavailable";
                return;
            }

            if (activeLine < 0)
            {
                stageHost.Children.Add(new TextBlock
                {
                    Text = "♪  " + lines[0].Text,
                    FontFamily = new FontFamily(fonts[fontIndex]),
                    FontSize = Math.Max(22, fontSize * 0.6),
                    FontWeight = FontWeights.Bold,
                    Foreground = muted,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                });
                status.Text = "Intro";
                return;
            }

            string sub = !string.IsNullOrEmpty(t.Album) ? (t.Artist + " — " + t.Album) : (t.Artist ?? "");
            VerciLyricsRenderer.Render(stageHost, lines, activeLine, pos, songDuration,
                stylePicker.SelectedIndex, fontSize, fonts[fontIndex], albumAccent, albumDeep, primary, muted, false, sub, t, true);
            if (showCoverFocus && coverFocus3DHost != null)
            {
                coverFocus3DHost.Children.Clear();
                coverFocus3DHost.Children.Add(VerciLyricsRenderer.Build3DAlbumCoverCard(t, lines, activeLine, activeWord, pos, t.Duration, albumAccent, 300, fonts[fontIndex]));
            }
            status.Text = VerciLyricsRenderer.StyleNames[Math.Max(0, stylePicker.SelectedIndex)] + (estimated ? "  /  Estimated timing" : "");
        }
    }

    /// <summary>
    /// Transparent click-through desktop lyrics overlay (Verci-style).
    /// </summary>
    public sealed class LyricsOverlay : Window
    {
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        private readonly AudioEngine audio;
        private readonly Func<int> style;
        private readonly Func<double> size;
        private readonly Func<string> font;
        private readonly Func<int> offset;
        private readonly Func<Brush> mainColor, dimColor;
        private readonly Func<Color> accentGetter, deepGetter;
        private readonly int displayIndex;
        private readonly StackPanel stageHost;
        private readonly DispatcherTimer timer;
        private readonly PlainLyricTiming plainTiming = new PlainLyricTiming();
        private string lastFrame;

        public LyricsOverlay(
            AudioEngine engine,
            Func<int> styleGetter,
            Func<double> sizeGetter,
            Func<string> fontGetter,
            Func<int> offsetGetter,
            int screenIndex,
            Func<Brush> mainGetter,
            Func<Brush> dimGetter,
            Func<Color> albumAccentGetter,
            Func<Color> albumDeepGetter)
        {
            audio = engine;
            style = styleGetter;
            size = sizeGetter;
            font = fontGetter;
            offset = offsetGetter;
            displayIndex = screenIndex;
            mainColor = mainGetter;
            dimColor = dimGetter;
            accentGetter = albumAccentGetter;
            deepGetter = albumDeepGetter;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;

            Grid root = new Grid();
            stageHost = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(72, 0, 72, 86),
                IsHitTestVisible = false
            };
            root.Children.Add(stageHost);
            Content = root;

            SourceInitialized += delegate
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x20 | 0x80);
                System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
                System.Drawing.Rectangle bounds = screens[Math.Max(0, Math.Min(displayIndex, screens.Length - 1))].Bounds;
                SetWindowPos(handle, new IntPtr(-1), bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0010 | 0x0040);
            };

            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += delegate { Refresh(); };
            timer.Start();
            Closed += delegate { timer.Stop(); };
        }

        private void Refresh()
        {
            TrackItem track = audio.CurrentTrack;
            if (style() == AmberTrail.StyleIndex && track != null)
            {
                lastFrame = null;
                var walk = AmberTrail.Attach(stageHost, audio, offset);
                walk.Width = Math.Min(760, Math.Max(100, ActualWidth - 144));
                walk.Height = walk.Width * .5625;
                walk.SetSong(track.SyncedLyrics, track.LyricsLines, audio.CurrentDuration);
                return;
            }
            var lyrics = track == null ? null : track.SyncedLyrics;
            if ((lyrics == null || lyrics.Count == 0) && track != null && track.LyricsLines != null && track.LyricsLines.Length > 0)
                lyrics = plainTiming.Get(track.LyricsLines, audio.CurrentDuration);
            TimeSpan pos = audio.CurrentPosition + TimeSpan.FromMilliseconds(offset());
            VerciLyricsRenderer.Sample(stageHost,pos,audio.IsPlaying);
            int active = LyricsParser.ActiveLine(lyrics, pos);
            if (active < 0)
            {
                lastFrame = null;
                stageHost.Children.Clear();
                return;
            }
            string[] wDummy;
            int activeWord = WordTimingHelper.GetActiveWordIndex(lyrics, active, pos, audio.CurrentDuration, out wDummy);
            string key = string.Join("|", track.Id, RuntimeHelpers.GetHashCode(lyrics), active, activeWord, style(), size(), font(), accentGetter().ToString());
            if (key == lastFrame) return;
            lastFrame = key;

            string sub = !string.IsNullOrEmpty(track.Album) ? (track.Artist + " — " + track.Album) : (track.Artist ?? "");
            VerciLyricsRenderer.Render(stageHost, lyrics, active, pos, audio.CurrentDuration,
                style(), Math.Min(size(), 44), font(), accentGetter(), deepGetter(), mainColor(), dimColor(), true, sub, track);
        }
    }
}
