using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sonora
{
    /// <summary>
    /// Spotify Desktop Windows theme tokens + album color extraction + Verci word timing helper.
    /// </summary>
    public sealed class ThemePalette
    {
        public bool IsDark { get; set; }

        public Brush SpotifyGreen { get; set; }
        public Brush OnSpotifyGreen { get; set; }
        public Brush Primary { get; set; }
        public Brush OnPrimary { get; set; }
        public Brush ActivePill { get; set; }
        public Brush OnActivePill { get; set; }
        public Brush PlayCircleBg { get; set; }
        public Brush PlayCircleFg { get; set; }

        public Brush Secondary { get; set; }
        public Brush SecondaryContainer { get; set; }
        public Brush OnSecondaryContainer { get; set; }

        public Brush ShellBg { get; set; }
        public Brush PaneBg { get; set; }
        public Brush CardBg { get; set; }
        public Brush ElevatedBg { get; set; }
        public Brush HoverBg { get; set; }
        public Brush QuickTileBg { get; set; }
        public Brush QuickTileHoverBg { get; set; }
        public Brush TrackRail { get; set; }
        public Brush TrackFill { get; set; }

        public Brush OnSurface { get; set; }
        public Brush OnSurfaceVariant { get; set; }
        public Brush MutedText { get; set; }
        public Brush Divider { get; set; }
        public Brush FocusBorder { get; set; }
        public Brush ScrollThumb { get; set; }
        public Brush ScrollThumbHover { get; set; }

        public Brush FeedTopGradient { get; set; }
        public Brush LikedGradient { get; set; }
        public Brush Scrim { get; set; }

        private static readonly object ColorCacheLock = new object();
        private static readonly Dictionary<string, Color[]> AlbumColorCache = new Dictionary<string, Color[]>();

        private ThemePalette() { }

        public static Color[] GetFallbackAlbumColors(string artKey)
        {
            if (artKey == "midnight_telemetry") return new Color[] { ColorFromHex("#1ED760"), ColorFromHex("#0F4C3A") };
            if (artKey == "koto_tape") return new Color[] { ColorFromHex("#FF5E8E"), ColorFromHex("#6B1D3B") };
            if (artKey == "velvet_static") return new Color[] { ColorFromHex("#A56BFF"), ColorFromHex("#3F1F6B") };
            if (artKey == "solaris_echoes") return new Color[] { ColorFromHex("#FF8A4C"), ColorFromHex("#6E2D12") };
            if (artKey == "local_audio") return new Color[] { ColorFromHex("#4DA3FF"), ColorFromHex("#1A396B") };
            return new Color[] { ColorFromHex("#3CE0A1"), ColorFromHex("#17463A") };
        }

        public static void ExtractAlbumColorsAsync(string artKey, string artworkUrl, Action<Color, Color> callback)
        {
            Color[] fallback = GetFallbackAlbumColors(artKey);
            if (string.IsNullOrEmpty(artworkUrl))
            {
                if (callback != null) callback(fallback[0], fallback[1]);
                return;
            }

            lock (ColorCacheLock)
            {
                Color[] cached;
                if (AlbumColorCache.TryGetValue(artworkUrl, out cached))
                {
                    if (callback != null) callback(cached[0], cached[1]);
                    return;
                }
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Color c1 = fallback[0];
                Color c2 = fallback[1];
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(artworkUrl);
                    req.Timeout = 6000;
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:88.0) Gecko/20100101 Firefox/88.0";
                    using (WebResponse resp = req.GetResponse())
                    using (Stream src = resp.GetResponseStream())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        if (src != null)
                        {
                            src.CopyTo(ms);
                            ms.Position = 0;
                            BitmapImage bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.DecodePixelWidth = 36;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();

                            FormatConvertedBitmap fmt = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                            fmt.Freeze();
                            int stride = fmt.PixelWidth * 4;
                            byte[] px = new byte[stride * fmt.PixelHeight];
                            fmt.CopyPixels(px, stride, 0);

                            long rSum = 0, gSum = 0, bSum = 0, count = 0;
                            long rVivid = 0, gVivid = 0, bVivid = 0, vCount = 0;
                            for (int i = 0; i < px.Length; i += 4)
                            {
                                if (px[i + 3] < 128) continue;
                                int b = px[i], g = px[i + 1], r = px[i + 2];
                                rSum += r; gSum += g; bSum += b; count++;
                                int maxC = Math.Max(r, Math.Max(g, b));
                                int minC = Math.Min(r, Math.Min(g, b));
                                if (maxC - minC > 35 && maxC > 55)
                                {
                                    rVivid += r; gVivid += g; bVivid += b; vCount++;
                                }
                            }
                            if (vCount > 0)
                            {
                                c1 = Color.FromRgb((byte)(rVivid / vCount), (byte)(gVivid / vCount), (byte)(bVivid / vCount));
                            }
                            else if (count > 0)
                            {
                                c1 = Color.FromRgb((byte)(rSum / count), (byte)(gSum / count), (byte)(bSum / count));
                            }
                            c2 = Color.FromRgb(
                                (byte)Math.Max(18, (int)(c1.R * 0.42)),
                                (byte)Math.Max(18, (int)(c1.G * 0.42)),
                                (byte)Math.Max(22, (int)(c1.B * 0.48)));
                        }
                    }
                }
                catch
                {
                }

                lock (ColorCacheLock)
                {
                    AlbumColorCache[artworkUrl] = new Color[] { c1, c2 };
                }
                if (callback != null) callback(c1, c2);
            });
        }

        public Brush GetLyricsBackdrop(string artKey)
        {
            Color[] cols = GetFallbackAlbumColors(artKey);
            return BuildBackdropBrush(cols[0], cols[1]);
        }

        public static Brush BuildBackdropBrush(Color primary, Color deep)
        {
            Color top = Color.FromRgb(
                (byte)Math.Max(24, Math.Min(145, (int)(primary.R * 0.58))),
                (byte)Math.Max(22, Math.Min(145, (int)(primary.G * 0.58))),
                (byte)Math.Max(28, Math.Min(155, (int)(primary.B * 0.58))));
            Color bottom = Color.FromRgb(
                (byte)Math.Max(12, Math.Min(70, (int)(deep.R * 0.65))),
                (byte)Math.Max(12, Math.Min(70, (int)(deep.G * 0.65))),
                (byte)Math.Max(16, Math.Min(80, (int)(deep.B * 0.65))));

            LinearGradientBrush grad = new LinearGradientBrush(top, bottom, 115.0);
            grad.Freeze();
            return grad;
        }

        public static ThemePalette CreateDark()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = true;

            p.SpotifyGreen = BrushFromHex("#1ED760");
            p.OnSpotifyGreen = BrushFromHex("#000000");
            p.Primary = p.SpotifyGreen;
            p.OnPrimary = p.OnSpotifyGreen;
            p.ActivePill = BrushFromHex("#FFFFFF");
            p.OnActivePill = BrushFromHex("#000000");
            p.PlayCircleBg = BrushFromHex("#FFFFFF");
            p.PlayCircleFg = BrushFromHex("#000000");

            p.Secondary = BrushFromHex("#1ED760");
            p.SecondaryContainer = BrushFromHex("#1D3326");
            p.OnSecondaryContainer = BrushFromHex("#1ED760");

            p.ShellBg = BrushFromHex("#000000");
            p.PaneBg = BrushFromHex("#121212");
            p.CardBg = BrushFromHex("#181818");
            p.ElevatedBg = BrushFromHex("#1F1F1F");
            p.HoverBg = BrushFromHex("#2A2A2A");

            SolidColorBrush qBg = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255));
            qBg.Freeze();
            p.QuickTileBg = qBg;

            SolidColorBrush qHover = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));
            qHover.Freeze();
            p.QuickTileHoverBg = qHover;

            p.TrackRail = BrushFromHex("#4D4D4D");
            p.TrackFill = BrushFromHex("#FFFFFF");

            p.OnSurface = BrushFromHex("#FFFFFF");
            p.OnSurfaceVariant = BrushFromHex("#B3B3B3");
            p.MutedText = BrushFromHex("#727272");
            p.Divider = BrushFromHex("#282828");
            p.FocusBorder = BrushFromHex("#535353");

            SolidColorBrush st = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255));
            st.Freeze();
            p.ScrollThumb = st;
            SolidColorBrush sth = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255));
            sth.Freeze();
            p.ScrollThumbHover = sth;

            LinearGradientBrush feedGrad = new LinearGradientBrush();
            feedGrad.StartPoint = new Point(0, 0);
            feedGrad.EndPoint = new Point(0, 1);
            feedGrad.GradientStops.Add(new GradientStop(ColorFromHex("#224436"), 0.0));
            feedGrad.GradientStops.Add(new GradientStop(ColorFromHex("#172620"), 0.45));
            feedGrad.GradientStops.Add(new GradientStop(ColorFromHex("#121212"), 1.0));
            feedGrad.Freeze();
            p.FeedTopGradient = feedGrad;

            LinearGradientBrush liked = new LinearGradientBrush(
                ColorFromHex("#450AF5"),
                ColorFromHex("#C4EFD9"),
                45.0);
            liked.Freeze();
            p.LikedGradient = liked;

            p.Scrim = new SolidColorBrush(Color.FromArgb(190, 0, 0, 0));
            p.Scrim.Freeze();
            return p;
        }

        public static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;

            p.SpotifyGreen = BrushFromHex("#1DB954");
            p.OnSpotifyGreen = BrushFromHex("#FFFFFF");
            p.Primary = p.SpotifyGreen;
            p.OnPrimary = p.OnSpotifyGreen;
            p.ActivePill = BrushFromHex("#121212");
            p.OnActivePill = BrushFromHex("#FFFFFF");
            p.PlayCircleBg = BrushFromHex("#121212");
            p.PlayCircleFg = BrushFromHex("#FFFFFF");

            p.Secondary = BrushFromHex("#168B3E");
            p.SecondaryContainer = BrushFromHex("#DFF7E7");
            p.OnSecondaryContainer = BrushFromHex("#0F6B2E");

            p.ShellBg = BrushFromHex("#EFEFEF");
            p.PaneBg = BrushFromHex("#FFFFFF");
            p.CardBg = BrushFromHex("#F5F5F5");
            p.ElevatedBg = BrushFromHex("#EEEEEE");
            p.HoverBg = BrushFromHex("#E2E2E2");
            p.QuickTileBg = BrushFromHex("#EFEFEF");
            p.QuickTileHoverBg = BrushFromHex("#E2E2E2");
            p.TrackRail = BrushFromHex("#D0D0D0");
            p.TrackFill = BrushFromHex("#121212");

            p.OnSurface = BrushFromHex("#121212");
            p.OnSurfaceVariant = BrushFromHex("#5E5E5E");
            p.MutedText = BrushFromHex("#8A8A8A");
            p.Divider = BrushFromHex("#E4E4E4");
            p.FocusBorder = BrushFromHex("#BBBBBB");

            SolidColorBrush st = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0));
            st.Freeze();
            p.ScrollThumb = st;
            SolidColorBrush sth = new SolidColorBrush(Color.FromArgb(145, 0, 0, 0));
            sth.Freeze();
            p.ScrollThumbHover = sth;

            LinearGradientBrush feedGrad = new LinearGradientBrush();
            feedGrad.StartPoint = new Point(0, 0);
            feedGrad.EndPoint = new Point(0, 1);
            feedGrad.GradientStops.Add(new GradientStop(ColorFromHex("#D9F2E2"), 0.0));
            feedGrad.GradientStops.Add(new GradientStop(ColorFromHex("#FFFFFF"), 1.0));
            feedGrad.Freeze();
            p.FeedTopGradient = feedGrad;

            LinearGradientBrush liked = new LinearGradientBrush(
                ColorFromHex("#450AF5"),
                ColorFromHex("#8E8EE5"),
                45.0);
            liked.Freeze();
            p.LikedGradient = liked;

            p.Scrim = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0));
            p.Scrim.Freeze();
            return p;
        }

        public static Color ColorFromHex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush(ColorFromHex(hex));
            brush.Freeze();
            return brush;
        }

        public static readonly FontFamily HeadlineFont = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily BodyFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas");
    }

    /// <summary>
    /// Computes exact or interpolated word-level timing for Verci-style kinetic lyrics.
    /// </summary>
    public static class WordTimingHelper
    {
        private static double EstimatedVocalSpan(List<SyncedLyricLine> lines, int index, TimeSpan duration)
        {
            var line = lines[index];
            var end = index + 1 < lines.Count ? lines[index + 1].Timestamp : duration;
            if (line.EndTimestamp > line.Timestamp && (end <= line.Timestamp || line.EndTimestamp < end))
                end = line.EndTimestamp;
            double ms = (end - line.Timestamp).TotalMilliseconds;
            if (ms <= 0) ms = 4000;
            return (ms > 9500 ? 6500 : ms) * .88;
        }

        public static int GetActiveWordIndex(List<SyncedLyricLine> lines, int activeLineIdx, TimeSpan pos, TimeSpan trackDuration, out string[] words)
        {
            words = new string[0];
            if (lines == null || activeLineIdx < 0 || activeLineIdx >= lines.Count) return -1;

            SyncedLyricLine line = lines[activeLineIdx];
            if (line.Words != null && line.Words.Count > 0)
            {
                // Providers may trim the spaces between words or split one word into syllables.
                var tokensByTime = new List<string>();
                var buffer = new System.Text.StringBuilder();
                var original = line.Text ?? "";
                int cursor = 0, active = -1;
                for (int i = 0; i < line.Words.Count; i++)
                {
                    string raw = line.Words[i].Text ?? "";
                    string part = raw.Trim();
                    if (part.Length == 0) continue;
                    while (cursor < original.Length && char.IsWhiteSpace(original[cursor])) cursor++;
                    bool matches = cursor + part.Length <= original.Length &&
                        string.CompareOrdinal(original, cursor, part, 0, part.Length) == 0;
                    if (matches) cursor += part.Length;
                    if (buffer.Length == 0 && line.Words[i].Timestamp <= pos) active = tokensByTime.Count;
                    buffer.Append(part);
                    if (char.IsWhiteSpace(raw[raw.Length - 1]) ||
                        (matches && cursor < original.Length && char.IsWhiteSpace(original[cursor])))
                    {
                        tokensByTime.Add(buffer.ToString() + " ");
                        buffer.Clear();
                    }
                }
                if (buffer.Length > 0) tokensByTime.Add(buffer.ToString());
                if (tokensByTime.Count > 0)
                {
                    words = tokensByTime.ToArray();
                    return active;
                }
            }

            string text = line.Text ?? string.Empty;
            if (string.IsNullOrEmpty(text)) return -1;

            string[] tokens = text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return -1;

            words = new string[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                words[i] = i < tokens.Length - 1 ? (tokens[i] + " ") : tokens[i];
            }

            double elapsed = (pos - line.Timestamp).TotalMilliseconds;
            if (elapsed < 0) return -1;
            double ratio = Math.Min(0.999, elapsed / EstimatedVocalSpan(lines, activeLineIdx, trackDuration));
            int idx = (int)(ratio * tokens.Length);
            if (idx < 0) idx = 0;
            if (idx >= tokens.Length) idx = tokens.Length - 1;
            return idx;
        }

        public static void GetWordSweepStates(
            List<SyncedLyricLine> lines,
            int activeLineIdx,
            TimeSpan pos,
            TimeSpan trackDuration,
            out string[] tokens,
            out double[] fillProgress)
        {
            tokens = new string[0];
            fillProgress = new double[0];
            if (lines == null || activeLineIdx < 0 || activeLineIdx >= lines.Count) return;

            SyncedLyricLine line = lines[activeLineIdx];
            double posMs = pos.TotalMilliseconds;

            if (line.Parts != null && line.Parts.Count > 0)
            {
                var mainParts = new List<LyricLinePart>();
                foreach (LyricLinePart pt in line.Parts)
                {
                    if (!pt.IsBgVocal && !string.IsNullOrEmpty(pt.Text)) mainParts.Add(pt);
                }
                if (mainParts.Count > 0)
                {
                    tokens = new string[mainParts.Count];
                    fillProgress = new double[mainParts.Count];
                    for (int i = 0; i < mainParts.Count; i++)
                    {
                        tokens[i] = mainParts[i].Text;
                        double dur = mainParts[i].DurationMs > 40 ? mainParts[i].DurationMs : 280;
                        double p = (posMs - mainParts[i].StartMs) / dur;
                        fillProgress[i] = Math.Max(0.0, Math.Min(1.0, p));
                    }
                    return;
                }
            }

            if (line.Words != null && line.Words.Count > 0)
            {
                tokens = new string[line.Words.Count];
                fillProgress = new double[line.Words.Count];
                for (int i = 0; i < line.Words.Count; i++)
                {
                    tokens[i] = line.Words[i].Text;
                    double startMs = line.Words[i].Timestamp.TotalMilliseconds;
                    double endMs = (i + 1 < line.Words.Count)
                        ? line.Words[i + 1].Timestamp.TotalMilliseconds
                        : (startMs + 420);
                    double dur = Math.Max(140, endMs - startMs);
                    double p = (posMs - startMs) / dur;
                    fillProgress[i] = Math.Max(0.0, Math.Min(1.0, p));
                }
                return;
            }

            string text = line.Text ?? string.Empty;
            string[] split = text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (split.Length == 0) return;

            tokens = new string[split.Length];
            fillProgress = new double[split.Length];
            for (int i = 0; i < split.Length; i++)
            {
                tokens[i] = i < split.Length - 1 ? (split[i] + " ") : split[i];
            }

            double lStart = line.Timestamp.TotalMilliseconds;
            double activeSpan = EstimatedVocalSpan(lines, activeLineIdx, trackDuration);
            double wordSpan = activeSpan / tokens.Length;

            for (int i = 0; i < tokens.Length; i++)
            {
                double ws = lStart + i * wordSpan;
                double p = (posMs - ws) / Math.Max(1, wordSpan);
                fillProgress[i] = Math.Max(0.0, Math.Min(1.0, p));
            }
        }
    }
}
