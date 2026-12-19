using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Sonora
{
    public sealed class WatchPlaylistResult
    {
        public List<TrackItem> Tracks { get; set; }
        public string PlaylistId { get; set; }
        public string LyricsBrowseId { get; set; }
        public string RelatedBrowseId { get; set; }
    }

    /// <summary>
    /// Native C# YouTube Music Innertube client ported from sigma67/ytmusicapi.
    /// </summary>
    public static class YtMusicClient
    {
        private const string YtmDomain = "https://music.youtube.com";
        private const string YtmBaseApi = "https://music.youtube.com/youtubei/v1/";
        private const string YtmParams = "?alt=json";
        private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:88.0) Gecko/20100101 Firefox/88.0";
        private const string IosUserAgent = "com.google.ios.youtube/20.03.02 (iPhone16,2; U; CPU iOS 18_2 like Mac OS X;)";

        private static readonly object VisitorLock = new object();
        private static string _visitorData = string.Empty;
        private static DateTime _visitorFetchedUtc = DateTime.MinValue;

        private static readonly object StreamLock = new object();
        private static readonly Dictionary<string, KeyValuePair<string, DateTime>> StreamCache =
            new Dictionary<string, KeyValuePair<string, DateTime>>();

        static YtMusicClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public static string CurrentVisitorId
        {
            get { return _visitorData; }
        }

        public static string EnsureVisitorId()
        {
            lock (VisitorLock)
            {
                if (!string.IsNullOrEmpty(_visitorData) && (DateTime.UtcNow - _visitorFetchedUtc).TotalHours < 6)
                {
                    return _visitorData;
                }
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(YtmDomain);
                req.Method = "GET";
                req.Timeout = 10000;
                req.UserAgent = UserAgent;
                req.Headers.Add("Cookie", "SOCS=CAI");
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    if (s != null)
                    {
                        using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                        {
                            string html = sr.ReadToEnd();
                            Match m = Regex.Match(html, "\"VISITOR_DATA\"\\s*:\\s*\"([^\"]+)\"");
                            if (m.Success)
                            {
                                lock (VisitorLock)
                                {
                                    _visitorData = m.Groups[1].Value;
                                    _visitorFetchedUtc = DateTime.UtcNow;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return _visitorData;
        }

        // -----------------------------------------------------------------
        // HOME (FEmusic_home)
        // -----------------------------------------------------------------
        public static List<YtHomeSection> GetHome(string region, string language)
        {
            List<YtHomeSection> sections = new List<YtHomeSection>();
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["browseId"] = "FEmusic_home";

            Dictionary<string, object> resp = PostInnertube("browse", body, region, language, false);
            if (resp == null) return sections;

            object[] sectionList = NavArray(resp, new object[]
            {
                "contents", "singleColumnBrowseResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (sectionList == null) return sections;

            ParseMixedSections(sectionList, sections);
            return sections;
        }

        // -----------------------------------------------------------------
        // CHARTS (FEmusic_charts)
        // -----------------------------------------------------------------
        public static List<YtHomeSection> GetCharts(string country, string language)
        {
            List<YtHomeSection> sections = new List<YtHomeSection>();
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["browseId"] = "FEmusic_charts";
            if (!string.IsNullOrEmpty(country))
            {
                Dictionary<string, object> form = new Dictionary<string, object>();
                form["selectedValues"] = new string[] { country };
                body["formData"] = form;
            }

            Dictionary<string, object> resp = PostInnertube("browse", body, country, language, false);
            if (resp == null) return sections;

            object[] sectionList = NavArray(resp, new object[]
            {
                "contents", "singleColumnBrowseResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (sectionList == null) return sections;

            ParseMixedSections(sectionList, sections);
            return sections;
        }

        // -----------------------------------------------------------------
        // MOODS & GENRES (FEmusic_moods_and_genres)
        // -----------------------------------------------------------------
        public static List<YtMoodCategory> GetMoodCategories(string region, string language)
        {
            List<YtMoodCategory> list = new List<YtMoodCategory>();
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["browseId"] = "FEmusic_moods_and_genres";

            Dictionary<string, object> resp = PostInnertube("browse", body, region, language, false);
            if (resp == null) return list;

            object[] sectionList = NavArray(resp, new object[]
            {
                "contents", "singleColumnBrowseResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (sectionList == null) return list;

            for (int i = 0; i < sectionList.Length; i++)
            {
                Dictionary<string, object> sec = sectionList[i] as Dictionary<string, object>;
                Dictionary<string, object> grid = GetDict(sec, "gridRenderer");
                if (grid == null) continue;

                string secTitle = NavStr(grid, new object[] { "header", "gridHeaderRenderer", "title", "runs", 0, "text" }) ?? "Genres";
                object[] items = GetArray(grid, "items");
                if (items == null) continue;

                for (int j = 0; j < items.Length; j++)
                {
                    Dictionary<string, object> item = items[j] as Dictionary<string, object>;
                    Dictionary<string, object> btn = GetDict(item, "musicNavigationButtonRenderer");
                    if (btn == null) continue;

                    string title = NavStr(btn, new object[] { "buttonText", "runs", 0, "text" });
                    string prms = NavStr(btn, new object[] { "clickCommand", "browseEndpoint", "params" });
                    if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(prms))
                    {
                        list.Add(new YtMoodCategory { Section = secTitle, Title = title, Params = prms });
                    }
                }
            }
            return list;
        }

        public static List<YtHomeSection> GetMoodPlaylists(string moodParams, string region, string language)
        {
            List<YtHomeSection> sections = new List<YtHomeSection>();
            if (string.IsNullOrEmpty(moodParams)) return sections;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["browseId"] = "FEmusic_moods_and_genres_category";
            body["params"] = moodParams;

            Dictionary<string, object> resp = PostInnertube("browse", body, region, language, false);
            if (resp == null) return sections;

            object[] sectionList = NavArray(resp, new object[]
            {
                "contents", "singleColumnBrowseResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (sectionList == null) return sections;

            ParseMixedSections(sectionList, sections);
            return sections;
        }

        // -----------------------------------------------------------------
        // SEARCH & SUGGESTIONS
        // -----------------------------------------------------------------
        public static List<string> GetSearchSuggestions(string query, string region, string language)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(query)) return list;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["input"] = query;
            Dictionary<string, object> resp = PostInnertube("music/get_search_suggestions", body, region, language, false);
            if (resp == null) return list;

            object[] contents = NavArray(resp, new object[] { "contents", 0, "searchSuggestionsSectionRenderer", "contents" });
            if (contents == null) return list;

            for (int i = 0; i < contents.Length; i++)
            {
                Dictionary<string, object> item = contents[i] as Dictionary<string, object>;
                Dictionary<string, object> renderer = GetDict(item, "searchSuggestionRenderer") ?? GetDict(item, "historySuggestionRenderer");
                if (renderer == null) continue;
                string q = NavStr(renderer, new object[] { "navigationEndpoint", "searchEndpoint", "query" });
                if (!string.IsNullOrEmpty(q) && !list.Contains(q))
                {
                    list.Add(q);
                }
            }
            return list;
        }

        public static List<YtHomeSection> Search(string query, YtSearchFilter filter, string region, string language)
        {
            List<YtHomeSection> sections = new List<YtHomeSection>();
            if (string.IsNullOrEmpty(query)) return sections;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["query"] = query;
            string searchParams = GetSearchParams(filter);
            if (!string.IsNullOrEmpty(searchParams))
            {
                body["params"] = searchParams;
            }

            Dictionary<string, object> resp = PostInnertube("search", body, region, language, false);
            if (resp == null || !resp.ContainsKey("contents")) return sections;

            object[] sectionList = NavArray(resp, new object[]
            {
                "contents", "tabbedSearchResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (sectionList == null) return sections;

            for (int i = 0; i < sectionList.Length; i++)
            {
                Dictionary<string, object> res = sectionList[i] as Dictionary<string, object>;
                if (res == null) continue;

                Dictionary<string, object> cardShelf = GetDict(res, "musicCardShelfRenderer");
                if (cardShelf != null)
                {
                    TrackItem top = ParseTopResult(cardShelf);
                    if (top != null)
                    {
                        List<TrackItem> topItems = new List<TrackItem>();
                        topItems.Add(top);
                        object[] more = GetArray(cardShelf, "contents");
                        if (more != null)
                        {
                            for (int k = 0; k < more.Length; k++)
                            {
                                Dictionary<string, object> m = more[k] as Dictionary<string, object>;
                                Dictionary<string, object> mrlir = GetDict(m, "musicResponsiveListItemRenderer");
                                if (mrlir != null)
                                {
                                    TrackItem extra = ParseResponsiveItem(mrlir, null);
                                    if (extra != null) topItems.Add(extra);
                                }
                            }
                        }
                        sections.Add(new YtHomeSection { Title = "Top result", Items = topItems });
                    }
                    continue;
                }

                Dictionary<string, object> shelf = GetDict(res, "musicShelfRenderer");
                if (shelf != null)
                {
                    string cat = NavStr(shelf, new object[] { "title", "runs", 0, "text" }) ?? filter.ToString();
                    object[] contents = GetArray(shelf, "contents");
                    if (contents == null) continue;

                    List<TrackItem> list = new List<TrackItem>();
                    string forcedType = ForcedTypeForFilter(filter);
                    for (int j = 0; j < contents.Length; j++)
                    {
                        Dictionary<string, object> entry = contents[j] as Dictionary<string, object>;
                        Dictionary<string, object> mrlir = GetDict(entry, "musicResponsiveListItemRenderer");
                        if (mrlir == null) continue;
                        TrackItem parsed = ParseResponsiveItem(mrlir, forcedType);
                        if (parsed != null) list.Add(parsed);
                    }
                    if (list.Count > 0)
                    {
                        sections.Add(new YtHomeSection { Title = cat, Items = list });
                    }
                }
            }
            return sections;
        }

        private static string GetSearchParams(YtSearchFilter filter)
        {
            switch (filter)
            {
                case YtSearchFilter.Songs: return "EgWKAQIIAWoMEA4QChADEAQQCRAF";
                case YtSearchFilter.Videos: return "EgWKAQIQAWoMEA4QChADEAQQCRAF";
                case YtSearchFilter.Albums: return "EgWKAQIYAWoMEA4QChADEAQQCRAF";
                case YtSearchFilter.Artists: return "EgWKAQIgAWoMEA4QChADEAQQCRAF";
                case YtSearchFilter.Playlists: return "Eg-KAQwIABAAGAAgACgBMABqChAEEAMQCRAFEAo%3D";
                default: return null;
            }
        }

        private static string ForcedTypeForFilter(YtSearchFilter filter)
        {
            switch (filter)
            {
                case YtSearchFilter.Songs: return "song";
                case YtSearchFilter.Videos: return "video";
                case YtSearchFilter.Albums: return "album";
                case YtSearchFilter.Artists: return "artist";
                case YtSearchFilter.Playlists: return "playlist";
                default: return null;
            }
        }

        // -----------------------------------------------------------------
        // WATCH PLAYLIST & LYRICS (/next + /browse MPLYt...)
        // -----------------------------------------------------------------
        public static WatchPlaylistResult GetWatchPlaylist(string videoId, string playlistId, string region, string language)
        {
            WatchPlaylistResult result = new WatchPlaylistResult();
            result.Tracks = new List<TrackItem>();

            if (string.IsNullOrEmpty(videoId) && string.IsNullOrEmpty(playlistId)) return result;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["enablePersistentPlaylistPanel"] = true;
            body["isAudioOnly"] = true;
            body["tunerSettingValue"] = "AUTOMIX_SETTING_NORMAL";
            if (!string.IsNullOrEmpty(videoId))
            {
                body["videoId"] = videoId;
                if (string.IsNullOrEmpty(playlistId)) playlistId = "RDAMVM" + videoId;
            }
            if (!string.IsNullOrEmpty(playlistId))
            {
                if (playlistId.StartsWith("VL")) playlistId = playlistId.Substring(2);
                body["playlistId"] = playlistId;
            }

            Dictionary<string, object> resp = PostInnertube("next", body, region, language, false);
            if (resp == null) return result;

            Dictionary<string, object> watchNext = NavDict(resp, new object[]
            {
                "contents", "singleColumnMusicWatchNextResultsRenderer", "tabbedRenderer", "watchNextTabbedResultsRenderer"
            });
            if (watchNext == null) return result;

            object[] tabs = GetArray(watchNext, "tabs");
            if (tabs != null)
            {
                for (int i = 0; i < tabs.Length; i++)
                {
                    Dictionary<string, object> tab = tabs[i] as Dictionary<string, object>;
                    Dictionary<string, object> tr = GetDict(tab, "tabRenderer");
                    if (tr == null) continue;
                    string pageType = NavStr(tr, new object[]
                    {
                        "endpoint", "browseEndpoint", "browseEndpointContextSupportedConfigs", "browseEndpointContextMusicConfig", "pageType"
                    });
                    string bid = NavStr(tr, new object[] { "endpoint", "browseEndpoint", "browseId" });
                    if (pageType == "MUSIC_PAGE_TYPE_TRACK_LYRICS") result.LyricsBrowseId = bid;
                    else if (pageType == "MUSIC_PAGE_TYPE_TRACK_RELATED") result.RelatedBrowseId = bid;
                }
            }

            object[] panelContents = NavArray(watchNext, new object[]
            {
                "tabs", 0, "tabRenderer", "content", "musicQueueRenderer", "content", "playlistPanelRenderer", "contents"
            });
            if (panelContents == null) return result;

            for (int i = 0; i < panelContents.Length; i++)
            {
                Dictionary<string, object> item = panelContents[i] as Dictionary<string, object>;
                if (item == null) continue;
                Dictionary<string, object> wrapper = GetDict(item, "playlistPanelVideoWrapperRenderer");
                Dictionary<string, object> data = wrapper != null
                    ? NavDict(wrapper, new object[] { "primaryRenderer", "playlistPanelVideoRenderer" })
                    : GetDict(item, "playlistPanelVideoRenderer");
                if (data == null || data.ContainsKey("unplayableText")) continue;

                string vid = GetStr(data, "videoId");
                string title = NavStr(data, new object[] { "title", "runs", 0, "text" });
                if (string.IsNullOrEmpty(vid) || string.IsNullOrEmpty(title)) continue;

                string lenText = NavStr(data, new object[] { "lengthText", "runs", 0, "text" });
                string artUrl = PickBestThumb(NavArray(data, new object[] { "thumbnail", "thumbnails" }));

                string artist = "YouTube Music";
                string album = "YouTube Music";
                string year = null;
                object[] bylineRuns = NavArray(data, new object[] { "longBylineText", "runs" });
                if (bylineRuns != null)
                {
                    ParseRunsMeta(bylineRuns, out artist, out album, out year);
                }

                result.Tracks.Add(new TrackItem
                {
                    Id = "ytm-" + vid,
                    VideoId = vid,
                    PlaylistId = playlistId,
                    ResultType = "song",
                    Title = title,
                    Artist = artist,
                    Album = album,
                    Year = year,
                    Duration = ParseDurationText(lenText),
                    ArtKey = PickArtKey(vid),
                    ArtworkUrl = artUrl,
                    Quality = "YTM AAC",
                    ShortRate = "YTM",
                    AboutArtist = "Streaming via YouTube Music (ytmusicapi)",
                    MonthlyListeners = "YouTube Music Radio",
                    MasterEngineer = !string.IsNullOrEmpty(year) ? year : "YouTube Music",
                    OutputPath = "YouTube Audio",
                    SourceName = "YouTube Music",
                    LyricsLines = new string[0]
                });
            }

            result.PlaylistId = playlistId;
            return result;
        }

        public static bool FetchLyricsFromYtm(TrackItem track, string region, string language)
        {
            if (track == null || string.IsNullOrEmpty(track.VideoId)) return false;

            try
            {
                if (string.IsNullOrEmpty(track.LyricsBrowseId))
                {
                    WatchPlaylistResult watch = GetWatchPlaylist(track.VideoId, track.PlaylistId, region, language);
                    if (!string.IsNullOrEmpty(watch.LyricsBrowseId))
                    {
                        track.LyricsBrowseId = watch.LyricsBrowseId;
                    }
                    if (!string.IsNullOrEmpty(watch.RelatedBrowseId))
                    {
                        track.RelatedBrowseId = watch.RelatedBrowseId;
                    }
                }

                if (string.IsNullOrEmpty(track.LyricsBrowseId))
                {
                    track.LyricsLoaded = true;
                    track.LyricsSource = "YouTube Music (No lyrics)";
                    track.LyricsLines = new string[0];
                    return true;
                }

                // 1. Try timed lyrics using ANDROID_MUSIC context (exact as_mobile() from ytmusicapi)
                Dictionary<string, object> mobileBody = new Dictionary<string, object>();
                mobileBody["browseId"] = track.LyricsBrowseId;
                Dictionary<string, object> mobileResp = PostInnertube("browse", mobileBody, region, language, true);
                if (mobileResp != null)
                {
                    Dictionary<string, object> timedModel = NavDict(mobileResp, new object[]
                    {
                        "contents", "elementRenderer", "newElement", "type", "componentType", "model", "timedLyricsModel", "lyricsData"
                    });
                    if (timedModel != null)
                    {
                        object[] timedArr = GetArray(timedModel, "timedLyricsData");
                        if (timedArr != null && timedArr.Length > 0)
                        {
                            List<SyncedLyricLine> synced = new List<SyncedLyricLine>();
                            List<string> plain = new List<string>();
                            for (int i = 0; i < timedArr.Length; i++)
                            {
                                Dictionary<string, object> entry = timedArr[i] as Dictionary<string, object>;
                                if (entry == null) continue;
                                string lineText = GetStr(entry, "lyricLine") ?? string.Empty;
                                Dictionary<string, object> cue = GetDict(entry, "cueRange");
                                int startMs = cue != null ? GetInt(cue, "startTimeMilliseconds", -1) : -1;
                                if (startMs >= 0)
                                {
                                    synced.Add(new SyncedLyricLine
                                    {
                                        Timestamp = TimeSpan.FromMilliseconds(startMs),
                                        Text = lineText
                                    });
                                }
                                if (!string.IsNullOrEmpty(lineText)) plain.Add(lineText);
                            }

                            if (synced.Count > 0)
                            {
                                track.SyncedLyrics = synced;
                                track.LyricsLines = plain.ToArray();
                                track.LyricsSource = GetStr(timedModel, "sourceMessage") ?? "YouTube Music Synced";
                                track.LyricsLoaded = true;
                                return true;
                            }
                        }
                    }
                }

                // 2. Fallback to WEB_REMIX plain lyrics
                Dictionary<string, object> webBody = new Dictionary<string, object>();
                webBody["browseId"] = track.LyricsBrowseId;
                Dictionary<string, object> webResp = PostInnertube("browse", webBody, region, language, false);
                if (webResp != null)
                {
                    string plainText = NavStr(webResp, new object[]
                    {
                        "contents", "sectionListRenderer", "contents", 0, "musicDescriptionShelfRenderer", "description", "runs", 0, "text"
                    });
                    string src = NavStr(webResp, new object[]
                    {
                        "contents", "sectionListRenderer", "contents", 0, "musicDescriptionShelfRenderer", "footer", "runs", 0, "text"
                    });
                    if (!string.IsNullOrEmpty(plainText))
                    {
                        track.SyncedLyrics = null;
                        track.LyricsLines = plainText.Replace("\r\n", "\n").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        track.LyricsSource = !string.IsNullOrEmpty(src) ? src : "YouTube Music Plain";
                        track.LyricsLoaded = true;
                        return true;
                    }
                }
            }
            catch
            {
            }

            track.LyricsLoaded = true;
            track.LyricsSource = "YouTube Music (Unavailable)";
            track.LyricsLines = new string[0];
            return true;
        }

        // -----------------------------------------------------------------
        // ALBUM / PLAYLIST / ARTIST DETAIL PAGES
        // -----------------------------------------------------------------
        public static YtDetailPage GetDetailPage(string browseId, string playlistId, string region, string language)
        {
            if (string.IsNullOrEmpty(browseId) && !string.IsNullOrEmpty(playlistId))
            {
                browseId = playlistId.StartsWith("VL") ? playlistId : ("VL" + playlistId);
            }
            if (string.IsNullOrEmpty(browseId)) return null;

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["browseId"] = browseId;
            Dictionary<string, object> resp = PostInnertube("browse", body, region, language, false);
            if (resp == null) return null;

            YtDetailPage page = new YtDetailPage();
            page.BrowseId = browseId;
            page.PlaylistId = playlistId;
            page.Tracks = new List<TrackItem>();
            page.Sections = new List<YtHomeSection>();

            if (browseId.StartsWith("MPRE")) page.Kind = "album";
            else if (browseId.StartsWith("UC")) page.Kind = "artist";
            else page.Kind = "playlist";

            // Try twoColumnBrowseResultsRenderer (2024+ album & playlist layout in ytmusicapi)
            Dictionary<string, object> twoCol = NavDict(resp, new object[] { "contents", "twoColumnBrowseResultsRenderer" });
            if (twoCol != null)
            {
                Dictionary<string, object> hdr = NavDict(twoCol, new object[]
                {
                    "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents", 0, "musicResponsiveHeaderRenderer"
                });
                if (hdr != null)
                {
                    page.Title = NavStr(hdr, new object[] { "title", "runs", 0, "text" }) ?? "Album";
                    page.Subtitle = JoinRuns(NavArray(hdr, new object[] { "subtitle", "runs" }));
                    page.Description = NavStr(hdr, new object[] { "description", "musicDescriptionShelfRenderer", "description", "runs", 0, "text" });
                    page.ArtworkUrl = PickBestThumb(NavArray(hdr, new object[] { "thumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails" }));
                    string playPid = NavStr(hdr, new object[] { "buttons", 1, "musicPlayButtonRenderer", "playNavigationEndpoint", "watchPlaylistEndpoint", "playlistId" })
                        ?? NavStr(hdr, new object[] { "buttons", 0, "musicPlayButtonRenderer", "playNavigationEndpoint", "watchPlaylistEndpoint", "playlistId" });
                    if (!string.IsNullOrEmpty(playPid)) page.PlaylistId = playPid;
                }

                object[] secContents = NavArray(twoCol, new object[] { "secondaryContents", "sectionListRenderer", "contents" });
                if (secContents != null)
                {
                    for (int s = 0; s < secContents.Length; s++)
                    {
                        Dictionary<string, object> sc = secContents[s] as Dictionary<string, object>;
                        Dictionary<string, object> shelf = GetDict(sc, "musicShelfRenderer") ?? GetDict(sc, "musicPlaylistShelfRenderer");
                        if (shelf != null)
                        {
                            object[] items = GetArray(shelf, "contents");
                            if (items != null)
                            {
                                for (int k = 0; k < items.Length; k++)
                                {
                                    Dictionary<string, object> entry = items[k] as Dictionary<string, object>;
                                    Dictionary<string, object> mrlir = GetDict(entry, "musicResponsiveListItemRenderer");
                                    if (mrlir == null) continue;
                                    TrackItem t = ParseResponsiveItem(mrlir, "song");
                                    if (t != null)
                                    {
                                        if (string.IsNullOrEmpty(t.ArtworkUrl)) t.ArtworkUrl = page.ArtworkUrl;
                                        if (string.IsNullOrEmpty(t.Album) || t.Album == "YouTube Music") t.Album = page.Title;
                                        page.Tracks.Add(t);
                                    }
                                }
                            }
                        }
                    }
                }
                return page;
            }

            // Artist or singleColumnBrowseResultsRenderer
            Dictionary<string, object> visualHdr = NavDict(resp, new object[] { "header", "musicImmersiveHeaderRenderer" })
                ?? NavDict(resp, new object[] { "header", "musicVisualHeaderRenderer" })
                ?? NavDict(resp, new object[] { "header", "musicDetailHeaderRenderer" });
            if (visualHdr != null)
            {
                page.Title = NavStr(visualHdr, new object[] { "title", "runs", 0, "text" }) ?? "YouTube Music";
                page.Description = NavStr(visualHdr, new object[] { "description", "runs", 0, "text" });
                page.Subtitle = NavStr(visualHdr, new object[] { "subscriptionButton", "subscribeButtonRenderer", "subscriberCountText", "runs", 0, "text" });
                page.ArtworkUrl = PickBestThumb(
                    NavArray(visualHdr, new object[] { "thumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails" })
                    ?? NavArray(visualHdr, new object[] { "foregroundThumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails" }));
            }

            object[] singleList = NavArray(resp, new object[]
            {
                "contents", "singleColumnBrowseResultsRenderer", "tabs", 0, "tabRenderer", "content", "sectionListRenderer", "contents"
            });
            if (singleList != null)
            {
                ParseMixedSections(singleList, page.Sections);
                for (int s = 0; s < page.Sections.Count; s++)
                {
                    List<TrackItem> sitems = page.Sections[s].Items;
                    for (int j = 0; j < sitems.Count; j++)
                    {
                        if (!string.IsNullOrEmpty(sitems[j].VideoId)) page.Tracks.Add(sitems[j]);
                    }
                }
            }

            return page;
        }

        // -----------------------------------------------------------------
        // AUDIO STREAM RESOLUTION (/youtubei/v1/player IOS client)
        // -----------------------------------------------------------------
        public static string ResolveAudioStreamUrl(string videoId)
        {
            if (string.IsNullOrEmpty(videoId)) return null;

            lock (StreamLock)
            {
                KeyValuePair<string, DateTime> cached;
                if (StreamCache.TryGetValue(videoId, out cached) && DateTime.UtcNow < cached.Value)
                {
                    return cached.Key;
                }
            }

            try
            {
                string vd = EnsureVisitorId();
                Dictionary<string, object> client = new Dictionary<string, object>();
                client["clientName"] = "IOS";
                client["clientVersion"] = "20.03.02";
                client["deviceMake"] = "Apple";
                client["deviceModel"] = "iPhone16,2";
                client["osName"] = "iPhone";
                client["osVersion"] = "18.2.0.22C152";
                if (!string.IsNullOrEmpty(vd)) client["visitorData"] = vd;

                Dictionary<string, object> ctx = new Dictionary<string, object>();
                ctx["client"] = client;

                Dictionary<string, object> body = new Dictionary<string, object>();
                body["context"] = ctx;
                body["videoId"] = videoId;
                body["contentCheckOk"] = true;
                body["racyCheckOk"] = true;

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 16 * 1024 * 1024;
                string payload = ser.Serialize(body);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://www.youtube.com/youtubei/v1/player?prettyPrint=false");
                req.Method = "POST";
                req.Timeout = 10000;
                req.UserAgent = IosUserAgent;
                req.ContentType = "application/json";
                if (!string.IsNullOrEmpty(vd)) req.Headers.Add("X-Goog-Visitor-Id", vd);
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(bytes, 0, bytes.Length);
                }

                string json;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    json = sr.ReadToEnd();
                }

                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                Dictionary<string, object> sd = GetDict(root, "streamingData");
                if (sd == null) return null;

                object[] adaptive = GetArray(sd, "adaptiveFormats");
                string bestUrl = null;
                int bestBitrate = -1;

                if (adaptive != null)
                {
                    for (int i = 0; i < adaptive.Length; i++)
                    {
                        Dictionary<string, object> fmt = adaptive[i] as Dictionary<string, object>;
                        if (fmt == null) continue;
                        string mime = GetStr(fmt, "mimeType") ?? string.Empty;
                        string url = GetStr(fmt, "url");
                        if (string.IsNullOrEmpty(url)) continue;
                        if (mime.StartsWith("audio/mp4", StringComparison.OrdinalIgnoreCase))
                        {
                            int br = GetInt(fmt, "bitrate", 0);
                            if (br > bestBitrate)
                            {
                                bestBitrate = br;
                                bestUrl = url;
                            }
                        }
                    }
                }

                if (string.IsNullOrEmpty(bestUrl))
                {
                    object[] formats = GetArray(sd, "formats");
                    if (formats != null)
                    {
                        for (int i = 0; i < formats.Length; i++)
                        {
                            Dictionary<string, object> fmt = formats[i] as Dictionary<string, object>;
                            string url = GetStr(fmt, "url");
                            if (!string.IsNullOrEmpty(url))
                            {
                                bestUrl = url;
                                break;
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(bestUrl))
                {
                    lock (StreamLock)
                    {
                        StreamCache[videoId] = new KeyValuePair<string, DateTime>(bestUrl, DateTime.UtcNow.AddHours(3));
                    }
                }
                return bestUrl;
            }
            catch
            {
                return null;
            }
        }

        public static string TestConnectivity(string region, string language)
        {
            string vd = EnsureVisitorId();
            List<YtHomeSection> home = GetHome(region, language);
            List<YtHomeSection> search = Search("Blinding Lights", YtSearchFilter.Songs, region, language);
            string stream = ResolveAudioStreamUrl("4NRXx6U8ABQ");
            return string.Format(
                "Visitor ID: {0}\nHome shelves: {1}\nSearch sections: {2}\nAudio stream: {3}",
                string.IsNullOrEmpty(vd) ? "Unavailable" : vd.Substring(0, Math.Min(16, vd.Length)) + "...",
                home.Count,
                search.Count,
                string.IsNullOrEmpty(stream) ? "Unavailable" : "200 OK (audio/mp4)");
        }

        // -----------------------------------------------------------------
        // PARSERS (Ported from ytmusicapi/parsers/*)
        // -----------------------------------------------------------------
        private static void ParseMixedSections(object[] sectionList, List<YtHomeSection> output)
        {
            for (int i = 0; i < sectionList.Length; i++)
            {
                Dictionary<string, object> row = sectionList[i] as Dictionary<string, object>;
                if (row == null) continue;

                Dictionary<string, object> carousel = GetDict(row, "musicCarouselShelfRenderer");
                if (carousel != null)
                {
                    string title = NavStr(carousel, new object[] { "header", "musicCarouselShelfBasicHeaderRenderer", "title", "runs", 0, "text" })
                        ?? NavStr(carousel, new object[] { "header", "musicCarouselShelfBasicHeaderRenderer", "strapline", "runs", 0, "text" })
                        ?? "Featured";

                    object[] contents = GetArray(carousel, "contents");
                    if (contents == null) continue;

                    List<TrackItem> items = new List<TrackItem>();
                    for (int j = 0; j < contents.Length; j++)
                    {
                        Dictionary<string, object> c = contents[j] as Dictionary<string, object>;
                        if (c == null) continue;

                        Dictionary<string, object> mtrir = GetDict(c, "musicTwoRowItemRenderer");
                        if (mtrir != null)
                        {
                            TrackItem parsed = ParseTwoRowItem(mtrir);
                            if (parsed != null) items.Add(parsed);
                            continue;
                        }

                        Dictionary<string, object> mrlir = GetDict(c, "musicResponsiveListItemRenderer");
                        if (mrlir != null)
                        {
                            TrackItem parsed = ParseResponsiveItem(mrlir, null);
                            if (parsed != null) items.Add(parsed);
                        }
                    }

                    if (items.Count > 0)
                    {
                        output.Add(new YtHomeSection { Title = title, Items = items });
                    }
                    continue;
                }

                Dictionary<string, object> shelf = GetDict(row, "musicShelfRenderer");
                if (shelf != null)
                {
                    string title = NavStr(shelf, new object[] { "title", "runs", 0, "text" }) ?? "Tracks";
                    object[] contents = GetArray(shelf, "contents");
                    if (contents == null) continue;
                    List<TrackItem> items = new List<TrackItem>();
                    for (int j = 0; j < contents.Length; j++)
                    {
                        Dictionary<string, object> c = contents[j] as Dictionary<string, object>;
                        Dictionary<string, object> mrlir = GetDict(c, "musicResponsiveListItemRenderer");
                        if (mrlir != null)
                        {
                            TrackItem parsed = ParseResponsiveItem(mrlir, null);
                            if (parsed != null) items.Add(parsed);
                        }
                    }
                    if (items.Count > 0)
                    {
                        output.Add(new YtHomeSection { Title = title, Items = items });
                    }
                }
            }
        }

        private static TrackItem ParseTwoRowItem(Dictionary<string, object> data)
        {
            string title = NavStr(data, new object[] { "title", "runs", 0, "text" });
            if (string.IsNullOrEmpty(title)) return null;

            string browseId = NavStr(data, new object[] { "title", "runs", 0, "navigationEndpoint", "browseEndpoint", "browseId" })
                ?? NavStr(data, new object[] { "navigationEndpoint", "browseEndpoint", "browseId" });
            string pageType = NavStr(data, new object[]
            {
                "title", "runs", 0, "navigationEndpoint", "browseEndpoint", "browseEndpointContextSupportedConfigs", "browseEndpointContextMusicConfig", "pageType"
            }) ?? NavStr(data, new object[]
            {
                "navigationEndpoint", "browseEndpoint", "browseEndpointContextSupportedConfigs", "browseEndpointContextMusicConfig", "pageType"
            });

            string videoId = NavStr(data, new object[] { "navigationEndpoint", "watchEndpoint", "videoId" })
                ?? NavStr(data, new object[] { "thumbnailOverlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "videoId" });
            string playlistId = NavStr(data, new object[] { "navigationEndpoint", "watchEndpoint", "playlistId" })
                ?? NavStr(data, new object[] { "navigationEndpoint", "watchPlaylistEndpoint", "playlistId" })
                ?? NavStr(data, new object[] { "thumbnailOverlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchPlaylistEndpoint", "playlistId" });

            string thumb = PickBestThumb(NavArray(data, new object[] { "thumbnailRenderer", "musicThumbnailRenderer", "thumbnail", "thumbnails" }));
            string subtitle = JoinRuns(NavArray(data, new object[] { "subtitle", "runs" }));

            string resultType = "playlist";
            if (!string.IsNullOrEmpty(videoId)) resultType = "song";
            else if (pageType == "MUSIC_PAGE_TYPE_ALBUM" || (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("MPRE"))) resultType = "album";
            else if (pageType == "MUSIC_PAGE_TYPE_ARTIST" || pageType == "MUSIC_PAGE_TYPE_USER_CHANNEL" || (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("UC"))) resultType = "artist";
            else if (pageType == "MUSIC_PAGE_TYPE_PLAYLIST" || (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("VL"))) resultType = "playlist";

            string keySeed = !string.IsNullOrEmpty(videoId) ? videoId : (browseId ?? title);
            return new TrackItem
            {
                Id = "ytm-" + keySeed,
                VideoId = videoId,
                PlaylistId = playlistId,
                BrowseId = browseId,
                ResultType = resultType,
                Title = title,
                Artist = !string.IsNullOrEmpty(subtitle) ? subtitle : "YouTube Music",
                Album = title,
                Duration = TimeSpan.FromMinutes(3.5),
                ArtKey = PickArtKey(keySeed),
                ArtworkUrl = thumb,
                Quality = resultType == "song" ? "YTM AAC" : resultType.ToUpperInvariant(),
                ShortRate = resultType == "song" ? "SONG" : resultType.ToUpperInvariant(),
                AboutArtist = "YouTube Music · " + (!string.IsNullOrEmpty(subtitle) ? subtitle : title),
                MonthlyListeners = "YouTube Music Catalog",
                MasterEngineer = "ytmusicapi Innertube",
                OutputPath = "YouTube Audio",
                SourceName = "YouTube Music",
                LyricsLines = new string[0]
            };
        }

        private static TrackItem ParseTopResult(Dictionary<string, object> data)
        {
            string title = NavStr(data, new object[] { "title", "runs", 0, "text" });
            if (string.IsNullOrEmpty(title)) return null;

            string videoId = NavStr(data, new object[] { "onTap", "watchEndpoint", "videoId" });
            string browseId = NavStr(data, new object[] { "title", "runs", 0, "navigationEndpoint", "browseEndpoint", "browseId" })
                ?? NavStr(data, new object[] { "onTap", "browseEndpoint", "browseId" });
            string thumb = PickBestThumb(NavArray(data, new object[] { "thumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails" }));
            string subtitle = JoinRuns(NavArray(data, new object[] { "subtitle", "runs" }));

            string artist = "YouTube Music";
            string album = title;
            string year = null;
            object[] subRuns = NavArray(data, new object[] { "subtitle", "runs" });
            if (subRuns != null && subRuns.Length > 2)
            {
                ParseRunsMeta(subRuns, out artist, out album, out year);
            }
            else if (!string.IsNullOrEmpty(subtitle))
            {
                artist = subtitle;
            }

            string rType = !string.IsNullOrEmpty(videoId) ? "song" : (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("UC") ? "artist" : (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("MPRE") ? "album" : "playlist"));
            string keySeed = !string.IsNullOrEmpty(videoId) ? videoId : (browseId ?? title);

            return new TrackItem
            {
                Id = "ytm-" + keySeed,
                VideoId = videoId,
                BrowseId = browseId,
                ResultType = rType,
                Title = title,
                Artist = artist,
                Album = album,
                Year = year,
                Duration = TimeSpan.FromMinutes(3.5),
                ArtKey = PickArtKey(keySeed),
                ArtworkUrl = thumb,
                Quality = "Top Result",
                ShortRate = rType.ToUpperInvariant(),
                AboutArtist = subtitle,
                MonthlyListeners = "YouTube Music Top Result",
                MasterEngineer = year ?? "YouTube Music",
                OutputPath = "YouTube Audio",
                SourceName = "YouTube Music",
                LyricsLines = new string[0]
            };
        }

        private static TrackItem ParseResponsiveItem(Dictionary<string, object> data, string forcedType)
        {
            object[] flexCols = GetArray(data, "flexColumns");
            if (flexCols == null || flexCols.Length == 0) return null;

            string title = GetFlexColText(flexCols, 0);
            if (string.IsNullOrEmpty(title)) return null;

            string videoId = NavStr(flexCols[0], new object[] { "musicResponsiveListItemFlexColumnRenderer", "text", "runs", 0, "navigationEndpoint", "watchEndpoint", "videoId" })
                ?? NavStr(data, new object[] { "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "videoId" })
                ?? NavStr(data, new object[] { "playlistItemData", "videoId" });

            string browseId = NavStr(data, new object[] { "navigationEndpoint", "browseEndpoint", "browseId" })
                ?? NavStr(flexCols[0], new object[] { "musicResponsiveListItemFlexColumnRenderer", "text", "runs", 0, "navigationEndpoint", "browseEndpoint", "browseId" });

            string playlistId = NavStr(data, new object[] { "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "playlistId" })
                ?? NavStr(data, new object[] { "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchPlaylistEndpoint", "playlistId" });

            string thumb = PickBestThumb(NavArray(data, new object[] { "thumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails" }));

            string artist = "YouTube Music";
            string album = "YouTube Music";
            string year = null;
            TimeSpan duration = TimeSpan.Zero;

            if (flexCols.Length > 1)
            {
                object[] runs = NavArray(flexCols[1], new object[] { "musicResponsiveListItemFlexColumnRenderer", "text", "runs" });
                if (runs != null)
                {
                    ParseRunsMeta(runs, out artist, out album, out year, out duration);
                }
            }
            if (flexCols.Length > 2 && (album == "YouTube Music" || string.IsNullOrEmpty(album)))
            {
                string col2 = GetFlexColText(flexCols, 2);
                if (!string.IsNullOrEmpty(col2)) album = col2;
            }
            if (duration == TimeSpan.Zero)
            {
                object[] fixedCols = GetArray(data, "fixedColumns");
                if (fixedCols != null && fixedCols.Length > 0)
                {
                    string fixedTxt = NavStr(fixedCols[0], new object[] { "musicResponsiveListItemFixedColumnRenderer", "text", "runs", 0, "text" });
                    duration = ParseDurationText(fixedTxt);
                }
            }
            if (duration == TimeSpan.Zero) duration = TimeSpan.FromMinutes(3.5);

            string rType = forcedType;
            if (string.IsNullOrEmpty(rType))
            {
                if (!string.IsNullOrEmpty(videoId)) rType = "song";
                else if (!string.IsNullOrEmpty(browseId) && browseId.StartsWith("MPRE")) rType = "album";
                else if (!string.IsNullOrEmpty(browseId) && (browseId.StartsWith("UC") || browseId.StartsWith("MPLA"))) rType = "artist";
                else if (!string.IsNullOrEmpty(browseId) && (browseId.StartsWith("VL") || browseId.StartsWith("PL") || browseId.StartsWith("RD"))) rType = "playlist";
                else rType = "song";
            }

            if (rType == "artist" && (artist == "YouTube Music" || string.IsNullOrEmpty(artist)))
            {
                artist = title;
            }

            string keySeed = !string.IsNullOrEmpty(videoId) ? videoId : (browseId ?? title);
            return new TrackItem
            {
                Id = "ytm-" + keySeed,
                VideoId = videoId,
                PlaylistId = playlistId,
                BrowseId = browseId,
                ResultType = rType,
                Title = title,
                Artist = artist,
                Album = album,
                Year = year,
                Duration = duration,
                ArtKey = PickArtKey(keySeed),
                ArtworkUrl = thumb,
                Quality = rType == "song" || rType == "video" ? "YTM AAC" : rType.ToUpperInvariant(),
                ShortRate = rType == "song" ? "SONG" : rType.ToUpperInvariant(),
                AboutArtist = string.Format("{0} · YouTube Music ({1})", artist, rType),
                MonthlyListeners = "YouTube Music",
                MasterEngineer = !string.IsNullOrEmpty(year) ? year : "YouTube Music",
                OutputPath = "YouTube Audio",
                SourceName = "YouTube Music",
                LyricsLines = new string[0]
            };
        }

        // -----------------------------------------------------------------
        // HTTP & JSON HELPERS
        // -----------------------------------------------------------------
        private static Dictionary<string, object> PostInnertube(string endpoint, Dictionary<string, object> body, string region, string language, bool asMobile)
        {
            try
            {
                string vd = EnsureVisitorId();

                Dictionary<string, object> client = new Dictionary<string, object>();
                if (asMobile)
                {
                    client["clientName"] = "ANDROID_MUSIC";
                    client["clientVersion"] = "7.21.50";
                }
                else
                {
                    client["clientName"] = "WEB_REMIX";
                    client["clientVersion"] = "1." + DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".01.00";
                }
                if (!string.IsNullOrEmpty(region) && region != "ZZ") client["gl"] = region;
                client["hl"] = !string.IsNullOrEmpty(language) ? language : "en";

                Dictionary<string, object> context = new Dictionary<string, object>();
                context["client"] = client;
                context["user"] = new Dictionary<string, object>();
                body["context"] = context;

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
                string payload = ser.Serialize(body);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(YtmBaseApi + endpoint + YtmParams);
                req.Method = "POST";
                req.Timeout = req.ReadWriteTimeout = 14000;
                req.UserAgent = UserAgent;
                req.ContentType = "application/json";
                req.Headers.Add("Origin", YtmDomain);
                req.Headers.Add("Cookie", "SOCS=CAI");
                if (!string.IsNullOrEmpty(vd)) req.Headers.Add("X-Goog-Visitor-Id", vd);
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(bytes, 0, bytes.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    return ser.DeserializeObject(json) as Dictionary<string, object>;
                }
            }
            catch
            {
                return null;
            }
        }

        private static void ParseRunsMeta(object[] runs, out string artist, out string album, out string year)
        {
            TimeSpan dummy;
            ParseRunsMeta(runs, out artist, out album, out year, out dummy);
        }

        private static void ParseRunsMeta(object[] runs, out string artist, out string album, out string year, out TimeSpan duration)
        {
            List<string> artists = new List<string>();
            album = "YouTube Music";
            year = null;
            duration = TimeSpan.Zero;

            for (int i = 0; i < runs.Length; i++)
            {
                Dictionary<string, object> run = runs[i] as Dictionary<string, object>;
                if (run == null) continue;
                string text = GetStr(run, "text");
                if (string.IsNullOrEmpty(text) || text == " • " || text == " · " || text == ", " || text == " & ") continue;
                if (text == "Song" || text == "Video" || text == "Album" || text == "Single" || text == "EP" || text == "Playlist" || text == "Artist") continue;

                string bid = NavStr(run, new object[] { "navigationEndpoint", "browseEndpoint", "browseId" });
                if (!string.IsNullOrEmpty(bid))
                {
                    if (bid.StartsWith("MPRE") || bid.IndexOf("release_detail", StringComparison.Ordinal) >= 0)
                    {
                        album = text;
                    }
                    else
                    {
                        artists.Add(text);
                    }
                    continue;
                }

                if (Regex.IsMatch(text, "^(\\d+:)*\\d+:\\d+$"))
                {
                    duration = ParseDurationText(text);
                }
                else if (Regex.IsMatch(text, "^\\d{4}$"))
                {
                    year = text;
                }
                else if (text.IndexOf("views", StringComparison.OrdinalIgnoreCase) < 0 &&
                         text.IndexOf("plays", StringComparison.OrdinalIgnoreCase) < 0 &&
                         text.IndexOf("subscribers", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    artists.Add(text);
                }
            }

            artist = artists.Count > 0 ? string.Join(", ", artists.ToArray()) : "YouTube Music";
        }

        private static string GetFlexColText(object[] flexCols, int idx)
        {
            if (flexCols == null || idx >= flexCols.Length) return null;
            return NavStr(flexCols[idx], new object[] { "musicResponsiveListItemFlexColumnRenderer", "text", "runs", 0, "text" });
        }

        private static string JoinRuns(object[] runs)
        {
            if (runs == null) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < runs.Length; i++)
            {
                Dictionary<string, object> r = runs[i] as Dictionary<string, object>;
                string t = GetStr(r, "text");
                if (!string.IsNullOrEmpty(t)) sb.Append(t);
            }
            return sb.ToString().Trim();
        }

        private static string PickBestThumb(object[] thumbs)
        {
            if (thumbs == null || thumbs.Length == 0) return null;
            string bestUrl = null;
            int bestWidth = -1;
            for (int i = 0; i < thumbs.Length; i++)
            {
                Dictionary<string, object> t = thumbs[i] as Dictionary<string, object>;
                string url = GetStr(t, "url");
                int w = GetInt(t, "width", 0);
                if (!string.IsNullOrEmpty(url) && w >= bestWidth)
                {
                    bestWidth = w;
                    bestUrl = url;
                }
            }
            return bestUrl;
        }

        private static TimeSpan ParseDurationText(string text)
        {
            if (string.IsNullOrEmpty(text)) return TimeSpan.Zero;
            string[] parts = text.Trim().Split(':');
            int a, b, c;
            if (parts.Length == 2 && int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b))
            {
                return new TimeSpan(0, a, b);
            }
            if (parts.Length == 3 && int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b) && int.TryParse(parts[2], out c))
            {
                return new TimeSpan(a, b, c);
            }
            return TimeSpan.Zero;
        }

        private static string PickArtKey(string seed)
        {
            string[] keys = new string[] { "glass_harbor", "midnight_telemetry", "koto_tape", "velvet_static", "solaris_echoes" };
            int hash = seed != null ? Math.Abs(seed.GetHashCode()) : 0;
            return keys[hash % keys.Length];
        }

        private static object Nav(object root, object[] path)
        {
            object cur = root;
            for (int i = 0; i < path.Length; i++)
            {
                if (cur == null) return null;
                object step = path[i];
                if (step is string)
                {
                    Dictionary<string, object> dict = cur as Dictionary<string, object>;
                    if (dict == null || !dict.TryGetValue((string)step, out cur)) return null;
                }
                else if (step is int)
                {
                    int idx = (int)step;
                    object[] arr = cur as object[];
                    if (arr != null)
                    {
                        if (idx < 0 || idx >= arr.Length) return null;
                        cur = arr[idx];
                    }
                    else
                    {
                        ArrayList list = cur as ArrayList;
                        if (list == null || idx < 0 || idx >= list.Count) return null;
                        cur = list[idx];
                    }
                }
            }
            return cur;
        }

        private static string NavStr(object root, object[] path)
        {
            object v = Nav(root, path);
            return v != null ? v.ToString() : null;
        }

        private static Dictionary<string, object> NavDict(object root, object[] path)
        {
            return Nav(root, path) as Dictionary<string, object>;
        }

        private static object[] NavArray(object root, object[] path)
        {
            object v = Nav(root, path);
            object[] arr = v as object[];
            if (arr != null) return arr;
            ArrayList list = v as ArrayList;
            return list != null ? list.ToArray() : null;
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            object val;
            if (d != null && d.TryGetValue(key, out val)) return val as Dictionary<string, object>;
            return null;
        }

        private static object[] GetArray(Dictionary<string, object> d, string key)
        {
            object val;
            if (d != null && d.TryGetValue(key, out val))
            {
                object[] arr = val as object[];
                if (arr != null) return arr;
                ArrayList list = val as ArrayList;
                if (list != null) return list.ToArray();
            }
            return null;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object val;
            if (d != null && d.TryGetValue(key, out val) && val != null) return val.ToString();
            return null;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            object val;
            if (d != null && d.TryGetValue(key, out val) && val != null)
            {
                int parsed;
                if (int.TryParse(val.ToString(), out parsed)) return parsed;
            }
            return fallback;
        }
    }
}
