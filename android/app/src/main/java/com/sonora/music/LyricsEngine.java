package com.sonora.music;

import android.util.Base64;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.text.Normalizer;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import javax.xml.XMLConstants;
import javax.xml.parsers.DocumentBuilderFactory;
import org.json.*;
import org.w3c.dom.*;
import org.xml.sax.InputSource;

/**
 * Multi-provider word/syllable-synced lyrics engine adapted from BitChord:
 * Credits & implements:
 *  - lrc.red (https://lrc.red/)
 *  - BiniLyrics (https://github.com/binimum)
 *  - BetterLyrics (https://github.com/better-lyrics/better-lyrics)
 *  - LyricsPlus (https://github.com/ibratabian17/YouLyPlus)
 *  - SimpMusic (https://github.com/maxrave-dev/SimpMusic)
 *  - Unison (https://unison.boidu.dev/)
 *  - Megalobiz (https://www.megalobiz.com/)
 *  - KuGou (https://www.kugou.com/)
 *  - LRCLIB (https://lrclib.net/)
 *  - Genius (https://genius.com/)
 */
final class LyricsEngine {
    private static final ExecutorService POOL = Executors.newCachedThreadPool();
    private static volatile String lastPlusMirror = null;
    private static final Map<String, String> isrcCache = new ConcurrentHashMap<>();

    private static final String[] PLUS_MIRRORS = {
        "https://lyricsplus.prjktla.my.id",
        "https://lyricsplus.atomix.one",
        "https://lyricsplus.binimum.org",
        "https://lyricsplus.prjktla.workers.dev",
        "https://lyricsplus-seven.vercel.app",
        "https://lyrics-plus-backend.vercel.app"
    };

    private static final String[] DEFAULT_ORDER = {
        "BiniLyrics", "lrc.red", "BetterLyrics", "LyricsPlus",
        "SimpMusic", "Unison", "LRCLIB", "KuGou", "Megalobiz", "Genius"
    };

    static final class LyricsResult {
        final String provider;
        final String lrc;
        final boolean wordSynced;
        final boolean synced;
        LyricsResult(String provider, String lrc, boolean wordSynced, boolean synced) {
            this.provider = provider; this.lrc = lrc; this.wordSynced = wordSynced; this.synced = synced;
        }
    }

    static JSONObject fetch(String videoId, String title, String artist, String album, long durationMs,
                            String isrc, String forcedProvider, boolean preferWordSync, Set<String> disabled) throws JSONException {
        String cleanTitle = cleanTitleForSearch(title);
        String cleanArtist = cleanArtistForSearch(artist);
        if (cleanTitle.isEmpty()) cleanTitle = title == null ? "" : title;
        if (cleanArtist.isEmpty()) cleanArtist = artist == null ? "" : artist;

        if (forcedProvider != null && !forcedProvider.isEmpty()) {
            LyricsResult single = queryOne(forcedProvider, videoId, cleanTitle, cleanArtist, album, durationMs, isrc);
            JSONObject out = new JSONObject();
            if (single != null) {
                out.put("provider", single.provider).put("lrc", single.lrc)
                   .put("wordSynced", single.wordSynced).put("synced", single.synced);
            } else {
                out.put("provider", forcedProvider).put("lrc", "").put("wordSynced", false).put("synced", false);
            }
            return out;
        }

        final String baseIsrc = (isrc != null && !isrc.isEmpty()) ? isrc : isrcCache.get(videoId);
        final String fTitle = cleanTitle, fArtist = cleanArtist;

        List<String> seq = new ArrayList<>();
        for (String p : DEFAULT_ORDER) {
            if (disabled != null && disabled.contains(p)) continue;
            if ("Genius".equals(p)) continue;
            seq.add(p);
        }

        // Launch all synced providers concurrently without blocking on ISRC first
        ExecutorCompletionService<LyricsResult> ecs = new ExecutorCompletionService<>(POOL);
        List<Future<LyricsResult>> futures = new ArrayList<>();
        for (String p : seq) {
            futures.add(ecs.submit(() -> {
                String useIsrc = baseIsrc;
                if ("BiniLyrics".equals(p) && (useIsrc == null || useIsrc.isEmpty())) {
                    try {
                        BiniHit bh = biniIdentify(fTitle, fArtist, album, durationMs, null);
                        if (bh != null && bh.isrc != null && !bh.isrc.isEmpty()) {
                            useIsrc = bh.isrc;
                            if (videoId != null && !videoId.isEmpty()) isrcCache.put(videoId, useIsrc);
                        }
                    } catch (Exception ignored) {}
                }
                return queryOne(p, videoId, fTitle, fArtist, album, durationMs, useIsrc);
            }));
        }

        LyricsResult lineFallback = null;
        LyricsResult plainFallback = null;
        long deadline = System.currentTimeMillis() + 4500L;
        int remaining = futures.size();

        while (remaining > 0) {
            long waitMs = deadline - System.currentTimeMillis();
            if (waitMs <= 0) break;
            try {
                Future<LyricsResult> done = ecs.poll(waitMs, TimeUnit.MILLISECONDS);
                if (done == null) break;
                remaining--;
                LyricsResult r = done.get();
                if (r == null || r.lrc.isEmpty()) continue;
                if (r.wordSynced) {
                    cancelList(futures);
                    return toJson(r);
                }
                if (r.synced) {
                    if (!preferWordSync) {
                        cancelList(futures);
                        return toJson(r);
                    }
                    if (lineFallback == null) {
                        lineFallback = r;
                        deadline = Math.min(deadline, System.currentTimeMillis() + 1200L);
                    }
                } else if (plainFallback == null) {
                    plainFallback = r;
                }
            } catch (Exception ignored) {
                remaining--;
            }
        }
        cancelList(futures);

        if (lineFallback != null) return toJson(lineFallback);
        if ((disabled == null || !disabled.contains("Genius")) && plainFallback == null) {
            LyricsResult g = queryOne("Genius", videoId, fTitle, fArtist, album, durationMs, baseIsrc);
            if (g != null && !g.lrc.isEmpty()) plainFallback = g;
        }
        return plainFallback != null ? toJson(plainFallback) : new JSONObject().put("provider", "").put("lrc", "").put("wordSynced", false).put("synced", false);
    }

