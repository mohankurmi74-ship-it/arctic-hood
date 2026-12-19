using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace Sonora
{
    /// <summary>
    /// 30 Community + Native themes ported from grapedjuice/ytm-rs & Better Lyrics, plus theme.conf overrides.
    /// </summary>
    public sealed class YtmThemePreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Creators { get; set; }
        public string Blurb { get; set; }
        public string AccentHex { get; set; }
        public string BgMode { get; set; } // kawarp | cover_static | cover_fullbleed | accent_gradient
        public string SolidDarkHex { get; set; }
        public string SolidLightHex { get; set; }
        public string LyricFont { get; set; }
        public double DimAlpha { get; set; }
        public bool CenterLyrics { get; set; }
        public bool GlassSurfaces { get; set; }
        public bool SpinningRecord { get; set; }
        public bool GlowActiveWords { get; set; }
        public bool DepthFadePast { get; set; }
    }

    public static class YtmThemeCatalog
    {
        public static readonly YtmThemePreset[] All = new YtmThemePreset[]
        {
            new YtmThemePreset { Id="crimson-ivory", Name="Crimson Burgundy & Ivory", Creators="Arctic hood Signature", Blurb="Deep Crimson Burgundy (#790B13) paired with Warm Ivory Cream (#FFF0DC) surfaces and high-contrast lyrics.", AccentHex="#790B13", BgMode="kawarp", SolidDarkHex="#120406", SolidLightHex="#FFF0DC", LyricFont="Playfair Display, Georgia", DimAlpha=0.30, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="ytm-rs", Name="ytm-rs", Creators="grapedjuice", Blurb="Follows the song's album cover with rich drifting aura and glowing Better Lyrics.", AccentHex="#FF3048", BgMode="kawarp", SolidDarkHex="#0C0A0E", SolidLightHex="#F5F3F7", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.35, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="apple-music", Name="Apple Music", Creators="tposejank", Blurb="Bold left-aligned lyrics with depth fade, warped cover backdrop and signature crimson accent.", AccentHex="#FA586A", BgMode="kawarp", SolidDarkHex="#000000", SolidLightHex="#F9F6F6", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.22, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="apple-music-v3", Name="Apple Music Refine", Creators="ankit008-mishra", Blurb="Large bold karaoke lyrics, saturated drifting cover backdrop and liquid-glass panels.", AccentHex="#FA586A", BgMode="kawarp", SolidDarkHex="#050507", SolidLightHex="#FAF8F9", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.22, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="ad-nextgen", Name="AppleTify", Creators="a-dogann", Blurb="Minimal skin blending Apple Music lyrics with Spotify layout and ruby red accent.", AccentHex="#FA243C", BgMode="cover_static", SolidDarkHex="#08080A", SolidLightHex="#F6F5F7", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.24, GlassSurfaces=false, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="spicy-for-ytm", Name="Spicy for YTM", Creators="spinfal", Blurb="Crisp neon white highlights gliding over a warm reactive kawarp nebula.", AccentHex="#FF5E7E", BgMode="kawarp", SolidDarkHex="#0B0B10", SolidLightHex="#F4F5F8", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.28, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="spinning-record", Name="Spinning Record", Creators="Better Lyrics Community", Blurb="Rotating vinyl LP cover presentation with warm analog lyric contrast.", AccentHex="#F59E0B", BgMode="cover_fullbleed", SolidDarkHex="#100D0B", SolidLightHex="#FAF5EE", LyricFont="Georgia", DimAlpha=0.32, SpinningRecord=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="recover-theme", Name="reCover", Creators="Better Lyrics Community", Blurb="Album-art-first presentation with subtle vinyl motion and clean editorial lyrics.", AccentHex="#38BDF8", BgMode="cover_fullbleed", SolidDarkHex="#0A0E14", SolidLightHex="#F2F6FA", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.30, SpinningRecord=true, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="material3", Name="Material 3", Creators="Google Material", Blurb="Expressive tonal blush surfaces and soft rounded cards synced to Material You tones.", AccentHex="#FFB4A9", BgMode="accent_gradient", SolidDarkHex="#1A1110", SolidLightHex="#FFF8F7", LyricFont="Outfit, Segoe UI", DimAlpha=0.36, GlassSurfaces=false, GlowActiveWords=false },
            new YtmThemePreset { Id="fluent", Name="Fluent (Win 11)", Creators="Microsoft Design", Blurb="Windows 11 Mica/Acrylic aesthetic with system cyan accent and crisp Variable typography.", AccentHex="#60CDFF", BgMode="kawarp", SolidDarkHex="#202020", SolidLightHex="#F3F3F3", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.34, GlassSurfaces=true, GlowActiveWords=false },
            new YtmThemePreset { Id="classic", Name="Classic", Creators="ytm-rs", Blurb="Punchy classic dark Spotify-meets-YTM gradient over deep obsidian.", AccentHex="#1ED760", BgMode="accent_gradient", SolidDarkHex="#0C0A0E", SolidLightHex="#EFEFEF", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.38, GlassSurfaces=false, GlowActiveWords=false },
            new YtmThemePreset { Id="burn", Name="Burn", Creators="Better Lyrics Community", Blurb="Full-bleed saturated album radiance with high-contrast fiery lyric highlights.", AccentHex="#FF6B35", BgMode="cover_fullbleed", SolidDarkHex="#140906", SolidLightHex="#FFF5F0", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.26, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="clarity-theme", Name="Clarity", Creators="Better Lyrics Community", Blurb="Ultra-clean emerald accents and static focused typography for effortless reading.", AccentHex="#1DB954", BgMode="cover_static", SolidDarkHex="#0D1210", SolidLightHex="#F4FAF6", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.40, GlassSurfaces=false },
            new YtmThemePreset { Id="colorful-vocals", Name="Colorful Vocals", Creators="Better Lyrics Community", Blurb="Vivid duet colors and shimmering vocal radiance across dark aurora layers.", AccentHex="#C084FC", BgMode="kawarp", SolidDarkHex="#0E0916", SolidLightHex="#F8F5FC", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.30, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="darky", Name="Darky", Creators="Better Lyrics Community", Blurb="Pitch-black OLED theater canvas with vibrant rose active line pop.", AccentHex="#FA586A", BgMode="kawarp", SolidDarkHex="#000000", SolidLightHex="#F5F5F5", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.22, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="dynamic-background", Name="Dynamic Background", Creators="Better Lyrics Community", Blurb="Fluid slow-drifting album gradients paired with balanced centered lyrics.", AccentHex="#7DD3FC", BgMode="kawarp", SolidDarkHex="#0A0D12", SolidLightHex="#F2F7FC", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.32, CenterLyrics=true, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="eblp", Name="Even Better Lyrics+", Creators="Better Lyrics Community", Blurb="Refined editorial lyric spacing with responsive word-level spring glow.", AccentHex="#34D399", BgMode="kawarp", SolidDarkHex="#0B110F", SolidLightHex="#F3FAF7", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.28, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="expressive", Name="Expressive", Creators="Better Lyrics Community", Blurb="Bold oversized typography with dramatic emphasis on active sung words.", AccentHex="#F472B6", BgMode="cover_fullbleed", SolidDarkHex="#150B12", SolidLightHex="#FDF4F9", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.25, GlowActiveWords=true },
            new YtmThemePreset { Id="glassy-blur", Name="Glassy Blur", Creators="Better Lyrics Community", Blurb="Translucent frosted-glass cards floating over deep ambient cover bokeh.", AccentHex="#E2E8F0", BgMode="kawarp", SolidDarkHex="#0D1015", SolidLightHex="#F4F6F9", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.30, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="lucid", Name="Lucid", Creators="Better Lyrics Community", Blurb="Crystalline frosted transparency and soft halo glow around sung syllables.", AccentHex="#A7F3D0", BgMode="kawarp", SolidDarkHex="#090F0E", SolidLightHex="#F2FAF8", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.30, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="lyric-glow", Name="Lyric Glow", Creators="Better Lyrics Community", Blurb="Electric ice-blue bloom trailing each active word over midnight obsidian.", AccentHex="#67D9FF", BgMode="kawarp", SolidDarkHex="#09090B", SolidLightHex="#F2F9FC", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.25, GlassSurfaces=true, GlowActiveWords=true, DepthFadePast=true },
            new YtmThemePreset { Id="minimal", Name="Minimal", Creators="Better Lyrics Community", Blurb="Distraction-free full-bleed lyrics with crisp contrast and clean padding.", AccentHex="#FFFFFF", BgMode="cover_fullbleed", SolidDarkHex="#111111", SolidLightHex="#FAFAFA", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.34, CenterLyrics=true },
            new YtmThemePreset { Id="minimalism-music", Name="Minimalism Music", Creators="Better Lyrics Community", Blurb="Calm gallery composition balancing cover square and quiet centered verse.", AccentHex="#D4D4D8", BgMode="cover_static", SolidDarkHex="#121214", SolidLightHex="#F7F7F8", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.36 },
            new YtmThemePreset { Id="modern-player", Name="ModernPlayer", Creators="Better Lyrics Community", Blurb="Sharp contemporary player card styling with tight border radii and clean contrast.", AccentHex="#22C55E", BgMode="cover_static", SolidDarkHex="#0E1012", SolidLightHex="#F5F7F8", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.35 },
            new YtmThemePreset { Id="opacity-based-karaoke", Name="Opacity Karaoke", Creators="Better Lyrics Community", Blurb="Clean opacity contrast highlighting active lines without heavy visual glow.", AccentHex="#FFFFFF", BgMode="cover_fullbleed", SolidDarkHex="#101012", SolidLightHex="#F6F6F7", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.20, DepthFadePast=true },
            new YtmThemePreset { Id="spotifont", Name="Spotifont", Creators="Better Lyrics Community", Blurb="Spotify green energy paired with geometric high-legibility lyric cards.", AccentHex="#1ED760", BgMode="accent_gradient", SolidDarkHex="#121212", SolidLightHex="#EFEFEF", LyricFont="Outfit, Segoe UI", DimAlpha=0.38 },
            new YtmThemePreset { Id="spotlight", Name="Spotlight", Creators="Better Lyrics Community", Blurb="Bright stage spotlight isolating the currently sung phrase against deep shadow.", AccentHex="#FDE047", BgMode="cover_fullbleed", SolidDarkHex="#0B0B09", SolidLightHex="#FDFDF5", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.20, CenterLyrics=true, GlowActiveWords=true },
            new YtmThemePreset { Id="sustain", Name="Sustain", Creators="Better Lyrics Community", Blurb="Silky long-decay karaoke glow designed for ambient, soul, and slow-tempo tracks.", AccentHex="#818CF8", BgMode="kawarp", SolidDarkHex="#0A0B14", SolidLightHex="#F4F5FB", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.30, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="thejosueps-equal-tweaks-id", Name="EqualTweaks", Creators="thejosueps", Blurb="Precision balanced typography with subtle gold highlights and clean spacing.", AccentHex="#FBBF24", BgMode="cover_static", SolidDarkHex="#11100C", SolidLightHex="#FAF8F2", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.34 },
            new YtmThemePreset { Id="wolfthee-theme-bytm", Name="Better-YTM", Creators="wolfthee", Blurb="Faithful YouTube Music dark glass upgrade with smooth Better Lyrics sweeps.", AccentHex="#FF2B4E", BgMode="kawarp", SolidDarkHex="#030303", SolidLightHex="#F8F8F8", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.28, GlassSurfaces=true, GlowActiveWords=true },
            new YtmThemePreset { Id="youtube-tv-theme", Name="YouTube TV", Creators="Better Lyrics Community", Blurb="Living-room 10-foot couch UI legibility with wide centered lyric staging.", AccentHex="#FF0033", BgMode="cover_static", SolidDarkHex="#0F0F0F", SolidLightHex="#F5F5F5", LyricFont="Segoe UI Variable Display, Segoe UI", DimAlpha=0.34, CenterLyrics=true }
        };

        public static YtmThemePreset Get(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                foreach (YtmThemePreset t in All)
                {
                    if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) return t;
                }
            }
            return All[0];
        }

        public static Dictionary<string, string> ReadThemeConf()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] candidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SonoraHiFi", "theme.conf"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "theme.conf")
            };
            foreach (string path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    foreach (string raw in File.ReadAllLines(path))
                    {
                        string line = raw.Trim();
                        if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                            map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                    break;
                }
                catch { }
            }
            return map;
        }

        public static Color ResolveAccent(YtmThemePreset preset, string customAccentHex, bool isDark)
        {
            Dictionary<string, string> conf = ReadThemeConf();
            string confAccent;
            if (conf.TryGetValue("accent", out confAccent) && !string.IsNullOrEmpty(confAccent))
            {
                Color? c = TryParseHex(confAccent);
                if (c.HasValue) return c.Value;
            }
            if (!string.IsNullOrEmpty(customAccentHex))
            {
                Color? c = TryParseHex(customAccentHex);
                if (c.HasValue) return c.Value;
            }
            Color? presetCol = TryParseHex(preset.AccentHex);
            if (presetCol.HasValue) return presetCol.Value;
            return isDark ? Color.FromRgb(30, 215, 96) : Color.FromRgb(29, 185, 84);
        }

        public static ThemePalette BuildPalette(string themeId, string customAccentHex, bool isDark)
        {
            YtmThemePreset preset = Get(themeId);
            ThemePalette p = isDark ? ThemePalette.CreateDark() : ThemePalette.CreateLight();
            Dictionary<string, string> conf = ReadThemeConf();

            Color accent = ResolveAccent(preset, customAccentHex, isDark);
            SolidColorBrush accentBrush = FreezeBrush(accent);
            double luma = accent.R * 0.299 + accent.G * 0.587 + accent.B * 0.114;
            SolidColorBrush onAccent = FreezeBrush(luma > 145 ? Colors.Black : Colors.White);

            p.SpotifyGreen = accentBrush;
            p.OnSpotifyGreen = onAccent;
            p.Primary = accentBrush;
            p.OnPrimary = onAccent;
            p.Secondary = accentBrush;
            p.OnSecondaryContainer = accentBrush;

            if (string.Equals(preset.Id, "crimson-ivory", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(customAccentHex))
            {
                if (isDark)
                {
                    // Deep Crimson Burgundy (#790B13) Velvet Night + Warm Ivory Cream (#FFF0DC) Typography
                    Color shell = Color.FromRgb(18, 4, 6);        // #120406 Deepest Burgundy
                    Color pane = Color.FromRgb(29, 6, 10);        // #1D060A Wine Velvet Pane
                    Color card = Color.FromRgb(42, 9, 14);        // #2A090E Burgundy Card
                    Color elevated = Color.FromRgb(58, 12, 19);   // #3A0C13 Crimson Elevated
                    Color hover = Color.FromRgb(82, 16, 25);      // #521019 Rich Crimson Hover
                    Color crimson = Color.FromRgb(121, 11, 19);   // #790B13 Deep Crimson Burgundy
                    Color brightCrimson = Color.FromRgb(196, 42, 54);
                    Color ivory = Color.FromRgb(255, 240, 220);   // #FFF0DC Warm Ivory Cream
                    Color mutedIvory = Color.FromRgb(219, 193, 170);

                    p.ShellBg = FreezeBrush(shell);
                    p.PaneBg = FreezeBrush(pane);
                    p.CardBg = FreezeBrush(card);
                    p.ElevatedBg = FreezeBrush(elevated);
                    p.HoverBg = FreezeBrush(hover);
                    p.QuickTileBg = FreezeBrush(Color.FromArgb(145, 76, 12, 20));
                    p.QuickTileHoverBg = FreezeBrush(Color.FromArgb(205, 121, 11, 19));

                    p.SpotifyGreen = FreezeBrush(brightCrimson);
                    p.OnSpotifyGreen = FreezeBrush(ivory);
                    p.Primary = FreezeBrush(brightCrimson);
                    p.OnPrimary = FreezeBrush(ivory);
                    p.Secondary = FreezeBrush(crimson);
                    p.SecondaryContainer = FreezeBrush(Color.FromRgb(74, 14, 22));
                    p.OnSecondaryContainer = FreezeBrush(ivory);

                    p.ActivePill = FreezeBrush(ivory);
                    p.OnActivePill = FreezeBrush(crimson);
                    p.PlayCircleBg = FreezeBrush(ivory);
                    p.PlayCircleFg = FreezeBrush(crimson);

                    p.OnSurface = FreezeBrush(ivory);
                    p.OnSurfaceVariant = FreezeBrush(mutedIvory);
                    p.MutedText = FreezeBrush(Color.FromRgb(166, 128, 116));
                    p.Divider = FreezeBrush(Color.FromRgb(80, 34, 37));
                    p.FocusBorder = FreezeBrush(ivory);
                    p.TrackRail = FreezeBrush(Color.FromRgb(88, 18, 28));
                    p.TrackFill = FreezeBrush(ivory);

                    LinearGradientBrush grad = new LinearGradientBrush();
                    grad.StartPoint = new Point(0, 0);
                    grad.EndPoint = new Point(0, 1);
                    grad.GradientStops.Add(new GradientStop(crimson, 0.0));
                    grad.GradientStops.Add(new GradientStop(Color.FromRgb(64, 9, 14), 0.45));
                    grad.GradientStops.Add(new GradientStop(pane, 1.0));
                    grad.Freeze();
                    p.FeedTopGradient = grad;

                    LinearGradientBrush liked = new LinearGradientBrush(crimson, ivory, 45.0);
                    liked.Freeze();
                    p.LikedGradient = liked;
                    return p;
                }
                else
                {
                    // Warm Ivory Cream (#FFF0DC) Daylight + Deep Crimson Burgundy (#790B13) Accents
                    Color shell = Color.FromRgb(245, 224, 198);   // Soft Parchment Cream
                    Color ivory = Color.FromRgb(255, 240, 220);   // #FFF0DC Warm Ivory Cream
                    Color card = Color.FromRgb(255, 247, 236);    // Light Ivory Card
                    Color elevated = Color.FromRgb(246, 225, 200);
                    Color hover = Color.FromRgb(234, 205, 174);
                    Color crimson = Color.FromRgb(121, 11, 19);   // #790B13 Deep Crimson Burgundy

                    p.ShellBg = FreezeBrush(shell);
                    p.PaneBg = FreezeBrush(ivory);
                    p.CardBg = FreezeBrush(card);
                    p.ElevatedBg = FreezeBrush(elevated);
                    p.HoverBg = FreezeBrush(hover);
                    p.QuickTileBg = FreezeBrush(elevated);
                    p.QuickTileHoverBg = FreezeBrush(hover);

                    p.SpotifyGreen = FreezeBrush(crimson);
                    p.OnSpotifyGreen = FreezeBrush(ivory);
                    p.Primary = FreezeBrush(crimson);
                    p.OnPrimary = FreezeBrush(ivory);
                    p.Secondary = FreezeBrush(crimson);
                    p.SecondaryContainer = FreezeBrush(Color.FromRgb(240, 204, 206));
                    p.OnSecondaryContainer = FreezeBrush(crimson);

                    p.ActivePill = FreezeBrush(crimson);
                    p.OnActivePill = FreezeBrush(ivory);
                    p.PlayCircleBg = FreezeBrush(crimson);
                    p.PlayCircleFg = FreezeBrush(ivory);

                    p.OnSurface = FreezeBrush(Color.FromRgb(46, 8, 12));
                    p.OnSurfaceVariant = FreezeBrush(Color.FromRgb(112, 42, 48));
                    p.MutedText = FreezeBrush(Color.FromRgb(150, 92, 92));
                    p.Divider = FreezeBrush(Color.FromRgb(220, 189, 160));
                    p.FocusBorder = FreezeBrush(crimson);
                    p.TrackRail = FreezeBrush(Color.FromRgb(222, 192, 166));
                    p.TrackFill = FreezeBrush(crimson);

                    LinearGradientBrush grad = new LinearGradientBrush();
                    grad.StartPoint = new Point(0, 0);
                    grad.EndPoint = new Point(0, 1);
                    grad.GradientStops.Add(new GradientStop(Color.FromArgb(62, 121, 11, 19), 0.0));
                    grad.GradientStops.Add(new GradientStop(ivory, 1.0));
                    grad.Freeze();
                    p.FeedTopGradient = grad;

                    LinearGradientBrush liked = new LinearGradientBrush(crimson, Color.FromRgb(210, 120, 126), 45.0);
                    liked.Freeze();
                    p.LikedGradient = liked;
                    return p;
                }
            }

            if (isDark)
            {
                Color shell = TryParseHex(GetConfOr(conf, "bg", preset.SolidDarkHex)) ?? Color.FromRgb(8, 8, 10);
                Color pane = TryParseHex(GetConfOr(conf, "surface", null)) ?? Lighten(shell, 12);
                Color card = Lighten(pane, 10);
                Color elevated = Lighten(pane, 18);
                Color hover = Lighten(pane, 28);

                p.ShellBg = FreezeBrush(shell);
                p.PaneBg = FreezeBrush(pane);
                p.CardBg = FreezeBrush(card);
                p.ElevatedBg = FreezeBrush(elevated);
                p.HoverBg = FreezeBrush(hover);

                LinearGradientBrush grad = new LinearGradientBrush();
                grad.StartPoint = new Point(0, 0);
                grad.EndPoint = new Point(0, 1);
                grad.GradientStops.Add(new GradientStop(Color.FromRgb((byte)Math.Min(255, shell.R + accent.R / 5), (byte)Math.Min(255, shell.G + accent.G / 5), (byte)Math.Min(255, shell.B + accent.B / 5)), 0.0));
                grad.GradientStops.Add(new GradientStop(pane, 1.0));
                grad.Freeze();
                p.FeedTopGradient = grad;
            }
            else if (!string.IsNullOrEmpty(preset.SolidLightHex))
            {
                Color shell = TryParseHex(GetConfOr(conf, "bg", preset.SolidLightHex)) ?? Color.FromRgb(239, 239, 239);
                p.ShellBg = FreezeBrush(shell);
                LinearGradientBrush grad = new LinearGradientBrush();
                grad.StartPoint = new Point(0, 0);
                grad.EndPoint = new Point(0, 1);
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(46, accent.R, accent.G, accent.B), 0.0));
                grad.GradientStops.Add(new GradientStop(Colors.White, 1.0));
                grad.Freeze();
                p.FeedTopGradient = grad;
            }

            return p;
        }

        private static string GetConfOr(Dictionary<string, string> conf, string key, string fallback)
        {
            string val;
            return (conf != null && conf.TryGetValue(key, out val) && !string.IsNullOrEmpty(val)) ? val : fallback;
        }

        private static Color? TryParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex == "system" || hex == "cover") return null;
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return null; }
        }

        private static Color Lighten(Color c, int delta)
        {
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, c.R + delta)),
                (byte)Math.Max(0, Math.Min(255, c.G + delta)),
                (byte)Math.Max(0, Math.Min(255, c.B + delta)));
        }

        private static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
