package com.sonora.music;

import android.net.Uri;
import android.os.SystemClock;
import android.util.Log;
import android.webkit.CookieManager;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.FutureTask;
import org.json.*;

/**
 * BitChord-style YouTube Music stream resolver:
 * 1. Walks InnerTube player clients (VISIONOS -> VISIONOS_0_1 -> IOS -> ANDROID_VR -> ... -> WEB_REMIX).
 * 2. Selects best audio stream matching bitrate ceiling (Wi-Fi vs Cellular / low data).
 * 3. Probes a chunk past the 1 MiB auth boundary with exact PlayerClient media headers before returning.
 */
final class YouTubeStreamResolver {
    private static final String TAG = "SonoraStream";
    private static final long URL_TTL_MS = 45 * 60 * 1000L;
    private static final long UNPLAYABLE_TTL_MS = 10 * 60 * 1000L;
    private static final long AUTH_BOUNDARY_BYTES = 1024L * 1024L;
    private static final int PROBE_READ_BYTES = 16 * 1024;

    static final class Resolved {
        final String url;
        final Map<String, String> headers;
        final int kbps;
        final String mimeType;
        final String codecLabel;
        final double loudnessDb;
        final long contentLength;
        final String sourceName;

        Resolved(String url, Map<String, String> headers, int kbps, String mimeType,
                 String codecLabel, double loudnessDb, long contentLength, String sourceName) {
            this.url = url;
            this.headers = headers;
            this.kbps = kbps;
            this.mimeType = mimeType;
            this.codecLabel = codecLabel;
            this.loudnessDb = loudnessDb;
            this.contentLength = contentLength;
            this.sourceName = sourceName;
        }
    }

    private static final class CachedEntry {
        final Resolved stream;
        final long at;
        CachedEntry(Resolved stream, long at) { this.stream = stream; this.at = at; }
    }

    private static final class Unplayable {
        final String reason;
        final long at;
        Unplayable(String reason, long at) { this.reason = reason; this.at = at; }
    }

    private static final Map<String, CachedEntry> recent = new ConcurrentHashMap<>();
    private static final Map<String, Unplayable> unplayable = new ConcurrentHashMap<>();
    private static final Map<String, FutureTask<Resolved>> inFlight = new ConcurrentHashMap<>();
    private static volatile String cachedVisitorData = "";
    private static volatile long visitorFetchedAt = 0L;
    private static final long VISITOR_TTL_MS = 20 * 60 * 1000L;

    static void invalidate(String videoId) {
        if (videoId == null) return;
        for (String key : new ArrayList<>(recent.keySet())) {
            if (key.startsWith(videoId + "|")) recent.remove(key);
        }
    }

    static Resolved resolve(String videoId, int maxKbps, boolean preferM4a, String region, String hl) throws IOException {
        String cacheKey = videoId + "|" + maxKbps + "|" + (preferM4a ? "m4a" : "any");
        CachedEntry ce = recent.get(cacheKey);
        long now = SystemClock.elapsedRealtime();
        if (ce != null && now - ce.at < URL_TTL_MS) return ce.stream;

        Unplayable bad = unplayable.get(videoId);
        if (bad != null && now - bad.at < UNPLAYABLE_TTL_MS) {
            throw new IOException(bad.reason);
        }

        // One resolve per track at a time, like BitChord's coalescedResolve:
        // playback and prefetch asking for the same track share one walk instead
        // of doubling the player requests YouTube sees.
        final String key = cacheKey;
        FutureTask<Resolved> task = new FutureTask<>(() -> resolveUncached(videoId, maxKbps, preferM4a, region, hl, key));
        FutureTask<Resolved> running = inFlight.putIfAbsent(cacheKey, task);
        if (running == null) {
            running = task;
            try {
                task.run();
            } finally {
                inFlight.remove(cacheKey, task);
            }
        }
        try {
            return running.get();
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw new IOException("Resolve interrupted", e);
        } catch (java.util.concurrent.ExecutionException e) {
            Throwable cause = e.getCause();
            if (cause instanceof IOException) throw (IOException) cause;
            if (cause instanceof RuntimeException) throw (RuntimeException) cause;
            if (cause instanceof Error) throw (Error) cause;
            throw new IOException(cause == null ? "Resolve failed" : cause.getMessage(), cause);
        }
    }