    private static void cancelList(List<Future<LyricsResult>> futs) {
        for (Future<LyricsResult> f : futs) f.cancel(true);
    }

    private static JSONObject toJson(LyricsResult r) throws JSONException {
        return new JSONObject().put("provider", r.provider).put("lrc", r.lrc)
            .put("wordSynced", r.wordSynced).put("synced", r.synced);
    }

    private static LyricsResult queryOne(String p, String videoId, String title, String artist, String album, long durationMs, String isrc) {
        try {
            switch (p) {
                case "lrc.red": return fetchLrcRed(title, artist, durationMs, isrc);
                case "BiniLyrics": return fetchBiniLyrics(title, artist, album, durationMs, isrc);
                case "BetterLyrics": return fetchBetterLyrics(title, artist, album, durationMs);
                case "LyricsPlus": return fetchLyricsPlus(title, artist, album, durationMs, isrc);
                case "SimpMusic": return fetchSimpMusic(videoId, durationMs);
                case "Unison": return fetchUnison(title, artist, album, durationMs);
                case "LRCLIB": return fetchLrcLib(title, artist, album, durationMs);
                case "KuGou": return fetchKuGou(title, artist, album, durationMs);
                case "Megalobiz": return fetchMegalobiz(title, artist);
                case "Genius": return fetchGenius(title, artist);
            }
        } catch (Exception ignored) {}
        return null;
    }

    // ---- 1. lrc.red ----
    private static LyricsResult fetchLrcRed(String title, String artist, long durationMs, String isrc) throws Exception {
        if (isrc != null && isrc.matches("(?i)[A-Z]{2}[A-Z0-9]{3}\\d{7}")) {
            String ttml = httpGet("https://lrc.red/s/" + isrc.toUpperCase(Locale.ROOT) + ".ttml", null);
            LyricsResult r = parseAnyToResult("lrc.red", ttml);
            if (r != null) return r;
        }
        String q = URLEncoder.encode((title + " " + artist).trim(), "UTF-8");
        String json = httpGet("https://lrc.red/search.json?q=" + q, null);
        if (json == null) return null;
        JSONArray hits = new JSONObject(json).optJSONArray("hits");
        if (hits == null) return null;
        String wantCore = coreOf(title);
        Set<String> wantVer = versionWords(title);
        Set<String> wantArt = artistsOf(artist);
        double secs = durationMs / 1000.0;
        String bestIsrc = null;
        double bestDist = 9999;
        for (int i = 0; i < hits.length(); i++) {
            JSONObject h = hits.optJSONObject(i);
            if (h == null) continue;
            String hi = h.optString("isrc"), ht = h.optString("title"), ha = h.optString("artist");
            if (!hi.matches("(?i)[A-Z]{2}[A-Z0-9]{3}\\d{7}")) continue;
            if (!coreOf(ht).equals(wantCore) || !versionWords(ht).equals(wantVer)) continue;
            if (!wantArt.isEmpty() && !sharesAny(wantArt, artistsOf(ha))) continue;
            double d = durationMs > 0 && h.has("duration") ? Math.abs(h.optDouble("duration") - secs) : 0;
            if (d <= 3.0 && d < bestDist) { bestDist = d; bestIsrc = hi; }
        }
        if (bestIsrc == null) return null;
        return parseAnyToResult("lrc.red", httpGet("https://lrc.red/s/" + bestIsrc.toUpperCase(Locale.ROOT) + ".ttml", null));
    }

