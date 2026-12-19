using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace Sonora
{
    public sealed class SponsorSegment
    {
        public double Start { get; set; }
        public double End { get; set; }
        public double VideoDuration { get; set; }
    }

    public sealed class YtmEqPreset
    {
        public string Name { get; set; }
        public double[] Gains { get; set; }
    }

    public static class YtmEqCatalog
    {
        public static readonly double[] BandsHz = { 31.25, 62.5, 125.0, 250.0, 500.0, 1000.0, 2000.0, 4000.0, 8000.0, 16000.0 };

        public static readonly YtmEqPreset[] Presets = new YtmEqPreset[]
        {
            new YtmEqPreset { Name = "Flat", Gains = new double[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } },
            new YtmEqPreset { Name = "Bass boost", Gains = new double[] { 6, 5, 4, 2, 0.5, 0, 0, 0, 0, 0 } },
            new YtmEqPreset { Name = "Treble boost", Gains = new double[] { 0, 0, 0, 0, 0, 0.5, 2, 4, 5, 6 } },
            new YtmEqPreset { Name = "Vocal", Gains = new double[] { -2, -2, -1, 0, 2, 3, 3, 2, 0, -1 } },
            new YtmEqPreset { Name = "Rock", Gains = new double[] { 4, 3, 2, 0, -1, -1, 1, 2, 3, 4 } },
            new YtmEqPreset { Name = "Pop", Gains = new double[] { -1, 1, 2, 3, 2, 0, -1, -1, 1, 1 } },
            new YtmEqPreset { Name = "Electronic", Gains = new double[] { 5, 4, 1, 0, -2, 0, 1, 2, 4, 5 } },
            new YtmEqPreset { Name = "Acoustic", Gains = new double[] { 3, 3, 2, 1, 1, 1, 2, 3, 2, 2 } },
            new YtmEqPreset { Name = "Classical", Gains = new double[] { 3, 2, 1, 0, 0, 0, -1, 1, 2, 3 } },
            new YtmEqPreset { Name = "Late night", Gains = new double[] { 5, 4, 2, 0, 0, 0, 0, 1, 3, 4 } }
        };
    }

    public static class BetterLyricsService
    {
        private const string LyricsProxyUrl = "https://ytm-rs-lyrics.grapedjuice.workers.dev/v2/lyrics";
        private const string UnisonLyricsUrl = "https://unison.betterlyrics.org/lyrics";
        private const string UnisonTranslateUrl = "https://unison.betterlyrics.org/translate";
        private const string LrcLibSearchUrl = "https://lrclib.net/api/search";
        private const string NetEaseBaseUrl = "https://music.163.com";
        private const string SponsorBlockApi = "https://sponsor.ajay.app/api/skipSegments";
        private const string UserAgent = "ytm-rs/1.0 (+https://github.com/grapedjuice/ytm-rs)";

        private static readonly string[] ProviderPriority =
        {
            "bLyrics-richsynced",
            "unison-richsynced",
            "binimum-richsynced",
            "unison-wordsynced",
            "portato-richsynced",
            "netease-wordsynced",
            "bLyrics-synced",
            "unison-synced",
            "binimum-synced",
            "lrclib-synced",
            "legato-synced",
            "netease-synced",
            "original-retimed",
            "unison-plain",
            "lrclib-plain",
            "netease-plain",
            "yt-lyrics",
            "local-synced",
            "local-plain"
        };

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, List<LyricSourceData>> MemLyricsCache = new Dictionary<string, List<LyricSourceData>>();
        private static readonly Dictionary<string, List<SponsorSegment>> MemSponsorCache = new Dictionary<string, List<SponsorSegment>>();

        static BetterLyricsService()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        private static string GetCacheDir(string sub)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SonoraHiFi", sub);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        private static string SafeFileName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "empty";
            StringBuilder sb = new StringBuilder();
            foreach (char c in key)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
                else sb.Append('_');
            }
            return sb.ToString();
        }

        // Playback and prefetch share individual requests. A slow provider never holds up
        // a successful one, and no worker blocks waiting for another pool worker.
        private static readonly Dictionary<string, List<Task<List<LyricSourceData>>>> Pending =
            new Dictionary<string, List<Task<List<LyricSourceData>>>>();

        private static Task<List<LyricSourceData>> Query(Func<List<LyricSourceData>> fetch)
        {
            return Task.Run(delegate
            {
                try { return fetch(); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Lyrics provider: " + ex.Message);
                    return new List<LyricSourceData>();
                }
            });
        }

        internal static List<LyricSourceData> MergeSources(IEnumerable<LyricSourceData> existing, IEnumerable<LyricSourceData> incoming)
        {
            var merged = new List<LyricSourceData>();
            var seen = new HashSet<string>();
            foreach (var group in new[] {existing, incoming})
            {
                if (group == null) continue;
                foreach (var src in group)
                {
                    if (src == null || string.IsNullOrEmpty(src.ProviderKey)) continue;
                    if ((src.Lines == null || src.Lines.Count == 0) && (src.PlainLines == null || src.PlainLines.Length == 0)) continue;
                    if (seen.Add(src.ProviderKey)) merged.Add(src);
                }
            }
            merged.Sort(delegate(LyricSourceData a, LyricSourceData b)
            {
                int quality = a.SyncKind.CompareTo(b.SyncKind);
                if (quality != 0) return quality;
                int ia = Array.IndexOf(ProviderPriority, a.ProviderKey);
                int ib = Array.IndexOf(ProviderPriority, b.ProviderKey);
                return (ia < 0 ? 999 : ia).CompareTo(ib < 0 ? 999 : ib);
            });
            return merged;
        }

        internal static async Task<List<LyricSourceData>> FetchSourcesAsync(TrackItem track, bool includeNetEase,
            Action<List<LyricSourceData>> onResult)
        {
            string key = (string.IsNullOrEmpty(track.VideoId) ? track.Title + "_" + track.Artist : track.VideoId)
                + (includeNetEase ? "|ne" : "|standard");
            List<Task<List<LyricSourceData>>> shared = null;
            List<LyricSourceData> cached;
            lock (CacheLock)
            {
                if (!MemLyricsCache.TryGetValue(key, out cached) && !Pending.TryGetValue(key, out shared))
                {
                    string title = CleanTitle(track.Title ?? "");
                    string artist = CleanArtist(track.Artist ?? "");
                    int sec = (int)Math.Round(track.Duration.TotalSeconds);
                    int ms = sec * 1000;
                    shared = new List<Task<List<LyricSourceData>>> {
                        Query(() => FetchLrclib(title, artist, sec, ms)),
                        Query(() => FetchBetterLyricsProxy(track, sec, ms)),
                        Query(() => FetchUnison(track, title, artist, sec, ms))
                    };
                    if (includeNetEase && title.Length > 0 && artist.Length > 0 && sec > 0)
                        shared.Add(Query(() => FetchNetEase(title, artist, ms)));
                    Pending.Add(key, shared);
                }
            }
            if (cached != null)
            {
                var copy = new List<LyricSourceData>(cached);
                if (onResult != null) onResult(copy);
                return copy;
            }
            var remaining = new List<Task<List<LyricSourceData>>>(shared);
            var results = new List<LyricSourceData>();
            try
            {
                while (remaining.Count > 0)
                {
                    var ready = await Task.WhenAny(remaining).ConfigureAwait(false);
                    remaining.Remove(ready);
                    var batch = await ready.ConfigureAwait(false);
                    if (batch == null || batch.Count == 0) continue;
                    results = MergeSources(results, batch);
                    if (onResult != null) onResult(results);
                }
                if (results.Count > 0)
                {
                    lock (CacheLock)
                    {
                        if (MemLyricsCache.Count >= 96) MemLyricsCache.Remove(new List<string>(MemLyricsCache.Keys)[0]);
                        MemLyricsCache[key] = results;
                    }
                }
                return results;
            }
            finally
            {
                lock (CacheLock)
                {
                    List<Task<List<LyricSourceData>>> current;
                    if (Pending.TryGetValue(key, out current) && current == shared) Pending.Remove(key);
                }
            }
        }

        internal static LyricSourceData YouTubeSource(TrackItem track)
        {
            bool synced = track.SyncedLyrics != null && track.SyncedLyrics.Count > 0;
            if (!synced && (track.LyricsLines == null || track.LyricsLines.Length == 0)) return null;
            return new LyricSourceData { ProviderKey = "yt-lyrics", ProviderName = track.LyricsSource ?? "YouTube Music",
                SyncKind = synced ? LyricSyncKind.Line : LyricSyncKind.Unsynced, Lines = track.SyncedLyrics, PlainLines = track.LyricsLines };
        }

        public static List<LyricSourceData> FetchAllSources(TrackItem track, bool includeNetEase, bool forceRefresh)
        {
            if (track == null) return new List<LyricSourceData>();
            if (forceRefresh)
            {
                string key = (string.IsNullOrEmpty(track.VideoId) ? track.Title + "_" + track.Artist : track.VideoId)
                    + (includeNetEase ? "|ne" : "|standard");
                lock (CacheLock) MemLyricsCache.Remove(key);
            }
            var results = FetchSourcesAsync(track, includeNetEase, null).GetAwaiter().GetResult();
            return MergeSources(results, new[] { YouTubeSource(track) });
        }

        public static void ApplyPreferredSource(TrackItem track, AppSettings settings)
        {
            if (track == null || track.LyricsSources == null || track.LyricsSources.Count == 0) return;

            string pin = settings != null ? settings.GetPinnedSource(track.VideoId) : null;
            LyricSourceData chosen = null;
            if (!string.IsNullOrEmpty(pin))
            {
                foreach (LyricSourceData src in track.LyricsSources)
                {
                    if (src.ProviderKey == pin) { chosen = src; break; }
                }
            }
            if (chosen == null) chosen = track.LyricsSources[0];

            if (track.ActiveLyricsProviderKey == chosen.ProviderKey &&
                (chosen.Lines != null ? track.SyncedLyrics == chosen.Lines : track.LyricsLines == chosen.PlainLines)) return;
            ApplySource(track, chosen);
        }

        public static void ApplySource(TrackItem track, LyricSourceData chosen)
        {
            if (track == null || chosen == null) return;
            track.ActiveLyricsProviderKey = chosen.ProviderKey;
            track.LyricsSource = chosen.ProviderName + "  \u00B7  " + chosen.BadgeText;
            track.LyricsLoaded = true;

            if (chosen.Lines != null && chosen.Lines.Count > 0)
            {
                track.SyncedLyrics = chosen.Lines;
                var plain = new List<string>();
                foreach (SyncedLyricLine l in chosen.Lines)
                {
                    if (!l.IsInstrumental && !string.IsNullOrEmpty(l.Text)) plain.Add(l.Text);
                }
                track.LyricsLines = plain.ToArray();
            }
            else
            {
                track.SyncedLyrics = null;
                track.LyricsLines = chosen.PlainLines ?? new string[0];
            }
        }

        // -----------------------------------------------------------------
        // 1. BETTER LYRICS SSE PROXY (ytm-rs-lyrics.grapedjuice.workers.dev)
        // -----------------------------------------------------------------
        private static List<LyricSourceData> FetchBetterLyricsProxy(TrackItem track, int durSec, int durMs)
        {
            var list = new List<LyricSourceData>();
            if (string.IsNullOrEmpty(track.VideoId)) return list;

            var form = new List<string>();
            form.Add("videoId=" + Uri.EscapeDataString(track.VideoId));
            if (!string.IsNullOrEmpty(track.Title)) form.Add("song=" + Uri.EscapeDataString(CleanTitle(track.Title)));
            if (!string.IsNullOrEmpty(track.Artist)) form.Add("artist=" + Uri.EscapeDataString(CleanArtist(track.Artist)));
            if (durSec > 0) form.Add("duration=" + durSec.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(track.Album)) form.Add("album=" + Uri.EscapeDataString(track.Album));
            form.Add("alwaysFetchMetadata=false");

            byte[] payload = Encoding.UTF8.GetBytes(string.Join("&", form.ToArray()));
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LyricsProxyUrl);
            req.Method = "POST";
            req.UserAgent = UserAgent;
            req.ContentType = "application/x-www-form-urlencoded";
            req.ContentLength = payload.Length;
            req.Timeout = req.ReadWriteTimeout = 8500;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(payload, 0, payload.Length);
            }

            string sseBody;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                if (resp.StatusCode != HttpStatusCode.OK) return list;
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    sseBody = sr.ReadToEnd();
                }
            }

            if (string.IsNullOrEmpty(sseBody)) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            string[] blocks = Regex.Split(sseBody, @"\r?\n\r?\n");
            foreach (string block in blocks)
            {
                string evName = "";
                StringBuilder dataSb = new StringBuilder();
                foreach (string rawLine in block.Split('\n'))
                {
                    string line = rawLine.TrimEnd('\r');
                    if (line.StartsWith("event:")) evName = line.Substring(6).Trim();
                    else if (line.StartsWith("data:")) dataSb.Append(line.Substring(5).Trim());
                }

                string data = dataSb.ToString();
                if (string.IsNullOrEmpty(data) || data == "[DONE]") continue;
                if (evName == "error") continue;

                Dictionary<string, object> obj = null;
                try { obj = ser.DeserializeObject(data) as Dictionary<string, object>; }
                catch { continue; }
                if (obj == null) continue;

                if (evName == "metadata")
                {
                    double dSec;
                    if (TryReadDouble(obj, "duration", out dSec) && dSec > 0)
                        durMs = (int)Math.Round(dSec * 1000.0);
                    continue;
                }

                string provider = GetStr(obj, "provider");
                Dictionary<string, object> res = obj.ContainsKey("results") ? obj["results"] as Dictionary<string, object> : null;
                if (res == null) continue;

                if (provider == "golyrics")
                {
                    string raw = GetStr(res, "lyrics");
                    if (!string.IsNullOrEmpty(raw))
                    {
                        string ttml = raw;
                        if (raw.TrimStart().StartsWith("{"))
                        {
                            try
                            {
                                var inner = ser.DeserializeObject(raw) as Dictionary<string, object>;
                                string t = inner != null ? GetStr(inner, "ttml") : null;
                                if (!string.IsNullOrEmpty(t)) ttml = t;
                            }
                            catch { }
                        }
                        bool wordSynced;
                        string lang;
                        List<string> writers;
                        List<SyncedLyricLine> parsed = ParseTtml(ttml, durMs, out wordSynced, out lang, out writers);
                        if (parsed.Count > 0)
                        {
                            list.Add(new LyricSourceData
                            {
                                ProviderKey = wordSynced ? "bLyrics-richsynced" : "bLyrics-synced",
                                ProviderName = "Better Lyrics",
                                SyncKind = wordSynced ? LyricSyncKind.Syllable : LyricSyncKind.Line,
                                Language = lang,
                                Songwriters = writers,
                                Lines = parsed
                            });
                        }
                    }
                }
                else if (provider == "binimum")
                {
                    string raw = GetStr(res, "lyrics");
                    if (!string.IsNullOrEmpty(raw))
                    {
                        bool wordSynced;
                        string lang;
                        List<string> writers;
                        List<SyncedLyricLine> parsed = ParseTtml(raw, durMs, out wordSynced, out lang, out writers);
                        string timingType = GetStr(res, "timingType");
                        if (timingType == "syllable") wordSynced = true;
                        else if (timingType == "line") wordSynced = false;
                        if (parsed.Count > 0)
                        {
                            list.Add(new LyricSourceData
                            {
                                ProviderKey = wordSynced ? "binimum-richsynced" : "binimum-synced",
                                ProviderName = "BiniLyrics",
                                SyncKind = wordSynced ? LyricSyncKind.Syllable : LyricSyncKind.Line,
                                Language = lang,
                                Songwriters = writers,
                                Lines = parsed
                            });
                        }
                    }
                }
                else if (provider == "lrclib")
                {
                    string synced = GetStr(res, "synced");
                    if (!string.IsNullOrEmpty(synced))
                    {
                        List<SyncedLyricLine> parsed = ParseLrcRich(synced, durMs);
                        if (parsed.Count > 0)
                        {
                            list.Add(new LyricSourceData
                            {
                                ProviderKey = "lrclib-synced",
                                ProviderName = "LRCLib",
                                SyncKind = LyricSyncKind.Line,
                                Lines = parsed
                            });
                        }
                    }
                    string plain = GetStr(res, "plain");
                    if (!string.IsNullOrEmpty(plain))
                    {
                        string[] lines = plain.Replace("\r", "").Split('\n');
                        list.Add(new LyricSourceData
                        {
                            ProviderKey = "lrclib-plain",
                            ProviderName = "LRCLib",
                            SyncKind = LyricSyncKind.Unsynced,
                            PlainLines = lines
                        });
                    }
                }
                else if (provider == "kugou")
                {
                    string raw = GetStr(res, "lyrics");
                    if (!string.IsNullOrEmpty(raw))
                    {
                        try
                        {
                            var inner = ser.DeserializeObject(raw) as Dictionary<string, object>;
                            string lrc = inner != null ? GetStr(inner, "lyrics") : null;
                            if (!string.IsNullOrEmpty(lrc))
                            {
                                List<SyncedLyricLine> parsed = ParseLrcRich(lrc, durMs);
                                if (parsed.Count > 0)
                                {
                                    list.Add(new LyricSourceData
                                    {
                                        ProviderKey = "legato-synced",
                                        ProviderName = "KuGou (Legato)",
                                        SyncKind = LyricSyncKind.Line,
                                        Lines = parsed
                                    });
                                }
                            }
                        }
                        catch { }
                    }
                }
            }

            return list;
        }

        // -----------------------------------------------------------------
        // 2. UNISON COMMUNITY LYRICS (unison.betterlyrics.org)
        // -----------------------------------------------------------------
        private static List<LyricSourceData> FetchUnison(TrackItem track, string song, string artist, int durSec, int durMs)
        {
            var list = new List<LyricSourceData>();
            if (string.IsNullOrEmpty(track.VideoId)) return list;

            string url = string.Format(
                "{0}?v={1}&song={2}&artist={3}&duration={4}",
                UnisonLyricsUrl,
                Uri.EscapeDataString(track.VideoId),
                Uri.EscapeDataString(song),
                Uri.EscapeDataString(artist),
                durSec.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(track.Album)) url += "&album=" + Uri.EscapeDataString(track.Album);

            string json = HttpGetText(url, 8000, UserAgent);
            if (string.IsNullOrEmpty(json)) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            var root = ser.DeserializeObject(json) as Dictionary<string, object>;
            var data = root != null && root.ContainsKey("data") ? root["data"] as Dictionary<string, object> : null;
            if (data == null) return list;

            string format = GetStr(data, "format");
            string lyricsText = GetStr(data, "lyrics");
            if (string.IsNullOrEmpty(lyricsText)) return list;

            if (format == "ttml")
            {
                bool wordSynced;
                string lang;
                List<string> writers;
                List<SyncedLyricLine> lines = ParseTtml(lyricsText, durMs, out wordSynced, out lang, out writers);
                if (lines.Count > 0)
                {
                    list.Add(new LyricSourceData
                    {
                        ProviderKey = wordSynced ? "unison-richsynced" : "unison-synced",
                        ProviderName = "Unison",
                        SyncKind = wordSynced ? LyricSyncKind.Syllable : LyricSyncKind.Line,
                        Language = lang,
                        Songwriters = writers,
                        Lines = lines
                    });
                }
            }
            else if (format == "lrc")
            {
                string syncType = GetStr(data, "syncType");
                List<SyncedLyricLine> lines = ParseLrcRich(lyricsText, durMs);
                if (lines.Count > 0)
                {
                    list.Add(new LyricSourceData
                    {
                        ProviderKey = syncType == "richsync" ? "unison-wordsynced" : "unison-synced",
                        ProviderName = "Unison",
                        SyncKind = syncType == "richsync" ? LyricSyncKind.Word : LyricSyncKind.Line,
                        Language = GetStr(data, "language"),
                        Lines = lines
                    });
                }
            }
            else if (format == "plain")
            {
                list.Add(new LyricSourceData
                {
                    ProviderKey = "unison-plain",
                    ProviderName = "Unison",
                    SyncKind = LyricSyncKind.Unsynced,
                    PlainLines = lyricsText.Replace("\r", "").Split('\n')
                });
            }

            return list;
        }

        // -----------------------------------------------------------------
        // 3. LRCLIB DIRECT SEARCH + SLOWED/SPED-UP RETIMING
        // -----------------------------------------------------------------
        private static List<LyricSourceData> FetchLrclib(string song, string artist, int durSec, int durMs)
        {
            var list = new List<LyricSourceData>();
            if (string.IsNullOrEmpty(song) || string.IsNullOrEmpty(artist)) return list;

            string url = string.Format(
                "{0}?track_name={1}&artist_name={2}",
                LrcLibSearchUrl,
                Uri.EscapeDataString(song),
                Uri.EscapeDataString(artist));

            string json = HttpGetText(url, 7000, UserAgent);
            if (string.IsNullOrEmpty(json)) return list;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            object[] hits = ser.DeserializeObject(json) as object[];
            if (hits == null || hits.Length == 0) return list;

            Dictionary<string, object> bestSynced = null;
            Dictionary<string, object> bestPlain = null;
            double bestDeltaSynced = double.MaxValue;
            double bestDeltaPlain = double.MaxValue;

            foreach (object o in hits)
            {
                var h = o as Dictionary<string, object>;
                if (h == null) continue;
                object instObj;
                if (h.TryGetValue("instrumental", out instObj) && instObj is bool && (bool)instObj) continue;

                string hTrack = NormalizeCompare(GetStr(h, "trackName"));
                string hArtist = NormalizeCompare(GetStr(h, "artistName"));
                string qTrack = NormalizeCompare(song);
                string qArtist = NormalizeCompare(artist);
                if (!string.IsNullOrEmpty(qTrack) && !string.IsNullOrEmpty(hTrack) &&
                    !hTrack.Contains(qTrack) && !qTrack.Contains(hTrack))
                    continue;
                if (!string.IsNullOrEmpty(qArtist) && !string.IsNullOrEmpty(hArtist) &&
                    !hArtist.Contains(qArtist) && !qArtist.Contains(hArtist))
                    continue;

                double d;
                TryReadDouble(h, "duration", out d);
                double delta = (durSec > 0 && d > 0) ? Math.Abs(d - durSec) : 0;
                if (durSec > 0 && d > 0 && delta > 4.5) continue;

                string synced = GetStr(h, "syncedLyrics");
                if (!string.IsNullOrEmpty(synced) && delta < bestDeltaSynced)
                {
                    bestDeltaSynced = delta;
                    bestSynced = h;
                }
                string plain = GetStr(h, "plainLyrics");
                if (!string.IsNullOrEmpty(plain) && delta < bestDeltaPlain)
                {
                    bestDeltaPlain = delta;
                    bestPlain = h;
                }
            }

            if (bestSynced != null)
            {
                string sText = GetStr(bestSynced, "syncedLyrics");
                List<SyncedLyricLine> lines = ParseLrcRich(sText, durMs);
                if (lines.Count > 0)
                {
                    list.Add(new LyricSourceData
                    {
                        ProviderKey = "lrclib-synced",
                        ProviderName = "LRCLib",
                        SyncKind = LyricSyncKind.Line,
                        Lines = lines
                    });
                }
            }

            if (bestPlain != null)
            {
                string pText = GetStr(bestPlain, "plainLyrics");
                list.Add(new LyricSourceData
                {
                    ProviderKey = "lrclib-plain",
                    ProviderName = "LRCLib",
                    SyncKind = LyricSyncKind.Unsynced,
                    PlainLines = pText.Replace("\r", "").Split('\n')
                });
            }

            return list;
        }

        // -----------------------------------------------------------------
        // 4. NETEASE CLOUD MUSIC (Optional Toggle)
        // -----------------------------------------------------------------
        private static List<LyricSourceData> FetchNetEase(string song, string artist, int durMs)
        {
            var list = new List<LyricSourceData>();
            try
            {
                string q = song + " " + artist;
                string searchUrl = NetEaseBaseUrl + "/api/cloudsearch/pc?s=" + Uri.EscapeDataString(q) + "&type=1&limit=5";
                string searchJson = HttpGetText(searchUrl, 4500, "Mozilla/5.0", NetEaseBaseUrl);
                if (string.IsNullOrEmpty(searchJson)) return list;

                JavaScriptSerializer ser = new JavaScriptSerializer();
                var sRoot = ser.DeserializeObject(searchJson) as Dictionary<string, object>;
                var result = sRoot != null && sRoot.ContainsKey("result") ? sRoot["result"] as Dictionary<string, object> : null;
                object[] songs = result != null && result.ContainsKey("songs") ? result["songs"] as object[] : null;
                if (songs == null || songs.Length == 0) return list;

                long bestId = 0;
                double bestDiff = double.MaxValue;
                foreach (object so in songs)
                {
                    var sObj = so as Dictionary<string, object>;
                    if (sObj == null) continue;
                    double dt;
                    TryReadDouble(sObj, "dt", out dt);
                    double diff = Math.Abs(dt - durMs);
                    if (diff < 5000 && diff < bestDiff)
                    {
                        bestDiff = diff;
                        double idNum;
                        if (TryReadDouble(sObj, "id", out idNum)) bestId = (long)idNum;
                    }
                }
                if (bestId <= 0) return list;

                string lyrUrl = NetEaseBaseUrl + "/api/song/lyric/v1?id=" + bestId + "&lv=-1&tv=-1&rv=-1&yv=-1";
                string lyrJson = HttpGetText(lyrUrl, 4500, "Mozilla/5.0", NetEaseBaseUrl);
                if (string.IsNullOrEmpty(lyrJson)) return list;

                var lRoot = ser.DeserializeObject(lyrJson) as Dictionary<string, object>;
                var lrcObj = lRoot != null && lRoot.ContainsKey("lrc") ? lRoot["lrc"] as Dictionary<string, object> : null;
                string lrcText = lrcObj != null ? GetStr(lrcObj, "lyric") : null;
                if (string.IsNullOrEmpty(lrcText)) return list;

                List<SyncedLyricLine> lines = ParseLrcRich(lrcText, durMs);
                if (lines.Count > 0)
                {
                    var tlrcObj = lRoot.ContainsKey("tlyric") ? lRoot["tlyric"] as Dictionary<string, object> : null;
                    string tlrcText = tlrcObj != null ? GetStr(tlrcObj, "lyric") : null;
                    if (!string.IsNullOrEmpty(tlrcText))
                    {
                        AttachMatchedExtras(lines, ParseLrcRich(tlrcText, durMs), false);
                    }
                    var rlrcObj = lRoot.ContainsKey("romalrc") ? lRoot["romalrc"] as Dictionary<string, object> : null;
                    string rlrcText = rlrcObj != null ? GetStr(rlrcObj, "lyric") : null;
                    if (!string.IsNullOrEmpty(rlrcText))
                    {
                        AttachMatchedExtras(lines, ParseLrcRich(rlrcText, durMs), true);
                    }

                    list.Add(new LyricSourceData
                    {
                        ProviderKey = "netease-synced",
                        ProviderName = "NetEase Cloud Music",
                        SyncKind = LyricSyncKind.Line,
                        Lines = lines
                    });
                }
            }
            catch { }
            return list;
        }

        private static void AttachMatchedExtras(List<SyncedLyricLine> target, List<SyncedLyricLine> extras, bool isRoman)
        {
            if (target == null || extras == null) return;
            foreach (SyncedLyricLine e in extras)
            {
                if (string.IsNullOrEmpty(e.Text)) continue;
                SyncedLyricLine best = null;
                double bestDiff = 350.0;
                foreach (SyncedLyricLine line in target)
                {
                    double diff = Math.Abs((line.Timestamp - e.Timestamp).TotalMilliseconds);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        best = line;
                    }
                }
                if (best != null)
                {
                    if (isRoman) best.Romanization = e.Text;
                    else best.Translation = e.Text;
                }
            }
        }

        // -----------------------------------------------------------------
        // 5. APPLE-STYLE TTML & ENHANCED LRC PARSERS
        // -----------------------------------------------------------------
        public static List<SyncedLyricLine> ParseTtml(string rawTtml, int songMs, out bool wordSynced, out string language, out List<string> songwriters)
        {
            wordSynced = false;
            language = null;
            songwriters = new List<string>();
            var lines = new List<SyncedLyricLine>();
            if (string.IsNullOrEmpty(rawTtml)) return lines;

            try
            {
                string cleanXml = rawTtml.Replace("\\\"", "\"");
                XDocument doc = XDocument.Parse(cleanXml, LoadOptions.PreserveWhitespace);
                XElement tt = doc.Root;
                if (tt == null || tt.Name.LocalName != "tt") return lines;

                XAttribute langAttr = FindAttr(tt, "lang");
                XElement body = FindChild(tt, "body");
                if (langAttr == null && body != null) langAttr = FindAttr(body, "lang");
                if (langAttr != null) language = langAttr.Value;
                if (body == null) return lines;

                XElement head = FindChild(tt, "head");
                XElement headMeta = head != null ? FindChild(head, "metadata") : null;
                var agentMap = new Dictionary<string, string>();
                if (headMeta != null)
                {
                    int k = 0;
                    foreach (XElement a in headMeta.Elements())
                    {
                        if (a.Name.LocalName != "agent") continue;
                        XAttribute idA = FindAttr(a, "id");
                        if (idA == null) continue;
                        XAttribute typeA = FindAttr(a, "type");
                        string kind = typeA != null ? typeA.Value : "";
                        if (kind == "person" || kind == "character")
                        {
                            k++;
                            agentMap[idA.Value] = "v" + k;
                        }
                        else agentMap[idA.Value] = "v1000";
                    }
                }

                var keyToLines = new Dictionary<string, List<SyncedLyricLine>>();
                foreach (XElement div in body.Elements())
                {
                    if (div.Name.LocalName != "div") continue;
                    foreach (XElement p in div.Elements())
                    {
                        if (p.Name.LocalName != "p") continue;
                        XAttribute beginA = FindAttr(p, "begin");
                        if (beginA == null) continue;
                        int startMs = ParseTtmlTimeMs(beginA.Value);
                        XAttribute endA = FindAttr(p, "end");
                        int endMs = endA != null ? ParseTtmlTimeMs(endA.Value) : startMs;

                        var parts = new List<LyricLinePart>();
                        StringBuilder lineText = new StringBuilder();
                        bool lineWordTimed = false;
                        CollectTtmlParts(p, false, parts, lineText, ref lineWordTimed);
                        if (lineWordTimed) wordSynced = true;

                        string finalTxt = Regex.Replace(lineText.ToString(), @"\s+", " ").Trim();
                        if (string.IsNullOrEmpty(finalTxt) && parts.Count == 0) continue;

                        List<LyricWord> mergedWords = BuildWholeWordsFromParts(parts);

                        string agentVal = null;
                        XAttribute agentA = FindAttr(p, "agent");
                        if (agentA != null)
                        {
                            string mapped;
                            agentVal = agentMap.TryGetValue(agentA.Value, out mapped) ? mapped : agentA.Value;
                        }

                        var sl = new SyncedLyricLine
                        {
                            Timestamp = TimeSpan.FromMilliseconds(startMs),
                            EndTimestamp = TimeSpan.FromMilliseconds(Math.Max(startMs, endMs)),
                            Text = finalTxt,
                            Agent = agentVal,
                            Parts = parts,
                            Words = mergedWords
                        };
                        lines.Add(sl);

                        XAttribute keyA = FindAttr(p, "key");
                        if (keyA != null && !string.IsNullOrEmpty(keyA.Value))
                        {
                            List<SyncedLyricLine> listForKey;
                            if (!keyToLines.TryGetValue(keyA.Value, out listForKey))
                            {
                                listForKey = new List<SyncedLyricLine>();
                                keyToLines[keyA.Value] = listForKey;
                            }
                            listForKey.Add(sl);
                        }
                    }
                }

                // Inline TTML translations & transliterations
                if (headMeta != null)
                {
                    foreach (XElement el in headMeta.Descendants())
                    {
                        if (el.Name.LocalName == "translation")
                        {
                            foreach (XElement item in el.Elements())
                            {
                                XAttribute forA = FindAttr(item, "for") ?? FindAttr(el, "for");
                                if (forA == null) continue;
                                string txt = item.Value != null ? item.Value.Trim() : "";
                                List<SyncedLyricLine> targets;
                                if (!string.IsNullOrEmpty(txt) && keyToLines.TryGetValue(forA.Value, out targets))
                                {
                                    foreach (SyncedLyricLine t in targets) t.Translation = txt;
                                }
                            }
                        }
                        else if (el.Name.LocalName == "transliteration")
                        {
                            foreach (XElement item in el.Elements())
                            {
                                XAttribute forA = FindAttr(item, "for");
                                if (forA == null) continue;
                                string txt = item.Value != null ? item.Value.Trim() : "";
                                List<SyncedLyricLine> targets;
                                if (!string.IsNullOrEmpty(txt) && keyToLines.TryGetValue(forA.Value, out targets))
                                {
                                    foreach (SyncedLyricLine t in targets) t.Romanization = txt;
                                }
                            }
                        }
                        else if (el.Name.LocalName == "songwriter")
                        {
                            string w = el.Value != null ? el.Value.Trim() : "";
                            if (!string.IsNullOrEmpty(w) && !songwriters.Contains(w)) songwriters.Add(w);
                        }
                    }
                }
            }
            catch { }

            return InsertInstrumentals(lines, songMs);
        }

        private static void CollectTtmlParts(XElement elem, bool isBg, List<LyricLinePart> parts, StringBuilder textSb, ref bool wordTimed)
        {
            foreach (XNode node in elem.Nodes())
            {
                if (node is XText)
                {
                    string rawTxt = ((XText)node).Value;
                    if (!string.IsNullOrEmpty(rawTxt))
                    {
                        string collapsed = Regex.Replace(rawTxt, @"\s+", " ");
                        if (!isBg) textSb.Append(collapsed);
                        if (!isBg && parts.Count > 0 && collapsed.Contains(" ") && !parts[parts.Count - 1].Text.EndsWith(" "))
                        {
                            parts[parts.Count - 1].Text += " ";
                        }
                    }
                }
                else if (node is XElement)
                {
                    XElement child = (XElement)node;
                    XAttribute roleA = FindAttr(child, "role");
                    bool childBg = isBg || (roleA != null && roleA.Value == "x-bg");
                    XAttribute beginA = FindAttr(child, "begin");
                    if (child.Name.LocalName == "span" && beginA != null)
                    {
                        int sMs = ParseTtmlTimeMs(beginA.Value);
                        XAttribute endA = FindAttr(child, "end");
                        int eMs = endA != null ? ParseTtmlTimeMs(endA.Value) : sMs + 250;
                        string inner = child.Value ?? "";
                        wordTimed = true;
                        parts.Add(new LyricLinePart
                        {
                            StartMs = sMs,
                            DurationMs = Math.Max(40, eMs - sMs),
                            Text = inner,
                            IsBgVocal = childBg
                        });
                        if (!childBg) textSb.Append(inner);
                    }
                    else
                    {
                        CollectTtmlParts(child, childBg, parts, textSb, ref wordTimed);
                    }
                }
            }
        }

        private static List<LyricWord> BuildWholeWordsFromParts(List<LyricLinePart> parts)
        {
            var words = new List<LyricWord>();
            if (parts == null || parts.Count == 0) return words;

            StringBuilder cur = new StringBuilder();
            int wordStartMs = -1;

            foreach (LyricLinePart pt in parts)
            {
                if (pt.IsBgVocal || string.IsNullOrEmpty(pt.Text)) continue;
                string txt = Regex.Replace(pt.Text, @"\s+", " ");
                if (wordStartMs < 0) wordStartMs = pt.StartMs;

                if (string.IsNullOrWhiteSpace(txt))
                {
                    if (cur.Length > 0)
                    {
                        words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(wordStartMs), Text = cur.ToString().Trim() + " " });
                        cur.Clear();
                        wordStartMs = -1;
                    }
                    continue;
                }

                bool startsSpace = char.IsWhiteSpace(txt[0]);
                bool endsSpace = char.IsWhiteSpace(txt[txt.Length - 1]);
                if (startsSpace && cur.Length > 0)
                {
                    words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(wordStartMs), Text = cur.ToString().Trim() + " " });
                    cur.Clear();
                    wordStartMs = pt.StartMs;
                }

                string trimmed = txt.Trim();
                string[] innerSplit = trimmed.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < innerSplit.Length; i++)
                {
                    if (cur.Length > 0 && i > 0)
                    {
                        words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(wordStartMs), Text = cur.ToString().Trim() + " " });
                        cur.Clear();
                        wordStartMs = pt.StartMs;
                    }
                    cur.Append(innerSplit[i]);
                    if (i < innerSplit.Length - 1)
                    {
                        words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(wordStartMs), Text = cur.ToString().Trim() + " " });
                        cur.Clear();
                        wordStartMs = pt.StartMs;
                    }
                }

                if (endsSpace && cur.Length > 0)
                {
                    words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(wordStartMs), Text = cur.ToString().Trim() + " " });
                    cur.Clear();
                    wordStartMs = -1;
                }
            }

            if (cur.Length > 0)
            {
                words.Add(new LyricWord { Timestamp = TimeSpan.FromMilliseconds(Math.Max(0, wordStartMs)), Text = cur.ToString().Trim() });
            }
            return words;
        }

        private static string NormalizeCompare(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        private static int ParseTtmlTimeMs(string val)
        {
            if (string.IsNullOrEmpty(val)) return 0;
            val = val.Trim();
            if (val.EndsWith("s") && !val.EndsWith("ms"))
            {
                double sec;
                if (double.TryParse(val.Substring(0, val.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out sec))
                    return (int)Math.Round(sec * 1000.0);
            }
            string[] parts = val.Split(':');
            if (parts.Length == 1)
            {
                double s;
                if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s))
                    return (int)Math.Round(s * 1000.0);
            }
            else if (parts.Length == 2)
            {
                double m, s;
                double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out m);
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out s);
                return (int)Math.Round(m * 60000.0 + s * 1000.0);
            }
            else if (parts.Length == 3)
            {
                double h, m, s;
                double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out h);
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out m);
                double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out s);
                return (int)Math.Round(h * 3600000.0 + m * 60000.0 + s * 1000.0);
            }
            return 0;
        }

        public static List<SyncedLyricLine> ParseLrcRich(string rawLrc, int songMs)
        {
            List<SyncedLyricLine> baseLines = LyricsParser.Parse(rawLrc);
            foreach (SyncedLyricLine line in baseLines)
            {
                if (line.Words != null && line.Words.Count > 0)
                {
                    var parts = new List<LyricLinePart>();
                    for (int i = 0; i < line.Words.Count; i++)
                    {
                        int sMs = (int)Math.Round(line.Words[i].Timestamp.TotalMilliseconds);
                        int eMs = (i + 1 < line.Words.Count) ? (int)Math.Round(line.Words[i + 1].Timestamp.TotalMilliseconds) : sMs + 400;
                        parts.Add(new LyricLinePart
                        {
                            StartMs = sMs,
                            DurationMs = Math.Max(60, eMs - sMs),
                            Text = line.Words[i].Text,
                            IsBgVocal = false
                        });
                    }
                    line.Parts = parts;
                }
            }
            return InsertInstrumentals(baseLines, songMs);
        }

        private static List<SyncedLyricLine> InsertInstrumentals(List<SyncedLyricLine> lines, int songMs)
        {
            if (lines == null || lines.Count == 0) return lines ?? new List<SyncedLyricLine>();
            var output = new List<SyncedLyricLine>();

            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].EndTimestamp <= lines[i].Timestamp)
                {
                    TimeSpan until = (i + 1 < lines.Count) ? lines[i + 1].Timestamp : TimeSpan.FromMilliseconds(Math.Max(songMs, lines[i].Timestamp.TotalMilliseconds + 4000));
                    lines[i].EndTimestamp = until > lines[i].Timestamp ? until : lines[i].Timestamp.Add(TimeSpan.FromSeconds(4));
                }
            }

            if (lines[0].Timestamp.TotalMilliseconds > 5200)
            {
                output.Add(new SyncedLyricLine
                {
                    Timestamp = TimeSpan.Zero,
                    EndTimestamp = lines[0].Timestamp,
                    Text = "•••",
                    IsInstrumental = true
                });
            }

            for (int i = 0; i < lines.Count; i++)
            {
                SyncedLyricLine cur = lines[i];
                if (string.IsNullOrEmpty(cur.Text) && !cur.IsInstrumental) continue;
                output.Add(cur);
                if (i + 1 < lines.Count)
                {
                    double gapMs = (lines[i + 1].Timestamp - cur.EndTimestamp).TotalMilliseconds;
                    if (gapMs > 5200)
                    {
                        output.Add(new SyncedLyricLine
                        {
                            Timestamp = cur.EndTimestamp,
                            EndTimestamp = lines[i + 1].Timestamp,
                            Text = "•••",
                            IsInstrumental = true
                        });
                    }
                }
            }
            return output;
        }

        public static string ToLrc(TrackItem track, int shiftMs)
        {
            if (track == null || track.SyncedLyrics == null || track.SyncedLyrics.Count == 0)
            {
                return track != null && track.LyricsLines != null ? string.Join(Environment.NewLine, track.LyricsLines) : string.Empty;
            }
            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrEmpty(track.Title)) sb.AppendLine("[ti:" + track.Title + "]");
            if (!string.IsNullOrEmpty(track.Artist)) sb.AppendLine("[ar:" + track.Artist + "]");
            foreach (SyncedLyricLine line in track.SyncedLyrics)
            {
                if (line.IsInstrumental || string.IsNullOrEmpty(line.Text)) continue;
                TimeSpan ts = line.Timestamp.Add(TimeSpan.FromMilliseconds(shiftMs));
                if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
                int min = (int)ts.TotalMinutes;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "[{0:D2}:{1:D2}.{2:D2}]{3}", min, ts.Seconds, ts.Milliseconds / 10, line.Text));
            }
            return sb.ToString();
        }

        // -----------------------------------------------------------------
        // 6. ROMANIZATION & TRANSLATION (unison.betterlyrics.org + Google gtx)
        // -----------------------------------------------------------------
        public static void PopulateExtrasAsync(TrackItem track, bool needRoman, bool needTrans, string targetLang, Action onComplete)
        {
            if (track == null || track.SyncedLyrics == null || track.SyncedLyrics.Count == 0) return;
            if (!needRoman && !needTrans) return;
            if (string.IsNullOrEmpty(targetLang)) targetLang = "en";

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var distinct = new List<string>();
                    foreach (SyncedLyricLine l in track.SyncedLyrics)
                    {
                        if (l.IsInstrumental || string.IsNullOrEmpty(l.Text)) continue;
                        bool missingRoman = needRoman && string.IsNullOrEmpty(l.Romanization) && ContainsNonLatin(l.Text);
                        bool missingTrans = needTrans && string.IsNullOrEmpty(l.Translation);
                        if ((missingRoman || missingTrans) && !distinct.Contains(l.Text))
                        {
                            distinct.Add(l.Text);
                        }
                    }
                    if (distinct.Count == 0) return;

                    var romanMap = new Dictionary<string, string>();
                    var transMap = new Dictionary<string, string>();
                    string cacheFile = Path.Combine(GetCacheDir("translations"), SafeFileName((track.VideoId ?? track.Id) + "_" + targetLang) + ".json");
                    JavaScriptSerializer ser = new JavaScriptSerializer();

                    if (File.Exists(cacheFile))
                    {
                        try
                        {
                            var cached = ser.DeserializeObject(File.ReadAllText(cacheFile, Encoding.UTF8)) as Dictionary<string, object>;
                            if (cached != null)
                            {
                                LoadDict(cached, "r", romanMap);
                                LoadDict(cached, "t", transMap);
                            }
                        }
                        catch { }
                    }

                    var missingForUnison = new List<string>();
                    foreach (string s in distinct)
                    {
                        bool needR = needRoman && ContainsNonLatin(s) && !romanMap.ContainsKey(s);
                        bool needT = needTrans && !transMap.ContainsKey(s);
                        if (needR || needT) missingForUnison.Add(s);
                    }

                    if (missingForUnison.Count > 0)
                    {
                        bool unisonOk = TryFetchUnisonTranslate(missingForUnison, targetLang, romanMap, transMap);
                        if (!unisonOk)
                        {
                            FallbackGoogleTranslate(missingForUnison, targetLang, needRoman, needTrans, romanMap, transMap);
                        }

                        try
                        {
                            var wrap = new Dictionary<string, object>();
                            wrap["r"] = romanMap;
                            wrap["t"] = transMap;
                            File.WriteAllText(cacheFile, ser.Serialize(wrap), Encoding.UTF8);
                        }
                        catch { }
                    }

                    foreach (SyncedLyricLine l in track.SyncedLyrics)
                    {
                        if (string.IsNullOrEmpty(l.Text)) continue;
                        string r;
                        if (needRoman && string.IsNullOrEmpty(l.Romanization) && romanMap.TryGetValue(l.Text, out r))
                            l.Romanization = r;
                        string t;
                        if (needTrans && string.IsNullOrEmpty(l.Translation) && transMap.TryGetValue(l.Text, out t))
                            l.Translation = t;
                    }
                }
                catch { }
                finally
                {
                    if (onComplete != null) onComplete();
                }
            });
        }

        private static bool TryFetchUnisonTranslate(List<string> lines, string targetLang, Dictionary<string, string> romanMap, Dictionary<string, string> transMap)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                var body = new Dictionary<string, object>();
                body["lines"] = lines.ToArray();
                body["to"] = targetLang;
                byte[] bytes = Encoding.UTF8.GetBytes(ser.Serialize(body));

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(UnisonTranslateUrl);
                req.Method = "POST";
                req.ContentType = "application/json";
                req.ContentLength = bytes.Length;
                req.UserAgent = UserAgent;
                req.Timeout = 8000;
                using (Stream s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var obj = ser.DeserializeObject(sr.ReadToEnd()) as Dictionary<string, object>;
                    object[] arr = obj != null && obj.ContainsKey("lines") ? obj["lines"] as object[] : null;
                    if (arr == null || arr.Length != lines.Count) return false;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var row = arr[i] as Dictionary<string, object>;
                        if (row == null) continue;
                        string orig = lines[i];
                        string ro = GetStr(row, "romanization");
                        string tr = GetStr(row, "translation");
                        if (!string.IsNullOrEmpty(ro) && !string.Equals(ro, orig, StringComparison.OrdinalIgnoreCase))
                            romanMap[orig] = ro.Trim();
                        if (!string.IsNullOrEmpty(tr) && !string.Equals(tr, orig, StringComparison.OrdinalIgnoreCase))
                            transMap[orig] = tr.Trim();
                    }
                    return true;
                }
            }
            catch { return false; }
        }

        private static void FallbackGoogleTranslate(List<string> lines, string targetLang, bool needRoman, bool needTrans, Dictionary<string, string> romanMap, Dictionary<string, string> transMap)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            int count = Math.Min(lines.Count, 30);
            for (int i = 0; i < count; i++)
            {
                string orig = lines[i];
                try
                {
                    string dt = (needRoman && ContainsNonLatin(orig)) ? "t&dt=rm" : "t";
                    string url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" + Uri.EscapeDataString(targetLang) + "&dt=" + dt + "&q=" + Uri.EscapeDataString(orig);
                    string json = HttpGetText(url, 4000, "Mozilla/5.0");
                    if (string.IsNullOrEmpty(json)) continue;
                    object[] root = ser.DeserializeObject(json) as object[];
                    if (root == null || root.Length == 0) continue;
                    object[] segs = root[0] as object[];
                    if (segs == null) continue;

                    StringBuilder transSb = new StringBuilder();
                    StringBuilder romanSb = new StringBuilder();
                    foreach (object so in segs)
                    {
                        object[] tuple = so as object[];
                        if (tuple == null) continue;
                        if (tuple.Length > 0 && tuple[0] != null) transSb.Append(tuple[0].ToString());
                        if (tuple.Length > 3 && tuple[3] != null) romanSb.Append(tuple[3].ToString());
                    }
                    string tr = transSb.ToString().Trim();
                    string ro = romanSb.ToString().Trim();
                    if (needTrans && !string.IsNullOrEmpty(tr) && !string.Equals(tr, orig, StringComparison.OrdinalIgnoreCase))
                        transMap[orig] = tr;
                    if (needRoman && ContainsNonLatin(orig) && !string.IsNullOrEmpty(ro) && !string.Equals(ro, orig, StringComparison.OrdinalIgnoreCase))
                        romanMap[orig] = ro;
                }
                catch { }
            }
        }

        private static bool ContainsNonLatin(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
            {
                if (c > 0x024F && char.IsLetter(c)) return true;
            }
            return false;
        }

        // -----------------------------------------------------------------
        // 7. SPONSORBLOCK SKIP SEGMENTS (sponsor.ajay.app)
        // -----------------------------------------------------------------
        public static List<SponsorSegment> FetchSponsorSegments(string videoId)
        {
            var outList = new List<SponsorSegment>();
            if (string.IsNullOrEmpty(videoId)) return outList;

            lock (CacheLock)
            {
                List<SponsorSegment> cached;
                if (MemSponsorCache.TryGetValue(videoId, out cached))
                    return new List<SponsorSegment>(cached);
            }

            try
            {
                byte[] hashBytes;
                using (SHA256 sha = SHA256.Create())
                {
                    hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(videoId));
                }
                string prefix = string.Format(CultureInfo.InvariantCulture, "{0:x2}{1:x2}", hashBytes[0], hashBytes[1]);
                string cats = Uri.EscapeDataString("[\"music_offtopic\",\"sponsor\",\"selfpromo\",\"interaction\"]");
                string url = string.Format("{0}/{1}?categories={2}&actionType=skip", SponsorBlockApi, prefix, cats);

                string json = HttpGetText(url, 4000, UserAgent);
                if (!string.IsNullOrEmpty(json))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    object[] videos = ser.DeserializeObject(json) as object[];
                    if (videos != null)
                    {
                        foreach (object vo in videos)
                        {
                            var v = vo as Dictionary<string, object>;
                            if (v == null || GetStr(v, "videoID") != videoId) continue;
                            object[] segs = v.ContainsKey("segments") ? v["segments"] as object[] : null;
                            if (segs == null) continue;
                            foreach (object so in segs)
                            {
                                var sObj = so as Dictionary<string, object>;
                                if (sObj == null || GetStr(sObj, "actionType") != "skip") continue;
                                object[] bounds = sObj.ContainsKey("segment") ? sObj["segment"] as object[] : null;
                                if (bounds == null || bounds.Length < 2) continue;
                                double a = Convert.ToDouble(bounds[0], CultureInfo.InvariantCulture);
                                double b = Convert.ToDouble(bounds[1], CultureInfo.InvariantCulture);
                                double vDur = 0;
                                TryReadDouble(sObj, "videoDuration", out vDur);
                                if (b > a + 0.5)
                                    outList.Add(new SponsorSegment { Start = a, End = b, VideoDuration = vDur });
                            }
                        }
                        outList.Sort(delegate(SponsorSegment x, SponsorSegment y) { return x.Start.CompareTo(y.Start); });
                    }
                }
            }
            catch { }

            lock (CacheLock)
            {
                MemSponsorCache[videoId] = new List<SponsorSegment>(outList);
            }
            return outList;
        }

        // -----------------------------------------------------------------
        // 8. DISCORD RICH PRESENCE (IPC Named Pipe \\.\pipe\discord-ipc-0)
        // -----------------------------------------------------------------
        public static void UpdateDiscordPresenceAsync(TrackItem track, bool isPlaying, TimeSpan pos, TimeSpan dur, bool enabled)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!enabled || track == null) return;
                try
                {
                    using (NamedPipeClientStream pipe = new NamedPipeClientStream(".", "discord-ipc-0", PipeDirection.InOut))
                    {
                        pipe.Connect(350);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        var hs = new Dictionary<string, object>();
                        hs["v"] = 1;
                        hs["client_id"] = "1521756469433991299";
                        WriteDiscordFrame(pipe, 0, ser.Serialize(hs));

                        var activity = new Dictionary<string, object>();
                        activity["type"] = 2; // Listening
                        activity["details"] = track.Title ?? "Arctic hood Music";
                        activity["state"] = track.Artist ?? "YouTube Music";
                        if (isPlaying && dur > TimeSpan.Zero)
                        {
                            long nowEpoch = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                            long startTs = nowEpoch - (long)pos.TotalSeconds;
                            long endTs = startTs + (long)dur.TotalSeconds;
                            var ts = new Dictionary<string, object>();
                            ts["start"] = startTs;
                            ts["end"] = endTs;
                            activity["timestamps"] = ts;
                        }
                        var assets = new Dictionary<string, object>();
                        assets["large_image"] = !string.IsNullOrEmpty(track.ArtworkUrl) ? track.ArtworkUrl : "https://grapedjuice.github.io/ytm-rs/icon-192.png";
                        assets["large_text"] = !string.IsNullOrEmpty(track.Album) ? track.Album : "Arctic hood Desktop";
                        activity["assets"] = assets;

                        var args = new Dictionary<string, object>();
                        args["pid"] = System.Diagnostics.Process.GetCurrentProcess().Id;
                        args["activity"] = activity;

                        var frame = new Dictionary<string, object>();
                        frame["cmd"] = "SET_ACTIVITY";
                        frame["args"] = args;
                        frame["nonce"] = Guid.NewGuid().ToString("N");
                        WriteDiscordFrame(pipe, 1, ser.Serialize(frame));
                    }
                }
                catch { }
            });
        }

        private static void WriteDiscordFrame(NamedPipeClientStream pipe, int opcode, string json)
        {
            byte[] data = Encoding.UTF8.GetBytes(json);
            byte[] header = new byte[8];
            Array.Copy(BitConverter.GetBytes(opcode), 0, header, 0, 4);
            Array.Copy(BitConverter.GetBytes(data.Length), 0, header, 4, 4);
            pipe.Write(header, 0, 8);
            pipe.Write(data, 0, data.Length);
            pipe.Flush();
        }

        // -----------------------------------------------------------------
        // 9. OFFLINE DOWNLOADS MANAGER (Music\Downloads + LRC Sidecar)
        // -----------------------------------------------------------------
        public static string GetDownloadsDir(AppSettings settings)
        {
            string dir = settings != null && !string.IsNullOrEmpty(settings.DownloadFolder)
                ? settings.DownloadFolder
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Music", "Downloads");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<TrackItem> LoadDownloadedTracks(AppSettings settings)
        {
            var list = new List<TrackItem>();
            try
            {
                string manifest = Path.Combine(GetDownloadsDir(settings), "downloads.json");
                if (!File.Exists(manifest)) return list;
                JavaScriptSerializer ser = new JavaScriptSerializer();
                var arr = ser.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(manifest, Encoding.UTF8));
                if (arr == null) return list;
                foreach (var d in arr)
                {
                    string title = GetStr(d, "Title");
                    string artist = GetStr(d, "Artist");
                    string id = GetStr(d, "Id");
                    string lrcPath = GetStr(d, "LrcPath");
                    double durS;
                    TryReadDouble(d, "DurationSec", out durS);
                    string audioPath = GetStr(d, "AudioPath");
                    string artPath = GetStr(d, "ArtPath");
                    string remoteArt = GetStr(d, "ArtworkUrl");
                    var t = new TrackItem
                    {
                        Id = id,
                        VideoId = GetStr(d, "VideoId"),
                        Title = title,
                        Artist = artist,
                        Album = GetStr(d, "Album"),
                        ArtworkUrl = (!string.IsNullOrEmpty(artPath) && File.Exists(artPath)) ? artPath : remoteArt,
                        FilePath = audioPath,
                        Duration = TimeSpan.FromSeconds(durS),
                        Quality = "Offline · .m4a + LRC",
                        ShortRate = "Offline",
                        SourceName = "Downloaded",
                        IsDownloaded = true,
                        ArtKey = "local_audio"
                    };
                    if (!string.IsNullOrEmpty(lrcPath) && File.Exists(lrcPath))
                    {
                        List<SyncedLyricLine> parsed = ParseLrcRich(File.ReadAllText(lrcPath, Encoding.UTF8), (int)(durS * 1000));
                        if (parsed.Count > 0)
                        {
                            t.SyncedLyrics = parsed;
                            t.LyricsLoaded = true;
                            t.LyricsSource = "Offline LRC";
                        }
                    }
                    list.Add(t);
                }
            }
            catch { }
            return list;
        }

        public static void DeleteDownloadedTrack(TrackItem track, AppSettings settings)
        {
            if (track == null) return;
            try
            {
                string dir = GetDownloadsDir(settings);
                string manifestPath = Path.Combine(dir, "downloads.json");
                if (!File.Exists(manifestPath)) return;
                JavaScriptSerializer ser = new JavaScriptSerializer();
                var items = ser.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                if (items == null) return;
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (GetStr(items[i], "Id") == track.Id || (!string.IsNullOrEmpty(track.VideoId) && GetStr(items[i], "VideoId") == track.VideoId))
                    {
                        string ap = GetStr(items[i], "AudioPath");
                        string lp = GetStr(items[i], "LrcPath");
                        string ip = GetStr(items[i], "ArtPath");
                        try { if (!string.IsNullOrEmpty(ap) && File.Exists(ap)) File.Delete(ap); } catch { }
                        try { if (!string.IsNullOrEmpty(lp) && File.Exists(lp)) File.Delete(lp); } catch { }
                        try { if (!string.IsNullOrEmpty(ip) && File.Exists(ip)) File.Delete(ip); } catch { }
                        items.RemoveAt(i);
                    }
                }
                File.WriteAllText(manifestPath, ser.Serialize(items), Encoding.UTF8);
                track.IsDownloaded = false;
            }
            catch { }
        }

        private static bool DownloadBinaryFile(string url, string destPath, string userAgent)
        {
            if (string.IsNullOrEmpty(url)) return false;
            string tmp = destPath + ".part";
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 35000;
                req.ReadWriteTimeout = 35000;
                req.UserAgent = userAgent;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream src = resp.GetResponseStream())
                {
                    if (src == null) return false;
                    using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[65536];
                        int read;
                        while ((read = src.Read(buf, 0, buf.Length)) > 0)
                        {
                            fs.Write(buf, 0, read);
                        }
                    }
                }
                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(tmp, destPath);
                return File.Exists(destPath) && new FileInfo(destPath).Length > 4096;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }

        public static void SaveTrackOfflineAsync(TrackItem track, AppSettings settings, int shiftMs, Action<bool, string> onDone)
        {
            if (track == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string dir = GetDownloadsDir(settings);
                    string baseName = SafeFileName((track.Artist ?? "Artist") + " - " + (track.Title ?? "Track"));

                    // 1. Ensure lyrics exist before generating offline LRC
                    if ((track.SyncedLyrics == null || track.SyncedLyrics.Count == 0) && !string.IsNullOrEmpty(track.VideoId))
                    {
                        try
                        {
                            YtMusicClient.FetchLyricsFromYtm(track, settings != null ? settings.RegionCode : "ZZ", settings != null ? settings.LanguageCode : "en");
                            List<LyricSourceData> srcs = FetchAllSources(track, settings == null || settings.NetEaseLyricsEnabled, false);
                            if (srcs != null && srcs.Count > 0)
                            {
                                track.LyricsSources = srcs;
                                track.LyricsMultiSourceLoaded = true;
                                ApplyPreferredSource(track, settings ?? new AppSettings());
                            }
                        }
                        catch { }
                    }

                    string lrcPath = Path.Combine(dir, baseName + ".lrc");
                    string lrcText = ToLrc(track, shiftMs);
                    if (!string.IsNullOrEmpty(lrcText)) File.WriteAllText(lrcPath, lrcText, Encoding.UTF8);

                    // 2. Save Audio locally (.m4a from YouTube stream OR copy local file)
                    string audioPath = track.FilePath;
                    if (!string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
                    {
                        string ext = Path.GetExtension(track.FilePath);
                        string dest = Path.Combine(dir, baseName + ext);
                        if (!File.Exists(dest)) File.Copy(track.FilePath, dest, false);
                        audioPath = dest;
                    }
                    else if (!string.IsNullOrEmpty(track.VideoId))
                    {
                        string destM4a = Path.Combine(dir, baseName + ".m4a");
                        if (!File.Exists(destM4a))
                        {
                            string streamUrl = YtMusicClient.ResolveAudioStreamUrl(track.VideoId);
                            if (DownloadBinaryFile(streamUrl, destM4a, "com.google.ios.youtube/20.03.02 (iPhone16,2; U; CPU iOS 18_2 like Mac OS X;)"))
                            {
                                audioPath = destM4a;
                            }
                        }
                        else
                        {
                            audioPath = destM4a;
                        }
                    }

                    // 3. Cache album artwork locally for offline cover display
                    string artPath = Path.Combine(dir, baseName + ".jpg");
                    if (!string.IsNullOrEmpty(track.ArtworkUrl) && !File.Exists(artPath))
                    {
                        if (File.Exists(track.ArtworkUrl))
                        {
                            try { File.Copy(track.ArtworkUrl, artPath, true); } catch { }
                        }
                        else
                        {
                            DownloadBinaryFile(track.ArtworkUrl, artPath, UserAgent);
                        }
                    }

                    string manifestPath = Path.Combine(dir, "downloads.json");
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    var items = new List<Dictionary<string, object>>();
                    if (File.Exists(manifestPath))
                    {
                        try
                        {
                            var prev = ser.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(manifestPath, Encoding.UTF8));
                            if (prev != null) items.AddRange(prev);
                        }
                        catch { }
                    }
                    items.RemoveAll(delegate(Dictionary<string, object> x)
                    {
                        return GetStr(x, "Id") == track.Id || (!string.IsNullOrEmpty(track.VideoId) && GetStr(x, "VideoId") == track.VideoId);
                    });
                    var rec = new Dictionary<string, object>();
                    rec["Id"] = track.Id ?? Guid.NewGuid().ToString("N");
                    rec["VideoId"] = track.VideoId ?? "";
                    rec["Title"] = track.Title ?? "";
                    rec["Artist"] = track.Artist ?? "";
                    rec["Album"] = track.Album ?? "";
                    rec["ArtworkUrl"] = track.ArtworkUrl ?? "";
                    rec["ArtPath"] = File.Exists(artPath) ? artPath : "";
                    rec["AudioPath"] = audioPath ?? "";
                    rec["LrcPath"] = File.Exists(lrcPath) ? lrcPath : "";
                    rec["DurationSec"] = track.Duration.TotalSeconds;
                    items.Add(rec);
                    File.WriteAllText(manifestPath, ser.Serialize(items), Encoding.UTF8);
                    track.IsDownloaded = true;
                    if (!string.IsNullOrEmpty(audioPath) && File.Exists(audioPath)) track.FilePath = audioPath;

                    bool hasAudio = !string.IsNullOrEmpty(audioPath) && File.Exists(audioPath);
                    bool hasLrc = File.Exists(lrcPath);
                    if (onDone != null)
                    {
                        onDone(hasAudio || hasLrc,
                            hasAudio
                                ? string.Format("Downloaded offline ({0}) + {1}", Path.GetFileName(audioPath), hasLrc ? "Synced LRC" : "Metadata")
                                : "Saved synced LRC lyrics (stream audio unavailable for download)");
                    }
                }
                catch (Exception ex)
                {
                    if (onDone != null) onDone(false, ex.Message);
                }
            });
        }

        // -----------------------------------------------------------------
        // HELPERS
        // -----------------------------------------------------------------
        private static string CleanTitle(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = Regex.Replace(s, @"\s*[\(\[]?(official\s+(music\s+)?video|lyric\s+video|audio|hd|4k|visualizer)[\)\]]?\s*", "", RegexOptions.IgnoreCase);
            return t.Trim();
        }

        private static string CleanArtist(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int idx = s.IndexOf(" • ", StringComparison.Ordinal);
            if (idx > 0) s = s.Substring(0, idx);
            int comma = s.IndexOf(',');
            if (comma > 0) s = s.Substring(0, comma);
            return s.Trim();
        }

        private static string HttpGetText(string url, int timeoutMs, string ua, string referer = null)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = ua ?? UserAgent;
            if (!string.IsNullOrEmpty(referer)) req.Referer = referer;
            req.Timeout = req.ReadWriteTimeout = timeoutMs;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                if (resp.StatusCode != HttpStatusCode.OK) return null;
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        private static XElement FindChild(XElement parent, string localName)
        {
            if (parent == null) return null;
            foreach (XElement e in parent.Elements())
            {
                if (e.Name.LocalName == localName) return e;
            }
            return null;
        }

        private static XAttribute FindAttr(XElement el, string localName)
        {
            if (el == null) return null;
            foreach (XAttribute a in el.Attributes())
            {
                if (a.Name.LocalName == localName) return a;
            }
            return null;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v.ToString();
            return null;
        }

        private static bool TryReadDouble(Dictionary<string, object> d, string key, out double val)
        {
            val = 0;
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return false;
            return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        private static void LoadDict(Dictionary<string, object> parent, string key, Dictionary<string, string> target)
        {
            object obj;
            if (parent != null && parent.TryGetValue(key, out obj) && obj is Dictionary<string, object>)
            {
                foreach (var kv in (Dictionary<string, object>)obj)
                {
                    if (kv.Value != null) target[kv.Key] = kv.Value.ToString();
                }
            }
        }
    }
}