    private static Resolved resolveUncached(String videoId, int maxKbps, boolean preferM4a,
                                             String region, String hl, String cacheKey) throws IOException {
        // Keep a fresh anonymous visitorData session: the working direct-stream
        // clients (VISIONOS) bind their URLs to it, and stale/absent visitor
        // context yields throttled or bot-gated responses.
        try { ensureVisitorData(region, hl); } catch (Exception ignored) {}

        PlayerClient[] cascade = {
            PlayerClient.VISIONOS,
            PlayerClient.VISIONOS_0_1,
            PlayerClient.IOS_PROG,
            PlayerClient.ANDROID_VR,
            PlayerClient.ANDROID_MUSIC,
            PlayerClient.WEB_REMIX,
            PlayerClient.ANDROID_PROG,
            PlayerClient.TVHTML5
        };

        String lastReason = "Stream temporarily unavailable";
        boolean sawBotGate = false;
        boolean permanentFail = false;

        String webPot = Playback.getCapturedPoToken();
        PoTokenMinter.Pair fastPot = (webPot != null && !webPot.isEmpty()) ? new PoTokenMinter.Pair(webPot, webPot) : null;

        // First try fast direct cascade (plus ciphered WEB_REMIX using any warm web PoToken)
        for (PlayerClient cli : cascade) {
            if(Thread.currentThread().isInterrupted())throw new IOException("Cancelled");
            try {
                PoTokenMinter.Pair usePot = (cli.origin != null && fastPot != null) ? fastPot : null;
                Resolved hit = tryClient(cli, videoId, maxKbps, preferM4a, region, hl, usePot);
                if (hit != null) {
                    cacheResolved(cacheKey, hit);
                    return hit;
                }
            } catch (BotGateException bg) {
                sawBotGate = true;
                lastReason = bg.getMessage();
            } catch (PermanentException pe) {
                permanentFail = true;
                lastReason = pe.getMessage();
            } catch (Exception e) {
                lastReason = e.getMessage() != null ? e.getMessage() : lastReason;
                Log.w(TAG, cli.clientName + " failed for " + videoId + ": " + lastReason);
            }
        }

        // Second pass: mint fresh BotGuard PoToken and try ciphered/progressive clients (handles both bot-gates and SABR-only responses)
        try {
            ensureVisitorData(region, hl);
            PoTokenMinter.Pair pot = PoTokenMinter.mint(videoId, cachedVisitorData);
            if (pot == null && fastPot != null) pot = fastPot;
            if (pot != null) {
                PlayerClient[] potCascade = {
                    PlayerClient.WEB_REMIX,
                    PlayerClient.TVHTML5,
                    PlayerClient.IOS_PROG,
                    PlayerClient.ANDROID_PROG,
                    PlayerClient.WEB,
                    PlayerClient.ANDROID_VR
                };
                for (PlayerClient cli : potCascade) {
                    try {
                        Resolved hit = tryClient(cli, videoId, maxKbps, preferM4a, region, hl, pot);
                        if (hit != null) {
                            cacheResolved(cacheKey, hit);
                            return hit;
                        }
                    } catch (Exception e) {
                        Log.w(TAG, "PoT " + cli.clientName + " failed: " + e.getMessage());
                    }
                }
            }
        } catch (Exception ignored) {}

        if (permanentFail && !sawBotGate) {
            if (unplayable.size() > 64) unplayable.clear();
            unplayable.put(videoId, new Unplayable(lastReason, SystemClock.elapsedRealtime()));
        }
        throw new IOException(sawBotGate ? "Could not resolve direct stream cleanly" : lastReason);
    }