    // ---- 2. BiniLyrics ----
    private static final class BiniHit { final String isrc, lyricsUrl; BiniHit(String i, String u) { isrc = i; lyricsUrl = u; } }
    private static BiniHit biniIdentify(String title, String artist, String album, long durationMs, String isrc) throws Exception {
        StringBuilder sb = new StringBuilder("https://lyrics-api.binimum.org/?");
        if (isrc != null && !isrc.isEmpty()) sb.append("isrc=").append(URLEncoder.encode(isrc, "UTF-8"));
        else {
            sb.append("track=").append(URLEncoder.encode(title, "UTF-8"))
              .append("&artist=").append(URLEncoder.encode(artist, "UTF-8"));
            if (album != null && !album.isEmpty()) sb.append("&album=").append(URLEncoder.encode(album, "UTF-8"));
            if (durationMs > 0) sb.append("&duration=").append(durationMs / 1000L);
        }
        String body = httpGet(sb.toString(), null);
        if (body == null) return null;
        JSONArray res = new JSONObject(body).optJSONArray("results");
        if (res == null || res.length() == 0) return null;
        if (isrc != null && !isrc.isEmpty()) {
            JSONObject o = res.optJSONObject(0);
            return new BiniHit(o.optString("isrc"), o.optString("lyricsUrl"));
        }
        String wantCore = coreOf(title);
        Set<String> wantVer = versionWords(title);
        Set<String> wantArt = artistsOf(artist);
        double secs = durationMs / 1000.0;
        JSONObject best = null;
        double bestDist = 9999;
        for (int i = 0; i < res.length(); i++) {
            JSONObject h = res.optJSONObject(i);
            String ht = h.optString("track_name"), ha = h.optString("artist_name");
            if (!coreOf(ht).equals(wantCore) || !versionWords(ht).equals(wantVer)) continue;
            if (!wantArt.isEmpty() && !sharesAny(wantArt, artistsOf(ha))) continue;
            double d = durationMs > 0 && h.optInt("duration", 0) > 0 ? Math.abs(h.optInt("duration") - secs) : 0;
            if (d <= 3.0 && d < bestDist) { bestDist = d; best = h; }
        }
        return best == null ? null : new BiniHit(best.optString("isrc"), best.optString("lyricsUrl"));
    }

    private static LyricsResult fetchBiniLyrics(String title, String artist, String album, long durationMs, String isrc) throws Exception {
        BiniHit hit = biniIdentify(title, artist, album, durationMs, isrc);
        if (hit == null || hit.lyricsUrl.isEmpty()) return null;
        return parseAnyToResult("BiniLyrics", httpGet(hit.lyricsUrl, null));
    }

    // ---- 3. BetterLyrics ----
    private static LyricsResult fetchBetterLyrics(String title, String artist, String album, long durationMs) throws Exception {
        String[] endpoints = {"https://lyrics-api.boidu.dev/getLyrics", "https://lyrics-api.boidu.dev/qq/getLyrics"};
        for (String ep : endpoints) {
            StringBuilder u = new StringBuilder(ep).append("?s=").append(URLEncoder.encode(title, "UTF-8"))
                .append("&a=").append(URLEncoder.encode(artist, "UTF-8"));
            if (durationMs > 0) u.append("&d=").append(durationMs / 1000L);
            if (album != null && !album.isEmpty()) u.append("&al=").append(URLEncoder.encode(album, "UTF-8"));
            String body = httpGet(u.toString(), null);
            LyricsResult r = parseProviderPayload("BetterLyrics", body);
            if (r != null) return r;
        }
        return null;
    }

    // ---- 4. LyricsPlus (multi-mirror race) ----
    private static LyricsResult fetchLyricsPlus(String title, String artist, String album, long durationMs, String isrc) {
        List<String> hosts = new ArrayList<>();
        if (lastPlusMirror != null) hosts.add(lastPlusMirror);
        for (String m : PLUS_MIRRORS) if (!m.equals(lastPlusMirror)) hosts.add(m);

        CompletionService<Map.Entry<String, LyricsResult>> cs = new ExecutorCompletionService<>(POOL);
        List<Future<Map.Entry<String, LyricsResult>>> submitted = new ArrayList<>();
        for (String h : hosts) {
            submitted.add(cs.submit(() -> {
                StringBuilder u = new StringBuilder(h).append("/v2/lyrics/get?title=").append(URLEncoder.encode(title, "UTF-8"))
                    .append("&artist=").append(URLEncoder.encode(artist, "UTF-8"));
                if (durationMs > 0) u.append("&duration=").append(durationMs / 1000L);
                if (album != null && !album.isEmpty()) u.append("&album=").append(URLEncoder.encode(album, "UTF-8"));
                if (isrc != null && !isrc.isEmpty()) u.append("&isrc=").append(URLEncoder.encode(isrc, "UTF-8"));
                String body = httpGet(u.toString(), null);
                if (body == null) return null;
                LyricsResult r = parseLyricsPlusJson(body);
                return r == null ? null : new AbstractMap.SimpleEntry<>(h, r);
            }));
        }
        try {
            for (int i = 0; i < hosts.size(); i++) {
                Future<Map.Entry<String, LyricsResult>> done = cs.poll(4500, TimeUnit.MILLISECONDS);
                if (done == null) break;
                try {
                    Map.Entry<String, LyricsResult> e = done.get();
                    if (e != null && e.getValue() != null) {
                        lastPlusMirror = e.getKey();
                        for (Future<?> f : submitted) f.cancel(true);
                        return e.getValue();
                    }
                } catch (Exception ignored) {}
            }
        } catch (InterruptedException ignored) {}
        for (Future<?> f : submitted) f.cancel(true);
        return null;
    }

