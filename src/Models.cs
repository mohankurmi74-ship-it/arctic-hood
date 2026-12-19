using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Sonora
{
    public enum RightPanelTab
    {
        NowPlaying,
        Queue
    }

    public enum FeedCategory
    {
        Home,
        Charts,
        Moods,
        Downloads,
        Lyrics
    }

    public enum YtSearchFilter
    {
        All,
        Songs,
        Videos,
        Albums,
        Artists,
        Playlists
    }

    public enum LibraryFilter
    {
        All,
        Playlist,
        Artist,
        Album,
        Downloads,
        History
    }

    public enum RepeatMode
    {
        Off,
        All,
        One
    }

    public enum LyricSyncKind
    {
        Syllable,
        Word,
        Line,
        Unsynced
    }

    public sealed class LyricLinePart
    {
        public int StartMs { get; set; }
        public int DurationMs { get; set; }
        public string Text { get; set; }
        public bool IsBgVocal { get; set; }
    }

    public sealed class SyncedLyricLine
    {
        public TimeSpan Timestamp { get; set; }
        public TimeSpan EndTimestamp { get; set; }
        public string Text { get; set; }
        public string Agent { get; set; }
        public bool IsInstrumental { get; set; }
        public string Romanization { get; set; }
        public string Translation { get; set; }
        public List<LyricLinePart> Parts { get; set; }
        public List<LyricWord> Words { get; set; }
    }

    public sealed class LyricSourceData
    {
        public string ProviderKey { get; set; }
        public string ProviderName { get; set; }
        public LyricSyncKind SyncKind { get; set; }
        public string Language { get; set; }
        public List<string> Songwriters { get; set; }
        public List<SyncedLyricLine> Lines { get; set; }
        public string[] PlainLines { get; set; }

        public string BadgeText
        {
            get
            {
                if (SyncKind == LyricSyncKind.Syllable) return "SYLLABLE";
                if (SyncKind == LyricSyncKind.Word) return "WORD";
                if (SyncKind == LyricSyncKind.Line) return "LINE";
                return "PLAIN";
            }
        }
    }

    public sealed class TrackItem
    {
        public string Id { get; set; }
        public string VideoId { get; set; }
        public string PlaylistId { get; set; }
        public string BrowseId { get; set; }
        public string ArtistId { get; set; }
        public string AlbumBrowseId { get; set; }
        public string LyricsBrowseId { get; set; }
        public string RelatedBrowseId { get; set; }
        public string ResultType { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string Year { get; set; }
        public string Views { get; set; }
        public TimeSpan Duration { get; set; }
        public string ArtKey { get; set; }
        public string ArtworkUrl { get; set; }
        public string Quality { get; set; }
        public string ShortRate { get; set; }
        public string AboutArtist { get; set; }
        public string MonthlyListeners { get; set; }
        public string MasterEngineer { get; set; }
        public string OutputPath { get; set; }
        public string FilePath { get; set; }
        public string StreamUrl { get; set; }
        public DateTime StreamExpiryUtc { get; set; }
        public string ReleaseDate { get; set; }
        public string Credits { get; set; }
        public string RecordLabel { get; set; }
        public string SourceName { get; set; }
        public bool IsLiked { get; set; }
        public bool IsExplicit { get; set; }
        public bool IsVideoOnly { get; set; }
        public bool IsDownloaded { get; set; }
        public string[] LyricsLines { get; set; }
        public List<SyncedLyricLine> SyncedLyrics { get; set; }
        public List<LyricSourceData> LyricsSources { get; set; }
        public string ActiveLyricsProviderKey { get; set; }
        public bool LyricsLoaded { get; set; }
        public bool LyricsMultiSourceLoaded { get; set; }
        public string LyricsSource { get; set; }
        public bool MetadataEnriched { get; set; }

        public string DurationText
        {
            get { return FormatTime(Duration); }
        }

        public static string FormatTime(TimeSpan ts)
        {
            if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
            int totalMinutes = (int)ts.TotalMinutes;
            return string.Format("{0}:{1:D2}", totalMinutes, ts.Seconds);
        }
    }

    public sealed class YtHomeSection
    {
        public string Title { get; set; }
        public List<TrackItem> Items { get; set; }
    }

    public sealed class YtMoodCategory
    {
        public string Section { get; set; }
        public string Title { get; set; }
        public string Params { get; set; }
    }

    public sealed class YtDetailPage
    {
        public string Kind { get; set; } // "album", "playlist", "artist"
        public string BrowseId { get; set; }
        public string PlaylistId { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Description { get; set; }
        public string ArtworkUrl { get; set; }
        public List<TrackItem> Tracks { get; set; }
        public List<YtHomeSection> Sections { get; set; }
    }

    public sealed class LibraryEntry
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public LibraryFilter Kind { get; set; }
        public string ArtKey { get; set; }
        public string ArtworkUrl { get; set; }
        public bool IsCircleArt { get; set; }
        public bool IsLikedBucket { get; set; }
        public TrackItem TargetTrack { get; set; }
    }

    public sealed class MixCardItem
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string ArtKey { get; set; }
        public string ArtworkUrl { get; set; }
        public bool IsCircleArt { get; set; }
        public TrackItem TargetTrack { get; set; }
    }

    public sealed class AppSettings
    {
        public string RegionCode { get; set; }
        public string LanguageCode { get; set; }
        public bool DarkMode { get; set; }
        public bool SpotifyDefaultApplied { get; set; }
        public bool CrimsonThemeDefaultApplied { get; set; }
        public bool CrimsonPaletteV2Applied { get; set; }
        public bool AppAppearanceV3Applied { get; set; }
        public int SettingsSchemaVersion { get; set; }

        // LyricsWindow preferences
        public int LyricsStyle { get; set; }
        public int LyricsFont { get; set; }
        public int LyricsPalette { get; set; }
        public double LyricsSize { get; set; }
        public bool LyricsKeepAwake { get; set; }
        public bool LyricsMatchAlbum { get; set; }
        public int LyricsOffsetMs { get; set; }
        public string LyricsPrimaryColor { get; set; }
        public string LyricsSecondaryColor { get; set; }
        public string LyricsHighlightColor { get; set; }

        // AmbientWindow preferences
        public int AmbientMode { get; set; }
        public double AmbientWidth { get; set; }
        public double AmbientGlow { get; set; }
        public double AmbientBrightness { get; set; }
        public bool AmbientAlbumColors { get; set; }
        public string AmbientFirstColor { get; set; }
        public string AmbientSecondColor { get; set; }
        public string AmbientDisplays { get; set; }

        // ytm-rs Look & Better Lyrics preferences
        public string ActiveThemeId { get; set; }
        public string CustomAccentHex { get; set; }
        public int LyricsViewMode { get; set; } // 0=Split Stage, 1=Centered Karaoke, 2=Artwork Focus
        public double LyricsScale { get; set; }
        public bool LyricsRomanize { get; set; }
        public bool LyricsTranslate { get; set; }
        public string LyricsTranslateLang { get; set; }
        public bool NetEaseLyricsEnabled { get; set; }
        public string LyricsPinsSerialized { get; set; }
        public string LyricsSongOffsetsSerialized { get; set; }
        public bool AnimatedBackground { get; set; }
        public bool ShowVisualizer { get; set; }

        // ytm-rs Playback, EQ & Services preferences
        public bool SmartShuffle { get; set; }
        public bool SponsorBlockEnabled { get; set; }
        public bool HideExplicit { get; set; }
        public bool KeepScreenOn { get; set; }
        public bool VideoMode { get; set; }
        public double PlaybackSpeed { get; set; }
        public bool PreservePitch { get; set; }
        public bool VolumeNormalize { get; set; }
        public int EqPresetIndex { get; set; }
        public double[] EqBands { get; set; }
        public bool DiscordRpcEnabled { get; set; }
        public string LastFmSessionKey { get; set; }
        public string LastFmUser { get; set; }
        public string ListenBrainzToken { get; set; }
        public string DownloadFolder { get; set; }
        public List<string> SearchHistory { get; set; }

        // Dynamic Top Notch & System HUD settings
        public bool NotchEnabled { get; set; }
        public int NotchDisplayIndex { get; set; }
        public double NotchWidth { get; set; }
        public double NotchHeight { get; set; }
        public double NotchCornerRadius { get; set; }
        public double NotchTopOffset { get; set; }
        public bool NotchAutoHide { get; set; }
        public int NotchLayoutMode { get; set; }
        public int NotchSwipeAction { get; set; }
        public int NotchClickAction { get; set; }
        public string NotchWeatherCity { get; set; }
        public bool NotchExtLyricsTicker { get; set; }
        public bool NotchExtPomodoro { get; set; }
        public bool NotchExtAutoWeatherLyrics { get; set; }
        public bool LockWidgetEnabled { get; set; }

        public AppSettings()
        {
            RegionCode = "ZZ";
            LanguageCode = "en";
            DarkMode = true;
            SpotifyDefaultApplied = true;
            CrimsonThemeDefaultApplied = true;
            CrimsonPaletteV2Applied = true;
            AppAppearanceV3Applied = true;
            LyricsSize = 58;
            LyricsMatchAlbum = true;
            AmbientWidth = 70;
            AmbientGlow = 0.7;
            AmbientBrightness = 0.75;
            AmbientAlbumColors = true;

            ActiveThemeId = "crimson-ivory";
            LyricsViewMode = 0;
            LyricsScale = 1.0;
            LyricsRomanize = true;
            LyricsTranslate = false;
            LyricsTranslateLang = "en";
            AnimatedBackground = true;
            ShowVisualizer = true;
            SponsorBlockEnabled = true;
            PlaybackSpeed = 1.0;
            PreservePitch = true;
            EqBands = new double[10];
            DiscordRpcEnabled = true;
            SearchHistory = new List<string>();
            NotchEnabled = true;
            NotchWidth = 540;
            NotchHeight = 205;
            NotchCornerRadius = 24;
            NotchWeatherCity = "Auto";
            NotchExtLyricsTicker = true;
        }

        public void RecordSearch(string query)
        {
            if (string.IsNullOrEmpty(query)) return;
            string q = query.Trim();
            if (q.Length < 2) return;
            if (SearchHistory == null) SearchHistory = new List<string>();
            for (int i = SearchHistory.Count - 1; i >= 0; i--)
            {
                if (string.Equals(SearchHistory[i], q, StringComparison.OrdinalIgnoreCase))
                {
                    SearchHistory.RemoveAt(i);
                }
            }
            SearchHistory.Insert(0, q);
            if (SearchHistory.Count > 15)
            {
                SearchHistory.RemoveRange(15, SearchHistory.Count - 15);
            }
            Save();
        }

        public string GetPinnedSource(string videoId)
        {
            if (string.IsNullOrEmpty(videoId) || string.IsNullOrEmpty(LyricsPinsSerialized)) return null;
            foreach (string entry in LyricsPinsSerialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = entry.IndexOf('=');
                if (eq > 0 && entry.Substring(0, eq) == videoId) return entry.Substring(eq + 1);
            }
            return null;
        }

        public void SetPinnedSource(string videoId, string providerKey)
        {
            if (string.IsNullOrEmpty(videoId)) return;
            var map = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(LyricsPinsSerialized))
            {
                foreach (string entry in LyricsPinsSerialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = entry.IndexOf('=');
                    if (eq > 0) map[entry.Substring(0, eq)] = entry.Substring(eq + 1);
                }
            }
            if (string.IsNullOrEmpty(providerKey)) map.Remove(videoId);
            else map[videoId] = providerKey;
            var parts = new List<string>();
            foreach (var kv in map) parts.Add(kv.Key + "=" + kv.Value);
            LyricsPinsSerialized = string.Join(";", parts.ToArray());
        }

        public int GetSongOffsetMs(string videoId, string providerKey)
        {
            if (string.IsNullOrEmpty(videoId) || string.IsNullOrEmpty(LyricsSongOffsetsSerialized)) return 0;
            string k = videoId + "|" + (providerKey ?? "");
            foreach (string entry in LyricsSongOffsetsSerialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = entry.IndexOf('=');
                int ms;
                if (eq > 0 && entry.Substring(0, eq) == k && int.TryParse(entry.Substring(eq + 1), out ms))
                    return ms;
            }
            return 0;
        }

        public void SetSongOffsetMs(string videoId, string providerKey, int offsetMs)
        {
            if (string.IsNullOrEmpty(videoId)) return;
            string k = videoId + "|" + (providerKey ?? "");
            var map = new Dictionary<string, int>();
            if (!string.IsNullOrEmpty(LyricsSongOffsetsSerialized))
            {
                foreach (string entry in LyricsSongOffsetsSerialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = entry.IndexOf('=');
                    int ms;
                    if (eq > 0 && int.TryParse(entry.Substring(eq + 1), out ms))
                        map[entry.Substring(0, eq)] = ms;
                }
            }
            if (offsetMs == 0) map.Remove(k);
            else map[k] = offsetMs;
            var parts = new List<string>();
            foreach (var kv in map) parts.Add(kv.Key + "=" + kv.Value);
            LyricsSongOffsetsSerialized = string.Join(";", parts.ToArray());
        }

        private static string GetSettingsPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SonoraHiFi");
            return Path.Combine(dir, "settings.json");
        }

        public static AppSettings Load()
        {
            try
            {
                string path = GetSettingsPath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppSettings loaded = ser.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        if (string.IsNullOrEmpty(loaded.RegionCode)) loaded.RegionCode = "ZZ";
                        if (string.IsNullOrEmpty(loaded.LanguageCode)) loaded.LanguageCode = "en";
                        if (string.IsNullOrEmpty(loaded.ActiveThemeId)) loaded.ActiveThemeId = "ytm-rs";
                        if (loaded.LyricsScale <= 0.1) loaded.LyricsScale = 1.0;
                        if (loaded.SettingsSchemaVersion == 4)
                        {
                            // Amber Trail moved up one position when Rain Lens was retired.
                            if (loaded.LyricsStyle == 27) loaded.LyricsStyle = AmberTrail.StyleIndex;
                            else if (loaded.LyricsStyle == 26) loaded.LyricsStyle = 0;
                            loaded.SettingsSchemaVersion = 5;
                            loaded.Save();
                        }
                        if (loaded.LyricsStyle < 0 || loaded.LyricsStyle >= VerciLyricsRenderer.StyleNames.Length) loaded.LyricsStyle = 24;
                        if (string.IsNullOrEmpty(loaded.LyricsTranslateLang)) loaded.LyricsTranslateLang = "en";
                        if (loaded.PlaybackSpeed <= 0.1) loaded.PlaybackSpeed = 1.0;
                        if (loaded.EqBands == null || loaded.EqBands.Length != 10) loaded.EqBands = new double[10];
                        if (loaded.SearchHistory == null) loaded.SearchHistory = new List<string>();
                        if (loaded.NotchWidth < 340 || loaded.NotchWidth > 920) loaded.NotchWidth = 540;
                        if (loaded.NotchHeight < 150 || loaded.NotchHeight > 420) loaded.NotchHeight = 205;
                        if (loaded.NotchCornerRadius < 8 || loaded.NotchCornerRadius > 40) loaded.NotchCornerRadius = 24;
                        if (string.IsNullOrEmpty(loaded.NotchWeatherCity)) loaded.NotchWeatherCity = "Auto";
                        if (loaded.SettingsSchemaVersion < 4)
                        {
                            loaded.ActiveThemeId = "crimson-ivory";
                            loaded.DarkMode = true;
                            loaded.NotchEnabled = true;
                            loaded.LyricsStyle = 24;
                            loaded.SettingsSchemaVersion = 5;
                            loaded.Save();
                        }
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            AppSettings fresh = new AppSettings();
            fresh.SettingsSchemaVersion = 5;
            fresh.LyricsStyle = 24;
            return fresh;
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(path, ser.Serialize(this));
            }
            catch
            {
            }
        }

        private sealed class LikedTrackDto
        {
            public string Id { get; set; }
            public string VideoId { get; set; }
            public string PlaylistId { get; set; }
            public string BrowseId { get; set; }
            public string ArtistId { get; set; }
            public string Title { get; set; }
            public string Artist { get; set; }
            public string Album { get; set; }
            public double DurationSeconds { get; set; }
            public string ArtKey { get; set; }
            public string ArtworkUrl { get; set; }
            public string Quality { get; set; }
            public string ShortRate { get; set; }
            public string FilePath { get; set; }
            public string SourceName { get; set; }
            public string ResultType { get; set; }
        }

        private static string GetLikedTracksPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SonoraHiFi");
            return Path.Combine(dir, "liked_tracks.json");
        }

        public static List<TrackItem> LoadLikedTracks()
        {
            List<TrackItem> list = new List<TrackItem>();
            try
            {
                string path = GetLikedTracksPath();
                if (!File.Exists(path)) return list;
                string json = File.ReadAllText(path);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                LikedTrackDto[] arr = ser.Deserialize<LikedTrackDto[]>(json);
                if (arr == null) return list;
                for (int i = 0; i < arr.Length; i++)
                {
                    LikedTrackDto d = arr[i];
                    if (d == null || string.IsNullOrEmpty(d.Title)) continue;
                    list.Add(new TrackItem
                    {
                        Id = d.Id,
                        VideoId = d.VideoId,
                        PlaylistId = d.PlaylistId,
                        BrowseId = d.BrowseId,
                        ArtistId = d.ArtistId,
                        Title = d.Title,
                        Artist = d.Artist,
                        Album = d.Album,
                        Duration = TimeSpan.FromSeconds(Math.Max(0, d.DurationSeconds)),
                        ArtKey = d.ArtKey ?? "glass_harbor",
                        ArtworkUrl = d.ArtworkUrl,
                        Quality = d.Quality,
                        ShortRate = d.ShortRate ?? "YTM",
                        FilePath = d.FilePath,
                        SourceName = d.SourceName ?? "Liked",
                        ResultType = d.ResultType ?? "song",
                        IsLiked = true
                    });
                }
            }
            catch
            {
            }
            return list;
        }

        public static void SaveLikedTracks(List<TrackItem> tracks)
        {
            try
            {
                string path = GetLikedTracksPath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                List<LikedTrackDto> dtos = new List<LikedTrackDto>();
                if (tracks != null)
                {
                    for (int i = 0; i < tracks.Count; i++)
                    {
                        TrackItem t = tracks[i];
                        if (t == null) continue;
                        dtos.Add(new LikedTrackDto
                        {
                            Id = t.Id,
                            VideoId = t.VideoId,
                            PlaylistId = t.PlaylistId,
                            BrowseId = t.BrowseId,
                            ArtistId = t.ArtistId,
                            Title = t.Title,
                            Artist = t.Artist,
                            Album = t.Album,
                            DurationSeconds = t.Duration.TotalSeconds,
                            ArtKey = t.ArtKey,
                            ArtworkUrl = t.ArtworkUrl,
                            Quality = t.Quality,
                            ShortRate = t.ShortRate,
                            FilePath = t.FilePath,
                            SourceName = t.SourceName,
                            ResultType = t.ResultType
                        });
                    }
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(path, ser.Serialize(dtos.ToArray()));
            }
            catch
            {
            }
        }
    }
}