    private static final class BotGateException extends IOException { BotGateException(String m) { super(m); } }
    private static final class PermanentException extends IOException { PermanentException(String m) { super(m); } }

    private static void cacheResolved(String cacheKey, Resolved r) {
        if (recent.size() > 48) recent.clear();
        recent.put(cacheKey, new CachedEntry(r, SystemClock.elapsedRealtime()));
    }

    private static Resolved tryClient(PlayerClient cli, String videoId, int maxKbps, boolean preferM4a,
                                      String region, String hl, PoTokenMinter.Pair pot) throws Exception {
        JSONObject data = fetchPlayerJson(cli, videoId, region, hl, pot);
        JSONObject ps = data.optJSONObject("playabilityStatus");
        String status = ps == null ? "" : ps.optString("status");
        if ("LOGIN_REQUIRED".equals(status) || "UNPLAYABLE".equals(status) || "ERROR".equals(status)) {
            String reason = ps.optString("reason", status);
            Log.w(TAG, cli.clientName + " " + videoId + " status=" + status + " " + reason);
            if ("LOGIN_REQUIRED".equals(status) || reason.toLowerCase(Locale.ROOT).contains("bot")) {
                throw new BotGateException(reason);
            }
            if ("ERROR".equals(status) || reason.toLowerCase(Locale.ROOT).contains("unavailable")) {
                throw new PermanentException(reason);
            }
            return null;
        }
        List<Candidate> candidates = extractAudioCandidates(data, cli);
        if (candidates.isEmpty()) return null;

        Candidate best = pickCandidate(candidates, maxKbps, preferM4a);
        List<Candidate> ordered = new ArrayList<>();
        if (best != null) ordered.add(best);
        for (Candidate c : candidates) {
            if (c != best && !ordered.contains(c)) {
                ordered.add(c);
                if (ordered.size() >= 2) break;
            }
        }

        for (Candidate cand : ordered) {
            if (Thread.currentThread().isInterrupted()) throw new IOException("Cancelled");
            List<String> urlsToTry = new ArrayList<>();
            if (pot != null) {
                if (pot.streamingPoToken != null && !pot.streamingPoToken.isEmpty()) {
                    urlsToTry.add(appendPot(cand.url, pot.streamingPoToken));
                }
                if (pot.playerPoToken != null && !pot.playerPoToken.isEmpty()
                        && !pot.playerPoToken.equals(pot.streamingPoToken)) {
                    urlsToTry.add(appendPot(cand.url, pot.playerPoToken));
                }
            }
            if (urlsToTry.isEmpty()) urlsToTry.add(cand.url);
            for (String targetUrl : urlsToTry) {
                Map<String, String> hdrs = PlayerClient.forStreamUrl(targetUrl).mediaHeaders();
                if (probeUrl(targetUrl, hdrs, cand.clen)) {
                    String codec = cand.mimeType.contains("opus") ? "Opus"
                        : cand.mimeType.contains("mp4") || cand.mimeType.contains("aac") ? "AAC" : "Audio";
                    Log.i(TAG, "Resolved " + videoId + " via " + cli.clientName + (pot != null ? "+PoT" : "") + " @ " + cand.kbps + "kbps");
                    return new Resolved(targetUrl, hdrs, cand.kbps, cand.mimeType,
                        codec + " " + cand.kbps + " kbps", cand.loudnessDb, cand.clen, "YouTube (" + cli.clientName + ")");
                }
            }
        }
        return null;
    }

    private static String appendPot(String url, String pot) throws Exception {
        if (pot == null || pot.isEmpty() || url.contains("&pot=") || url.contains("?pot=")) return url;
        return url + (url.contains("?") ? "&" : "?") + "pot=" + URLEncoder.encode(pot, "UTF-8");
    }