    private static LyricsResult parseLyricsPlusJson(String raw) {
        try {
            JSONObject obj = new JSONObject(raw);
            JSONArray arr = obj.optJSONArray("lyrics");
            if (arr == null || arr.length() == 0) return null;
            StringBuilder out = new StringBuilder();
            boolean wordSync = false, anyTimed = false;
            for (int i = 0; i < arr.length(); i++) {
                JSONObject ln = arr.optJSONObject(i);
                long t = ln.optLong("time", -1L);
                if (t < 0) continue;
                anyTimed = true;
                JSONArray syl = ln.optJSONArray("syllabus");
                if (syl != null && syl.length() > 0) {
                    List<WordToken> words = mergeExplicitSyllables(syl);
                    if (!words.isEmpty()) {
                        wordSync = true;
                        long lineAt = Math.min(t, words.get(0).startMs);
                        out.append(fmtTag(lineAt));
                        for (int w = 0; w < words.size(); w++) {
                            if (w > 0) out.append(' ');
                            out.append(fmtCue(words.get(w).startMs)).append(words.get(w).text);
                        }
                        out.append('\n');
                        continue;
                    }
                }
                String txt = ln.optString("text", "").trim();
                if (!txt.isEmpty()) out.append(fmtTag(t)).append(txt).append('\n');
            }
            String res = out.toString().trim();
            return res.isEmpty() ? null : new LyricsResult("LyricsPlus", res, wordSync, anyTimed);
        } catch (Exception e) { return null; }
    }

    // ---- 5. SimpMusic ----
    private static LyricsResult fetchSimpMusic(String videoId, long durationMs) throws Exception {
        if (videoId == null || videoId.isEmpty() || videoId.startsWith("local-") || videoId.startsWith("sp-") || videoId.startsWith("mod::")) return null;
        String body = httpGet("https://api-lyrics.simpmusic.org/v1/" + URLEncoder.encode(videoId, "UTF-8"), null);
        if (body == null) return null;
        JSONObject root = new JSONObject(body);
        if (!root.optBoolean("success", false)) return null;
        JSONArray data = root.optJSONArray("data");
        if (data == null || data.length() == 0) return null;
        int secs = (int) (durationMs / 1000L);
        JSONObject best = null;
        int bestDiff = 9999;
        for (int i = 0; i < data.length(); i++) {
            JSONObject d = data.optJSONObject(i);
            int diff = secs > 0 ? Math.abs(d.optInt("duration", 0) - secs) : 0;
            if (secs <= 0 || diff <= 10) {
                if (best == null || diff < bestDiff) { best = d; bestDiff = diff; }
            }
        }
        if (best == null) return null;
        String rich = decodeEntities(best.optString("richSyncLyrics", "").trim());
        if (!rich.isEmpty() && looksEnhancedLrc(rich)) return new LyricsResult("SimpMusic", rich, true, true);
        String sync = best.optString("syncedLyrics", "").trim();
        if (!sync.isEmpty() && looksLrc(sync)) return new LyricsResult("SimpMusic", sync, false, true);
        return null;
    }

    // ---- 6. Unison ----
    private static LyricsResult fetchUnison(String title, String artist, String album, long durationMs) throws Exception {
        StringBuilder u = new StringBuilder("https://unison.boidu.dev/lyrics?song=")
            .append(URLEncoder.encode(title, "UTF-8")).append("&artist=").append(URLEncoder.encode(artist, "UTF-8"));
        if (album != null && !album.isEmpty()) u.append("&album=").append(URLEncoder.encode(album, "UTF-8"));
        if (durationMs > 0) u.append("&duration=").append(durationMs / 1000L);
        String body = httpGet(u.toString(), null);
        if (body == null) return null;
        JSONObject root = new JSONObject(body);
        if (!root.optBoolean("success", false)) return null;
        JSONObject data = root.optJSONObject("data");
        if (data == null) return null;
        String txt = data.optString("lyrics", "").trim();
        if (txt.isEmpty()) return null;
        return parseAnyToResult("Unison", txt);
    }

    // ---- 7. LRCLIB ----
    private static LyricsResult fetchLrcLib(String title, String artist, String album, long durationMs) throws Exception {
        String url = "https://lrclib.net/api/search?track_name=" + URLEncoder.encode(title, "UTF-8") +
            "&artist_name=" + URLEncoder.encode(artist, "UTF-8");
        String body = httpGet(url, "Sonora/2.4 (Android)");
        if (body == null || !body.trim().startsWith("[")) return null;
        JSONArray arr = new JSONArray(body);
        String wantCore = coreOf(title);
        Set<String> wantArt = artistsOf(artist);
        double secs = durationMs / 1000.0;
        JSONObject syncedHit = null, plainHit = null;
        double bestDist = 9999;
        for (int i = 0; i < arr.length(); i++) {
            JSONObject x = arr.optJSONObject(i);
            if (!coreOf(x.optString("trackName")).equals(wantCore)) continue;
            if (!wantArt.isEmpty() && !sharesAny(wantArt, artistsOf(x.optString("artistName")))) continue;
            double d = durationMs > 0 && x.optDouble("duration", 0) > 0 ? Math.abs(x.optDouble("duration") - secs) : 0;
            if (d > 3.0) continue;
            if (!x.optString("syncedLyrics").isEmpty() && d < bestDist) { bestDist = d; syncedHit = x; }
            else if (plainHit == null && !x.optString("plainLyrics").isEmpty()) plainHit = x;
        }
        if (syncedHit != null) return new LyricsResult("LRCLIB", syncedHit.optString("syncedLyrics"), false, true);
        if (plainHit != null) return new LyricsResult("LRCLIB", plainHit.optString("plainLyrics"), false, false);
        return null;
    }

    // ---- 8. KuGou ----
    private static LyricsResult fetchKuGou(String title, String artist, String album, long durationMs) throws Exception {
        String kw = cleanParens(title) + " - " + cleanParens(artist);
        if (album != null && !album.isEmpty()) kw += " " + album;
        int secs = (int) (durationMs / 1000L);
        String searchUrl = "https://mobileservice.kugou.com/api/v3/search/song?version=9108&plat=0&pagesize=6&showtype=0&keyword=" +
            URLEncoder.encode(kw, "UTF-8");
        String body = httpGet(searchUrl, null);
        String id = "", key = "";
        if (body != null) {
            JSONArray info = new JSONObject(body).optJSONObject("data").optJSONArray("info");
            if (info != null) {
                for (int i = 0; i < info.length(); i++) {
                    JSONObject item = info.optJSONObject(i);
                    int d = item.optInt("duration", -1);
                    if (secs > 0 && d > 0 && Math.abs(d - secs) > 8) continue;
                    String hash = item.optString("hash");
                    if (hash.isEmpty()) continue;
                    String lb = httpGet("https://lyrics.kugou.com/search?ver=1&man=yes&client=pc&hash=" + URLEncoder.encode(hash, "UTF-8"), null);
                    if (lb != null) {
                        JSONArray cands = new JSONObject(lb).optJSONArray("candidates");
                        if (cands != null && cands.length() > 0) {
                            id = cands.optJSONObject(0).optString("id");
                            key = cands.optJSONObject(0).optString("accesskey");
                            break;
                        }
                    }
                }
            }
        }
        if (id.isEmpty()) {
            String lb = httpGet("https://lyrics.kugou.com/search?ver=1&man=yes&client=pc&keyword=" + URLEncoder.encode(kw, "UTF-8") +
                (secs > 0 ? "&duration=" + (secs * 1000) : ""), null);
            if (lb != null) {
                JSONArray cands = new JSONObject(lb).optJSONArray("candidates");
                if (cands != null && cands.length() > 0) {
                    id = cands.optJSONObject(0).optString("id");
                    key = cands.optJSONObject(0).optString("accesskey");
                }
            }
        }
        if (id.isEmpty() || key.isEmpty()) return null;
        String dl = httpGet("https://lyrics.kugou.com/download?fmt=lrc&charset=utf8&client=pc&ver=1&id=" + id + "&accesskey=" + key, null);
        if (dl == null) return null;
        String b64 = new JSONObject(dl).optString("content");
        if (b64.isEmpty()) return null;
        String decoded = new String(Base64.decode(b64, Base64.DEFAULT), StandardCharsets.UTF_8);
        if (decoded.contains("纯音乐") && decoded.contains("欣赏")) return null;
        if (!looksLrc(decoded)) return null;
        return new LyricsResult("KuGou", decoded.trim(), false, true);
    }

    // ---- 9. Megalobiz ----
    private static LyricsResult fetchMegalobiz(String title, String artist) throws Exception {
        String sHtml = httpGet("https://www.megalobiz.com/searchall?qry=" + URLEncoder.encode((artist + " " + title).trim(), "UTF-8"), null);
        if (sHtml == null) return null;
        Matcher lm = Pattern.compile("href=[\"'](/lrc/maker/download/[^\"']+)[\"']", Pattern.CASE_INSENSITIVE).matcher(sHtml);
        if (!lm.find()) return null;
        String page = httpGet("https://www.megalobiz.com" + lm.group(1).replace("&amp;", "&"), null);
        if (page == null) return null;
        Matcher bm = Pattern.compile("id=[\"']lrc_[^\"']*_details[\"'][^>]*>(.*?)</span>", Pattern.CASE_INSENSITIVE | Pattern.DOTALL).matcher(page);
        if (!bm.find()) return null;
        String lrc = decodeEntities(bm.group(1).replaceAll("(?i)<br\\s*/?>", "\n").replaceAll("<[^>]+>", "")).trim();
        return looksLrc(lrc) ? new LyricsResult("Megalobiz", lrc, false, true) : null;
    }

    // ---- 10. Genius ----
    private static LyricsResult fetchGenius(String title, String artist) throws Exception {
        String q = URLEncoder.encode((artist + " " + cleanParens(title)).trim(), "UTF-8");
        String body = httpGet("https://genius.com/api/search/multi?q=" + q, "BitChord");
        if (body == null) return null;
        JSONArray sections = new JSONObject(body).optJSONObject("response").optJSONArray("sections");
        if (sections == null) return null;
        String pageUrl = null;
        for (int i = 0; i < sections.length(); i++) {
            JSONObject sec = sections.optJSONObject(i);
            if ("song".equals(sec.optString("type"))) {
                JSONArray hits = sec.optJSONArray("hits");
                if (hits != null && hits.length() > 0) {
                    pageUrl = hits.optJSONObject(0).optJSONObject("result").optString("url");
                    break;
                }
            }
        }
        if (pageUrl == null || pageUrl.isEmpty()) return null;
        String html = httpGet(pageUrl, "BitChord");
        if (html == null) return null;
        Matcher cm = Pattern.compile("<div[^>]*data-lyrics-container=\"true\"[^>]*>(.*?)</div>", Pattern.CASE_INSENSITIVE | Pattern.DOTALL).matcher(html);
        StringBuilder sb = new StringBuilder();
        while (cm.find()) {
            String block = cm.group(1)
                .replaceAll("(?is)<div[^>]*data-exclude-from-selection=\"true\"[^>]*>.*?</div>", "")
                .replaceAll("(?is)<script[^>]*>.*?</script>", "")
                .replaceAll("(?i)<br\\s*/?>", "\n")
                .replaceAll("(?i)</p>", "\n")
                .replaceAll("<[^>]+>", "");
            sb.append(decodeEntities(block)).append('\n');
        }
        String text = sb.toString().replaceAll("\n{3,}", "\n\n").trim();
        return text.isEmpty() ? null : new LyricsResult("Genius", text, false, false);
    }