    private static void ensureVisitorData(String region, String hl) {
        long now = SystemClock.elapsedRealtime();
        if (!cachedVisitorData.isEmpty() && now - visitorFetchedAt < VISITOR_TTL_MS) return;
        try {
            fetchVisitorData(region, hl);
        } catch (Exception e) {
            Log.w(TAG, "visitor_id fetch failed: " + e.getMessage());
        }
        if (cachedVisitorData.isEmpty()) {
            try {
                fetchPlayerJson(PlayerClient.WEB_REMIX, "dQw4w9WgXcQ", region, hl, null);
            } catch (Exception e) { Log.w(TAG, "fallback visitor fetch failed: " + e.getMessage()); }
        }
        if (cachedVisitorData.isEmpty()) Log.w(TAG, "NO visitorData available");
    }

    /** Same anonymous session bootstrap InnerTubeX uses before player requests. */
    private static void fetchVisitorData(String region, String hl) throws Exception {
        String host = "https://music.youtube.com";
        JSONObject client = new JSONObject()
            .put("clientName", PlayerClient.WEB_REMIX.clientName)
            .put("clientVersion", PlayerClient.WEB_REMIX.clientVersion)
            .put("hl", hl != null && !hl.isEmpty() ? hl : "en");
        if (region != null && !region.isEmpty() && !"ZZ".equals(region)) client.put("gl", region);
        JSONObject body = new JSONObject().put("context",
            new JSONObject().put("client", client).put("user", new JSONObject()));
        HttpURLConnection conn = (HttpURLConnection) new URL(host + "/youtubei/v1/visitor_id?alt=json").openConnection();
        try {
            conn.setRequestMethod("POST");
            conn.setConnectTimeout(5000);
            conn.setReadTimeout(6000);
            conn.setDoOutput(true);
            conn.setRequestProperty("Content-Type", "application/json");
            conn.setRequestProperty("User-Agent", PlayerClient.VISIONOS.userAgent);
            conn.setRequestProperty("Origin", host);
            conn.setRequestProperty("X-Origin", host);
            conn.setRequestProperty("Referer", host + "/");
            conn.setRequestProperty("X-Goog-Api-Format-Version", "1");
            conn.setRequestProperty("X-YouTube-Client-Name", PlayerClient.WEB_REMIX.clientId);
            conn.setRequestProperty("X-YouTube-Client-Version", PlayerClient.WEB_REMIX.clientVersion);
            conn.setRequestProperty("Accept-Language", "en-US,en;q=0.9");
            try (OutputStream out = conn.getOutputStream()) {
                out.write(body.toString().getBytes("UTF-8"));
            }
            if (conn.getResponseCode() != 200) throw new IOException("HTTP " + conn.getResponseCode());
            JSONObject json = new JSONObject(readUtf8(conn.getInputStream()));
            JSONObject rc = json.optJSONObject("responseContext");
            String v = rc == null ? "" : rc.optString("visitorData", "");
            Log.i(TAG, "visitor_id fetched len=" + v.length());
            if (!v.isEmpty()) {
                cachedVisitorData = v;
                visitorFetchedAt = SystemClock.elapsedRealtime();
            }
        } finally {
            conn.disconnect();
        }
    }

    private static final class Candidate {
        final String url;
        final int kbps;
        final String mimeType;
        final long clen;
        final double loudnessDb;
        Candidate(String url, int kbps, String mimeType, long clen, double loudnessDb) {
            this.url = url; this.kbps = kbps; this.mimeType = mimeType; this.clen = clen; this.loudnessDb = loudnessDb;
        }
    }

    private static JSONObject fetchPlayerJson(PlayerClient cli, String videoId, String region, String hl, PoTokenMinter.Pair pot) throws Exception {
        String host = cli.useMusicPlayerEndpoint ? "https://music.youtube.com" : "https://www.youtube.com";
        String url = host + "/youtubei/v1/player?prettyPrint=false";
        JSONObject client = new JSONObject();
        client.put("clientName", cli.clientName);
        client.put("clientVersion", cli.clientVersion);
        if (cli.deviceMake != null) client.put("deviceMake", cli.deviceMake);
        if (cli.deviceModel != null) client.put("deviceModel", cli.deviceModel);
        if (cli.osName != null) client.put("osName", cli.osName);
        if (cli.osVersion != null) client.put("osVersion", cli.osVersion);
        if (cli.platform != null) client.put("platform", cli.platform);
        if (cli.androidSdk > 0) client.put("androidSdkVersion", cli.androidSdk);
        client.put("hl", hl != null && !hl.isEmpty() ? hl : "en");
        if (region != null && !region.isEmpty() && !"ZZ".equals(region)) client.put("gl", region);
        if (!cachedVisitorData.isEmpty()) client.put("visitorData", cachedVisitorData);

        JSONObject context = new JSONObject().put("client", client).put("user", new JSONObject());
        if ("TVHTML5".equals(cli.clientName)) {
            context.put("thirdParty", new JSONObject().put("embedUrl", "https://www.youtube.com/"));
        }
        JSONObject body = new JSONObject()
            .put("context", context)
            .put("videoId", videoId)
            .put("playlistId", "RDAMVM" + videoId)
            .put("contentCheckOk", true)
            .put("racyCheckOk", true);
        if (cli == PlayerClient.VISIONOS) {
            body.put("playbackContext", new JSONObject().put("contentPlaybackContext", new JSONObject()));
        } else if ("WEB_REMIX".equals(cli.clientName)) {
            JSONObject cpc = new JSONObject().put("html5Preference", "HTML5_PREF_WANTS")
                .put("signatureTimestamp", YouTubeCipherSolver.getSts());
            body.put("playbackContext", new JSONObject().put("contentPlaybackContext", cpc));
        } else if (cli.origin != null && !cli.useMusicPlayerEndpoint) {
            JSONObject cpc = new JSONObject().put("html5Preference", "HTML5_PREF_WANTS")
                .put("signatureTimestamp", YouTubeCipherSolver.getSts());
            body.put("playbackContext", new JSONObject().put("contentPlaybackContext", cpc));
        }
        if (pot != null && pot.playerPoToken != null) {
            body.put("serviceIntegrityDimensions", new JSONObject().put("poToken", pot.playerPoToken));
        }

        HttpURLConnection conn = (HttpURLConnection) new URL(url).openConnection();
        try {
            conn.setRequestMethod("POST");
            conn.setConnectTimeout(6000);
            conn.setReadTimeout(8000);
            conn.setDoOutput(true);
            conn.setRequestProperty("Content-Type", "application/json");
            conn.setRequestProperty("User-Agent", cli.userAgent);
            // Signed-out InnerTube session: a constant consent cookie. Never mix
            // WebView cookies (different visitor/session) with this fresh visitorData.
            conn.setRequestProperty("Cookie", "SOCS=CAI");
            conn.setRequestProperty("Origin", host);
            conn.setRequestProperty("X-Origin", host);
            conn.setRequestProperty("Referer", host + "/");
            conn.setRequestProperty("X-Goog-Api-Format-Version", "1");
            conn.setRequestProperty("X-YouTube-Client-Name", cli.clientId);
            conn.setRequestProperty("X-YouTube-Client-Version", cli.clientVersion);
            conn.setRequestProperty("Accept-Language", (hl != null && !hl.isEmpty() ? hl : "en") + ",en;q=0.9");
            if (!cachedVisitorData.isEmpty()) conn.setRequestProperty("X-Goog-Visitor-Id", cachedVisitorData);
            try (OutputStream out = conn.getOutputStream()) {
                out.write(body.toString().getBytes("UTF-8"));
            }
            int code = conn.getResponseCode();
            if (code != 200) {
                String detail = "";
                try {
                    InputStream err = conn.getErrorStream();
                    if (err != null) detail = readUtf8(err);
                } catch (Exception ignored) {}
                Log.w(TAG, cli.clientName + " HTTP " + code + " for " + videoId + " body=" + detail.substring(0, Math.min(240, detail.length())));
                throw new IOException("HTTP " + code);
            }
            String text = readUtf8(conn.getInputStream());
            JSONObject json = new JSONObject(text);
            JSONObject rc = json.optJSONObject("responseContext");
            if (rc != null && !rc.optString("visitorData").isEmpty()) {
                cachedVisitorData = rc.optString("visitorData");
                visitorFetchedAt = SystemClock.elapsedRealtime();
            }
            return json;
        } finally {
            conn.disconnect();
        }
    }