    // ---- Shared TTML / QRC / Enhanced LRC Parsers ----
    private static LyricsResult parseProviderPayload(String provider, String raw) {
        if (raw == null || raw.trim().isEmpty()) return null;
        String s = raw.replace("\uFEFF", "").trim();
        if (s.startsWith("{")) {
            try {
                JSONObject o = new JSONObject(s);
                if (o.optBoolean("isError", false) || !o.optString("error", "").isEmpty()) return null;
                for (String k : new String[]{"ttml", "ttmlContent", "lyrics", "lrc", "content", "text", "syncedLyrics", "plainLyrics"}) {
                    String v = o.optString(k, "");
                    if (!v.isEmpty()) { s = v; break; }
                }
            } catch (Exception ignored) {}
        }
        if (s.contains("&lt;tt")) s = decodeEntities(s);
        return parseAnyToResult(provider, s);
    }

    private static LyricsResult parseAnyToResult(String provider, String content) {
        if (content == null || content.trim().isEmpty()) return null;
        String c = content.trim();
        if (c.contains("<tt") || c.contains("http://www.w3.org/ns/ttml")) {
            String lrc = parseTtmlToEnhancedLrc(c);
            if (lrc != null && !lrc.isEmpty()) return new LyricsResult(provider, lrc, looksEnhancedLrc(lrc), looksLrc(lrc));
        }
        String qrc = parseQrcToEnhancedLrc(c);
        if (qrc != null) return new LyricsResult(provider, qrc, true, true);
        if (looksEnhancedLrc(c)) return new LyricsResult(provider, c, true, true);
        if (looksLrc(c)) return new LyricsResult(provider, c, false, true);
        if (c.length() > 15 && !c.startsWith("<")) return new LyricsResult(provider, c, false, false);
        return null;
    }

    static String parseTtmlToEnhancedLrc(String ttml) {
        try {
            DocumentBuilderFactory f = DocumentBuilderFactory.newInstance();
            f.setNamespaceAware(false);
            try { f.setFeature(XMLConstants.FEATURE_SECURE_PROCESSING, true); } catch (Exception ignored) {}
            try { f.setFeature("http://apache.org/xml/features/disallow-doctype-decl", true); } catch (Exception ignored) {}
            Document doc = f.newDocumentBuilder().parse(new InputSource(new StringReader(ttml)));
            NodeList ps = doc.getElementsByTagName("p");
            StringBuilder out = new StringBuilder();
            for (int i = 0; i < ps.getLength(); i++) {
                Element p = (Element) ps.item(i);
                List<Piece> lead = new ArrayList<>();
                collectPieces(p, lead);
                List<WordToken> words = mergePieces(lead);
                if (!words.isEmpty()) {
                    long begin = parseTtmlTime(p.getAttribute("begin"));
                    long at = begin >= 0 ? Math.min(begin, words.get(0).startMs) : words.get(0).startMs;
                    out.append(fmtTag(at));
                    for (int w = 0; w < words.size(); w++) {
                        if (w > 0) out.append(' ');
                        out.append(fmtCue(words.get(w).startMs)).append(words.get(w).text);
                    }
                    out.append('\n');
                } else {
                    String txt = p.getTextContent() == null ? "" : p.getTextContent().trim();
                    long begin = parseTtmlTime(p.getAttribute("begin"));
                    if (!txt.isEmpty() && begin >= 0) out.append(fmtTag(begin)).append(txt).append('\n');
                }
            }
            return out.toString().trim();
        } catch (Exception e) { return null; }
    }

    private static final class Piece {
        final String text; final long startMs; final boolean timed;
        Piece(String text, long startMs, boolean timed) { this.text = text; this.startMs = startMs; this.timed = timed; }
    }
    private static final class WordToken {
        final String text; final long startMs;
        WordToken(String text, long startMs) { this.text = text; this.startMs = startMs; }
    }

    private static void collectPieces(Node node, List<Piece> out) {
        NodeList ch = node.getChildNodes();
        for (int i = 0; i < ch.getLength(); i++) {
            Node n = ch.item(i);
            if (n instanceof Element) {
                Element e = (Element) n;
                String role = attr(e, "ttm:role");
                if ("x-translation".equals(role) || "x-roman".equals(role) || "x-bg".equals(role)) continue;
                long b = parseTtmlTime(e.getAttribute("begin"));
                if (b >= 0 && !hasTimedChild(e)) {
                    out.add(new Piece(e.getTextContent() == null ? "" : e.getTextContent(), b, true));
                } else {
                    collectPieces(e, out);
                }
            } else if (n.getNodeType() == Node.TEXT_NODE) {
                String t = n.getNodeValue();
                if (t != null && !t.isEmpty()) out.add(new Piece(t, -1, false));
            }
        }
    }