    private static List<Candidate> extractAudioCandidates(JSONObject data, PlayerClient cli) {
        List<Candidate> out = new ArrayList<>();
        JSONObject sd = data.optJSONObject("streamingData");
        if (sd == null) return out;
        double loudnessDb = 0;
        JSONObject ac = data.optJSONObject("playerConfig");
        if (ac != null) {
            JSONObject audioCfg = ac.optJSONObject("audioConfig");
            if (audioCfg != null) loudnessDb = audioCfg.optDouble("loudnessDb", 0);
        }
        List<JSONObject> rawFormats = new ArrayList<>();
        JSONArray adaptive = sd.optJSONArray("adaptiveFormats");
        if (adaptive != null) {
            for (int i = 0; i < adaptive.length(); i++) {
                JSONObject f = adaptive.optJSONObject(i);
                if (f != null && f.optString("mimeType").toLowerCase(Locale.ROOT).startsWith("audio/")) rawFormats.add(f);
            }
        }
        if (rawFormats.isEmpty()) {
            JSONArray formats = sd.optJSONArray("formats");
            if (formats != null) {
                for (int i = 0; i < formats.length(); i++) {
                    JSONObject f = formats.optJSONObject(i);
                    if (f != null) rawFormats.add(f);
                }
            }
        }
        if (rawFormats.isEmpty()) return out;

        List<YouTubeCipherSolver.CipherItem> cipherBatch = new ArrayList<>();
        List<Integer> cipherIndices = new ArrayList<>();
        List<Integer> kbpsList = new ArrayList<>();
        List<String> mimeList = new ArrayList<>();
        List<Long> clenList = new ArrayList<>();
        List<String> resolvedUrls = new ArrayList<>();

        for (JSONObject f : rawFormats) {
            String u = f.optString("url");
            String s = "", sp = "sig";
            if (u.isEmpty()) {
                String sc = f.optString("signatureCipher");
                if (sc.isEmpty()) sc = f.optString("cipher");
                if (sc.isEmpty()) continue;
                Map<String, String> kv = parseQueryMap(sc);
                u = kv.getOrDefault("url", "");
                s = kv.getOrDefault("s", "");
                sp = kv.getOrDefault("sp", "sig");
                if (u.isEmpty()) continue;
            }
            String mime = f.optString("mimeType", "audio/mp4").toLowerCase(Locale.ROOT);
            int kbps = Math.max(32, f.optInt("averageBitrate", f.optInt("bitrate", 128000)) / 1000);
            long clen = parseClen(u, f.optLong("contentLength", -1L));
            int idx = resolvedUrls.size();
            resolvedUrls.add(u);
            kbpsList.add(kbps);
            mimeList.add(mime);
            clenList.add(clen);
            if (!s.isEmpty() || u.contains("n=")) {
                cipherBatch.add(new YouTubeCipherSolver.CipherItem(u, s, sp));
                cipherIndices.add(idx);
            }
        }
        if (!cipherBatch.isEmpty()) {
            List<String> solved = YouTubeCipherSolver.decipher(cipherBatch);
            for (int i = 0; i < Math.min(cipherIndices.size(), solved.size()); i++) {
                resolvedUrls.set(cipherIndices.get(i), solved.get(i));
            }
        }
        for (int i = 0; i < resolvedUrls.size(); i++) {
            String u = resolvedUrls.get(i);
            if (u != null && !u.isEmpty() && (!u.contains("&sp=") || u.contains("&sig=") || u.contains("&lsig="))) {
                out.add(new Candidate(u, kbpsList.get(i), mimeList.get(i), clenList.get(i), loudnessDb));
            }
        }
        out.sort((a, b) -> Integer.compare(b.kbps, a.kbps));
        return out;
    }