    private static List<WordToken> mergePieces(List<Piece> pieces) {
        List<WordToken> words = new ArrayList<>();
        StringBuilder cur = new StringBuilder();
        long start = -1;
        for (Piece p : pieces) {
            if (!p.timed) {
                if (p.text.chars().anyMatch(Character::isWhitespace)) {
                    String trim = p.text.trim();
                    if (!trim.isEmpty() && cur.length() > 0 && Character.isWhitespace(p.text.charAt(0))) {
                        flushWord(words, cur, start); start = -1;
                    }
                    cur.append(trim);
                    if (p.text.length() > 0 && Character.isWhitespace(p.text.charAt(p.text.length() - 1))) {
                        flushWord(words, cur, start); start = -1;
                    }
                } else {
                    cur.append(p.text);
                }
            } else {
                String txt = p.text;
                if (txt.isEmpty()) continue;
                boolean leadingWs = Character.isWhitespace(txt.charAt(0));
                boolean trailingWs = Character.isWhitespace(txt.charAt(txt.length() - 1));
                if (leadingWs && cur.length() > 0) { flushWord(words, cur, start); start = -1; }
                String trimmed = txt.trim();
                if (!trimmed.isEmpty()) {
                    if (start < 0) start = p.startMs;
                    cur.append(trimmed);
                }
                if (trailingWs && cur.length() > 0) { flushWord(words, cur, start); start = -1; }
            }
        }
        flushWord(words, cur, start);
        return words;
    }

    private static void flushWord(List<WordToken> out, StringBuilder cur, long start) {
        String w = cur.toString().trim();
        cur.setLength(0);
        if (!w.isEmpty() && start >= 0) out.add(new WordToken(w, start));
    }

    private static List<WordToken> mergeExplicitSyllables(JSONArray syl) {
        List<WordToken> out = new ArrayList<>();
        StringBuilder cur = new StringBuilder();
        long start = -1;
        for (int i = 0; i < syl.length(); i++) {
            JSONObject s = syl.optJSONObject(i);
            String txt = s.optString("text", "");
            long t = s.optLong("time", -1);
            if (t < 0 || txt.isEmpty()) continue;
            if (Character.isWhitespace(txt.charAt(0)) && cur.length() > 0) { flushWord(out, cur, start); start = -1; }
            String trim = txt.trim();
            if (!trim.isEmpty()) { if (start < 0) start = t; cur.append(trim); }
            if (Character.isWhitespace(txt.charAt(txt.length() - 1)) && cur.length() > 0) { flushWord(out, cur, start); start = -1; }
        }
        flushWord(out, cur, start);
        return out;
    }

    private static String parseQrcToEnhancedLrc(String raw) {
        Pattern lineP = Pattern.compile("^\\[(\\d{1,8}),(\\d{1,8})](.*)$");
        Pattern wordP = Pattern.compile("\\((\\d{1,8}),(\\d{1,8})(?:,\\d+)?\\)([^()]*)");
        StringBuilder out = new StringBuilder();
        boolean any = false;
        for (String line : raw.replace("\r", "").split("\n")) {
            Matcher lm = lineP.matcher(line.trim());
            if (!lm.matches()) continue;
            Matcher wm = wordP.matcher(lm.group(3));
            List<WordToken> tokens = new ArrayList<>();
            StringBuilder cur = new StringBuilder();
            long start = -1;
            while (wm.find()) {
                String txt = decodeEntities(wm.group(3));
                long st = Long.parseLong(wm.group(1));
                if (txt.isEmpty()) continue;
                boolean trailWs = Character.isWhitespace(txt.charAt(txt.length() - 1));
                String trim = txt.trim();
                if (!trim.isEmpty()) { if (start < 0) start = st; cur.append(trim); }
                if (trailWs) { flushWord(tokens, cur, start); start = -1; }
            }
            flushWord(tokens, cur, start);
            if (tokens.isEmpty()) continue;
            any = true;
            long lAt = Math.min(Long.parseLong(lm.group(1)), tokens.get(0).startMs);
            out.append(fmtTag(lAt));
            for (int i = 0; i < tokens.size(); i++) {
                if (i > 0) out.append(' ');
                out.append(fmtCue(tokens.get(i).startMs)).append(tokens.get(i).text);
            }
            out.append('\n');
        }
        return any ? out.toString().trim() : null;
    }

    private static boolean hasTimedChild(Element el) {
        NodeList ch = el.getChildNodes();
        for (int i = 0; i < ch.getLength(); i++) {
            Node n = ch.item(i);
            if (n instanceof Element) {
                Element e = (Element) n;
                if (!e.getAttribute("begin").isEmpty() || hasTimedChild(e)) return true;
            }
        }
        return false;
    }

    private static String attr(Element e, String name) {
        String v = e.getAttribute(name);
        if (!v.isEmpty()) return v;
        String local = name.contains(":") ? name.substring(name.indexOf(':') + 1) : name;
        NamedNodeMap attrs = e.getAttributes();
        for (int i = 0; i < attrs.getLength(); i++) {
            Node a = attrs.item(i);
            if (name.equals(a.getNodeName()) || local.equals(a.getNodeName()) || local.equals(a.getLocalName())) return a.getNodeValue();
        }
        return "";
    }

    private static long parseTtmlTime(String s) {
        if (s == null || s.trim().isEmpty()) return -1;
        s = s.trim();
        if (s.endsWith("s")) return Math.round(Double.parseDouble(s.substring(0, s.length() - 1)) * 1000.0);
        String[] parts = s.split(":");
        if (parts.length == 1) return Math.round(Double.parseDouble(parts[0]) * 1000.0);
        if (parts.length == 2) return Math.round((Double.parseDouble(parts[0]) * 60 + Double.parseDouble(parts[1])) * 1000.0);
        if (parts.length == 3) return Math.round((Double.parseDouble(parts[0]) * 3600 + Double.parseDouble(parts[1]) * 60 + Double.parseDouble(parts[2])) * 1000.0);
        return -1;
    }

    private static String fmtTag(long ms) {
        long m = ms / 60000L; double s = (ms % 60000L) / 1000.0;
        return String.format(Locale.US, "[%02d:%06.3f]", m, s);
    }
    private static String fmtCue(long ms) {
        long m = ms / 60000L; double s = (ms % 60000L) / 1000.0;
        return String.format(Locale.US, "<%02d:%06.3f>", m, s);
    }
    private static boolean looksLrc(String s) { return Pattern.compile("\\[\\d{1,3}:\\d{2}[.:]\\d{2,3}]").matcher(s).find(); }
    private static boolean looksEnhancedLrc(String s) { return Pattern.compile("<\\d{1,3}:\\d{2}[.:]\\d{2,3}>").matcher(s).find(); }

    private static String httpGet(String url, String ua) {
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL(url).openConnection();
            c.setConnectTimeout(5500); c.setReadTimeout(7500);
            c.setRequestProperty("User-Agent", ua != null ? ua : PlayerClient.WEB_USER_AGENT);
            if (c.getResponseCode() != 200) return null;
            try (InputStream in = c.getInputStream(); ByteArrayOutputStream out = new ByteArrayOutputStream()) {
                byte[] buf = new byte[16384]; int n;
                while ((n = in.read(buf)) != -1) out.write(buf, 0, n);
                return out.toString("UTF-8");
            }
        } catch (Exception e) { return null; }
        finally { if (c != null) c.disconnect(); }
    }

    private static String decodeEntities(String t) {
        if (t == null || t.indexOf('&') < 0) return t;
        t = t.replace("&#x27;", "'").replace("&#39;", "'").replace("&apos;", "'")
             .replace("&quot;", "\"").replace("&nbsp;", " ").replace("&lt;", "<").replace("&gt;", ">");
        Matcher mx = Pattern.compile("&#x([0-9a-fA-F]+);").matcher(t);
        StringBuffer sb = new StringBuffer();
        while (mx.find()) {
            try { mx.appendReplacement(sb, Matcher.quoteReplacement(new String(Character.toChars(Integer.parseInt(mx.group(1), 16))))); }
            catch (Exception ignored) {}
        }
        mx.appendTail(sb);
        return sb.toString().replace("&amp;", "&");
    }

    private static String cleanTitleForSearch(String t) {
        if (t == null) return "";
        return t.replaceAll("(?i)\\s*[\\[(](?:official|lyrics?|audio|video|hd|4k|visualizer)[^)\\]]*[\\])]", "").trim();
    }
    private static String cleanArtistForSearch(String a) {
        if (a == null) return "";
        return a.split(",|;|&| feat\\.? | ft\\.? ")[0].trim();
    }
    private static String cleanParens(String s) {
        return (s == null ? "" : s).replaceAll("[(（].*?[)）]", "").trim();
    }
    private static final Pattern BRACKETED = Pattern.compile("[(\\[][^)\\]]*[)\\]]");
    private static final Set<String> VER_WORDS = new HashSet<>(Arrays.asList(
        "live","remix","remixed","mix","acoustic","unplugged","instrumental","karaoke","acapella","demo","edit","version","cover","sped","slowed","reverb","nightcore","lofi","orchestral","extended"
    ));
    private static String coreOf(String t) {
        String s = BRACKETED.matcher(t == null ? "" : t).replaceAll(" ");
        int d = s.indexOf(" - ");
        if (d > 0) s = s.substring(0, d);
        String n = norm(s);
        return n.isEmpty() ? norm(t) : n;
    }
    private static Set<String> versionWords(String t) {
        Set<String> out = new HashSet<>();
        Matcher m = BRACKETED.matcher(t == null ? "" : t);
        StringBuilder sb = new StringBuilder();
        while (m.find()) sb.append(' ').append(m.group());
        if (t != null && t.contains(" - ")) sb.append(' ').append(t.substring(t.indexOf(" - ") + 3));
        for (String w : norm(sb.toString()).split(" ")) if (VER_WORDS.contains(w)) out.add(w);
        return out;
    }
    private static Set<String> artistsOf(String a) {
        Set<String> out = new HashSet<>();
        if (a == null) return out;
        for (String p : a.split("(?i)\\s*(?:,|&|;|/|\\band\\b|\\bx\\b|\\bwith\\b|feat\\.?|ft\\.?)\\s*")) {
            String n = norm(p);
            if (!n.isEmpty()) out.add(n);
        }
        return out;
    }
    private static boolean sharesAny(Set<String> a, Set<String> b) {
        for (String x : a) if (b.contains(x)) return true;
        return false;
    }
    private static String norm(String s) {
        if (s == null) return "";
        String n = Normalizer.normalize(s, Normalizer.Form.NFD).replaceAll("\\p{Mn}+", "").toLowerCase(Locale.ROOT);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < n.length(); i++) sb.append(Character.isLetterOrDigit(n.charAt(i)) ? n.charAt(i) : ' ');
        return sb.toString().replaceAll("\\s+", " ").trim();
    }
}