    private static Map<String, String> parseQueryMap(String qs) {
        Map<String, String> map = new LinkedHashMap<>();
        if (qs == null || qs.isEmpty()) return map;
        for (String pair : qs.split("&")) {
            int eq = pair.indexOf('=');
            if (eq <= 0) continue;
            try {
                String k = java.net.URLDecoder.decode(pair.substring(0, eq), "UTF-8");
                String v = java.net.URLDecoder.decode(pair.substring(eq + 1), "UTF-8");
                map.put(k, v);
            } catch (Exception ignored) {}
        }
        return map;
    }

    private static Candidate pickCandidate(List<Candidate> candidates, int maxKbps, boolean preferM4a) {
        List<Candidate> pool = candidates;
        if (preferM4a) {
            List<Candidate> m4a = new ArrayList<>();
            for (Candidate c : candidates) if (c.mimeType.contains("mp4")) m4a.add(c);
            if (!m4a.isEmpty()) pool = m4a;
        }
        Candidate bestUnder = null;
        for (Candidate c : pool) {
            if (c.kbps <= maxKbps && (bestUnder == null || c.kbps > bestUnder.kbps)) bestUnder = c;
        }
        if (bestUnder != null) return bestUnder;
        Candidate lowest = null;
        for (Candidate c : pool) {
            if (lowest == null || c.kbps < lowest.kbps) lowest = c;
        }
        return lowest;
    }

    /**
     * BitChord's probe: verifies a range past 1 MiB responds 200..299/416 with audio bytes
     * so URLs that return 403 after the first megabyte or HTML error pages are rejected immediately.
     */
    static boolean probeUrl(String url, Map<String, String> headers, long knownLen) {
        HttpURLConnection conn = null;
        try {
            long clen = parseClen(url, knownLen);
            long start = (clen > AUTH_BOUNDARY_BYTES + PROBE_READ_BYTES) ? AUTH_BOUNDARY_BYTES : 0L;
            long window = PlayerClient.rangeBytesFor(url);
            String range;
            if (clen > 0) {
                long end = Math.min(clen - 1, start + window - 1);
                range = "bytes=" + start + "-" + end;
            } else {
                range = "bytes=" + start + "-" + (start + window - 1);
            }
            conn = (HttpURLConnection) new URL(url).openConnection();
            conn.setConnectTimeout(4500);
            conn.setReadTimeout(5500);
            conn.setRequestProperty("Accept-Encoding", "identity");
            conn.setRequestProperty("Range", range);
            if (headers != null) {
                for (Map.Entry<String, String> e : headers.entrySet()) {
                    conn.setRequestProperty(e.getKey(), e.getValue());
                }
            }
            int code = conn.getResponseCode();
            if ((code < 200 || code >= 300) && code != 416) {
                Log.w(TAG, "probe refused HTTP " + code + " for " + Uri.parse(url).getHost());
                return false;
            }
            String ctype = conn.getContentType();
            if (ctype != null && (ctype.startsWith("text/") || ctype.contains("html") || ctype.contains("json"))) {
                return false;
            }
            try (InputStream in = conn.getInputStream()) {
                byte[] buf = new byte[4096];
                int totalRead = 0, n;
                while (totalRead < PROBE_READ_BYTES && (n = in.read(buf)) != -1) {
                    totalRead += n;
                }
                return totalRead > 0;
            }
        } catch (Exception e) {
            Log.w(TAG, "probe failed: " + e.getMessage());
            return false;
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    static long parseClen(String url, long fallback) {
        try {
            String s = Uri.parse(url).getQueryParameter("clen");
            if (s != null && !s.isEmpty()) return Long.parseLong(s);
        } catch (Exception ignored) {}
        return fallback;
    }

    private static String readUtf8(InputStream in) throws IOException {
        try (InputStream src = in; ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] buf = new byte[16384];
            int n;
            while ((n = src.read(buf)) != -1) out.write(buf, 0, n);
            return out.toString("UTF-8");
        }
    }
}
