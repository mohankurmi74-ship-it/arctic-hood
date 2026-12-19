package com.sonora.music;

import android.content.Context;
import android.os.*;
import android.util.Log;
import android.webkit.*;
import java.io.*;
import java.net.*;
import java.text.Normalizer;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import org.json.*;

/**
 * Sandboxed Spine-module executor & TrackMatcher for Hi-Res lossless audio (FLAC/ALAC).
 * Executes configured module-index JS plugins (searchTracks / getTrackStreamUrl) inside an isolated
 * offscreen WebView with Java-backed HTTP fetch, falling back cleanly to YouTube Music if unavailable.
 */
final class ModuleEngine {
    private static final String TAG = "SonoraModule";
    private static final long INDEX_TTL_MS = 10 * 60 * 1000L;
    private static final long SEARCH_TTL_MS = 10 * 60 * 1000L;
    private static final long STREAM_TTL_MS = 5 * 60 * 1000L;

    private static volatile Context appCtx;
    private static volatile WebView engineView;
    private static final Handler main = new Handler(Looper.getMainLooper());
    private static final ExecutorService netPool = Executors.newCachedThreadPool();
    private static final Map<String, CompletableFuture<String>> pendingJs = new ConcurrentHashMap<>();
    private static final Map<String, String> baseUrls = new ConcurrentHashMap<>();
    private static final Map<String, List<ModuleDesc>> indexCache = new ConcurrentHashMap<>();
    private static final Map<String, Long> indexTimes = new ConcurrentHashMap<>();
    private static final Map<String, String> moduleCodeCache = new ConcurrentHashMap<>();
    private static final Set<String> loadedInVm = ConcurrentHashMap.newKeySet();
    private static final Map<String, CacheVal> searchCache = new ConcurrentHashMap<>();
    private static final Map<String, CacheVal> streamCache = new ConcurrentHashMap<>();
    private static int seqGen;

    private static final class CacheVal {
        final String data; final long at;
        CacheVal(String d) { data = d; at = SystemClock.elapsedRealtime(); }
    }

    static final class ModuleDesc {
        final String id, name, download, baseUrl;
        final List<String> tags;
        ModuleDesc(String id, String name, String download, String baseUrl, List<String> tags) {
            this.id = id; this.name = name; this.download = download; this.baseUrl = baseUrl; this.tags = tags;
        }
        boolean isLossless() {
            for (String t : tags) {
                String u = t.toUpperCase(Locale.ROOT);
                if (u.contains("LOSSLESS") || u.contains("HI-RES") || u.contains("FLAC") || u.contains("ALAC")) return true;
            }
            return false;
        }
    }

    static void init(Context ctx) {
        if (appCtx == null) appCtx = ctx.getApplicationContext();
    }

    static void clearCache() {
        indexCache.clear(); indexTimes.clear(); moduleCodeCache.clear();
        loadedInVm.clear(); searchCache.clear(); streamCache.clear();
    }

    private static void ensureVm() {
        if (engineView != null || appCtx == null) return;
        CompletableFuture<Void> ready = new CompletableFuture<>();
        main.post(() -> {
            if (engineView != null) { ready.complete(null); return; }
            WebView w = new WebView(appCtx);
            WebSettings s = w.getSettings();
            s.setJavaScriptEnabled(true);
            s.setDomStorageEnabled(false);
            s.setAllowFileAccess(false);
            s.setAllowContentAccess(false);
            w.addJavascriptInterface(new ModHostBridge(), "__sonoraMod");
            w.setWebViewClient(new WebViewClient() {
                @Override public void onPageFinished(WebView view, String url) {
                    injectRuntime(view);
                    ready.complete(null);
                }
            });
            w.loadDataWithBaseURL("https://sonora-modules.invalid/", "<!doctype html><html><body></body></html>", "text/html", "UTF-8", null);
            engineView = w;
        });
        try { ready.get(5, TimeUnit.SECONDS); } catch (Exception ignored) {}
    }

    private static void injectRuntime(WebView w) {
        String runtime =
            "(function(){" +
            "if(window.__modReady)return; window.__modReady=true;" +
            "window.__mods={}; window.__httpPending={}; window.__httpSeq=0;" +
            "window.__httpDone=function(id,ok,status,body,err){var p=window.__httpPending[id];if(!p)return;delete window.__httpPending[id];if(err)p.reject(new Error(err));else p.resolve({ok:ok,status:status,statusText:ok?'OK':'Error',json:function(){return JSON.parse(body);},text:function(){return body;},clone:function(){return this;},headers:{get:function(){return null;}}});};" +
            "window.__modFetch=function(modId,url,opts){return new Promise(function(resolve,reject){var id=String(++window.__httpSeq);window.__httpPending[id]={resolve:resolve,reject:reject};var m=(opts&&opts.method)||'GET';var h='{}';if(opts&&opts.headers){try{h=typeof opts.headers==='string'?opts.headers:JSON.stringify(opts.headers);}catch(e){}}var b=null;if(opts&&opts.body!=null)b=typeof opts.body==='string'?opts.body:JSON.stringify(opts.body);__sonoraMod.http(id,modId,String(url),m,h,b);});};" +
            "window.__loadMod=function(modId,code){try{" +
            "var module={exports:{}};var exports=module.exports;var self={};" +
            "var fetch=function(u,o){return window.__modFetch(modId,u,o);};" +
            "var fn=new Function('module','exports','self','fetch',code+'\\nreturn module.exports;');" +
            "window.__mods[modId]=fn(module,exports,self,fetch)||{};return 'ok';" +
            "}catch(e){return 'ERR:'+e.message;}};" +
            "window.__callMod=async function(callId,modId,fnName,argsJson){try{" +
            "var mod=window.__mods[modId];if(!mod||typeof mod[fnName]!=='function')throw new Error(fnName+' missing');" +
            "var args=JSON.parse(argsJson);var res=await mod[fnName].apply(mod,args);" +
            "__sonoraMod.done(callId,typeof res==='string'?res:JSON.stringify(res),null);" +
            "}catch(e){__sonoraMod.done(callId,null,(e&&e.message)?e.message:String(e));}};" +
            "})();";
        w.evaluateJavascript(runtime, null);
    }

    private static final class ModHostBridge {
        @JavascriptInterface public void done(String callId, String result, String err) {
            CompletableFuture<String> f = pendingJs.remove(callId);
            if (f != null) {
                if (err != null) f.completeExceptionally(new IOException(err));
                else f.complete(result == null ? "null" : result);
            }
        }
        @JavascriptInterface public void http(String reqId, String modId, String rawUrl, String method, String headersJson, String body) {
            netPool.execute(() -> {
                String base = baseUrls.getOrDefault(modId, "");
                String url = resolveUrl(rawUrl, base);
                try {
                    if (!url.startsWith("https://") && !url.startsWith("http://127.0.0.1")) {
                        throw new IOException("Blocked non-HTTPS module fetch");
                    }
                    HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
                    try {
                        c.setRequestMethod(method);
                        c.setConnectTimeout(10000);
                        c.setReadTimeout(12000);
                        c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
                        try {
                            JSONObject h = new JSONObject(headersJson);
                            Iterator<String> keys = h.keys();
                            while (keys.hasNext()) {
                                String k = keys.next();
                                c.setRequestProperty(k, h.optString(k));
                            }
                        } catch (Exception ignored) {}
                        if (body != null && !body.isEmpty() && ("POST".equalsIgnoreCase(method) || "PUT".equalsIgnoreCase(method))) {
                            c.setDoOutput(true);
                            try (OutputStream out = c.getOutputStream()) { out.write(body.getBytes("UTF-8")); }
                        }
                        int status = c.getResponseCode();
                        InputStream in = status >= 400 ? c.getErrorStream() : c.getInputStream();
                        String resp = in == null ? "" : readBounded(in, 4 * 1024 * 1024);
                        boolean ok = status >= 200 && status < 300;
                        deliverHttp(reqId, ok, status, resp, null);
                    } finally {
                        c.disconnect();
                    }
                } catch (Exception e) {
                    deliverHttp(reqId, false, 0, "", e.getMessage() == null ? "Fetch failed" : e.getMessage());
                }
            });
        }
    }

    private static void deliverHttp(String reqId, boolean ok, int status, String body, String err) {
        if (engineView == null) return;
        String js = "window.__httpDone(" + JSONObject.quote(reqId) + "," + ok + "," + status + "," +
            JSONObject.quote(body) + "," + (err == null ? "null" : JSONObject.quote(err)) + ");";
        main.post(() -> { if (engineView != null) engineView.evaluateJavascript(js, null); });
    }

    static List<ModuleDesc> fetchIndex(String indexUrl) throws Exception {
        if (indexUrl == null || !indexUrl.trim().startsWith("https://")) {
            throw new IOException("Module index must use https://");
        }
        indexUrl = indexUrl.trim();
        Long cachedAt = indexTimes.get(indexUrl);
        if (cachedAt != null && SystemClock.elapsedRealtime() - cachedAt < INDEX_TTL_MS && indexCache.containsKey(indexUrl)) {
            return indexCache.get(indexUrl);
        }
        String raw = simpleGet(indexUrl, 2 * 1024 * 1024);
        JSONObject root = new JSONObject(raw);
        String base = indexUrl.substring(0, Math.max(8, indexUrl.lastIndexOf('/')));
        List<ModuleDesc> list = new ArrayList<>();
        Set<String> seen = new HashSet<>();
        Iterator<String> keys = root.keys();
        while (keys.hasNext()) {
            String k = keys.next();
            if (!k.startsWith("category:") || "category:artworks".equals(k) || "category:testing".equals(k)) continue;
            JSONArray arr = root.optJSONArray(k);
            if (arr == null) continue;
            for (int i = 0; i < arr.length(); i++) {
                JSONObject m = arr.optJSONObject(i);
                if (m == null) continue;
                String id = m.optString("id");
                String dl = m.optString("download");
                if (id.isEmpty() || dl.isEmpty() || !seen.add(id)) continue;
                List<String> tags = new ArrayList<>();
                JSONArray ta = m.optJSONArray("tags");
                if (ta == null || ta.length() == 0) ta = m.optJSONArray("labels");
                if (ta != null) for (int j = 0; j < ta.length(); j++) tags.add(ta.optString(j));
                String dlUrl = dl.startsWith("http") ? dl : (base + "/" + dl);
                String modBase = dlUrl.substring(0, Math.max(8, dlUrl.lastIndexOf('/')));
                list.add(new ModuleDesc(id, m.optString("name", id), dlUrl, modBase, tags));
            }
        }
        indexCache.put(indexUrl, list);
        indexTimes.put(indexUrl, SystemClock.elapsedRealtime());
        return list;
    }

    static String healthJson(String indexUrl) throws Exception {
        List<ModuleDesc> mods = fetchIndex(indexUrl);
        JSONArray arr = new JSONArray();
        for (ModuleDesc m : mods) {
            arr.put(new JSONObject().put("id", m.id).put("name", m.name).put("lossless", m.isLossless()));
        }
        return new JSONObject().put("count", mods.size()).put("modules", arr).toString();
    }

    private static String ensureLoaded(ModuleDesc mod) throws Exception {
        ensureVm();
        String vmKey = mod.id + "|" + mod.download;
        baseUrls.put(mod.id, mod.baseUrl);
        if (loadedInVm.contains(vmKey)) return mod.id;
        String code = moduleCodeCache.get(vmKey);
        if (code == null) {
            code = preprocessJs(simpleGet(mod.download, 2 * 1024 * 1024));
            moduleCodeCache.put(vmKey, code);
        }
        CompletableFuture<String> res = new CompletableFuture<>();
        final String jsCode = code;
        main.post(() -> {
            if (engineView == null) { res.complete("ERR:No VM"); return; }
            injectRuntime(engineView);
            engineView.evaluateJavascript("window.__loadMod(" + JSONObject.quote(mod.id) + "," + JSONObject.quote(jsCode) + ");", res::complete);
        });
        String out = res.get(8, TimeUnit.SECONDS);
        if (out != null && out.contains("ERR:")) throw new IOException(out);
        loadedInVm.add(vmKey);
        return mod.id;
    }

    private static String callModuleExport(ModuleDesc mod, String fnName, JSONArray args) throws Exception {
        ensureLoaded(mod);
        String callId = UUID.randomUUID().toString();
        CompletableFuture<String> f = new CompletableFuture<>();
        pendingJs.put(callId, f);
        String js = "window.__callMod(" + JSONObject.quote(callId) + "," + JSONObject.quote(mod.id) + "," +
            JSONObject.quote(fnName) + "," + JSONObject.quote(args.toString()) + ");";
        main.post(() -> {
            if (engineView == null) {
                CompletableFuture<String> p = pendingJs.remove(callId);
                if (p != null) p.completeExceptionally(new IOException("VM closed"));
                return;
            }
            engineView.evaluateJavascript(js, null);
        });
        return f.get(10, TimeUnit.SECONDS);
    }

    private static JSONObject contextObj(String qualityTier) throws JSONException {
        JSONObject settings = new JSONObject()
            .put("quality", new JSONObject().put("value", qualityTier))
            .put("audioQuality", new JSONObject().put("value", qualityTier));
        return new JSONObject().put("settings", settings);
    }

    static JSONArray search(String indexUrl, String query, int limit) throws Exception {
        String key = indexUrl + "|" + query + "|" + limit;
        CacheVal cv = searchCache.get(key);
        if (cv != null && SystemClock.elapsedRealtime() - cv.at < SEARCH_TTL_MS) return new JSONArray(cv.data);

        List<ModuleDesc> mods = fetchIndex(indexUrl);
        if (mods.isEmpty()) return new JSONArray();

        List<Future<List<JSONObject>>> futures = new ArrayList<>();
        for (ModuleDesc mod : mods) {
            futures.add(netPool.submit(() -> {
                List<JSONObject> hits = new ArrayList<>();
                try {
                    JSONArray args = new JSONArray().put(query).put(limit).put(contextObj("LOSSLESS"));
                    String raw = callModuleExport(mod, "searchTracks", args);
                    JSONObject obj = new JSONObject(raw);
                    JSONArray tracks = obj.optJSONArray("tracks");
                    if (tracks == null) return hits;
                    for (int i = 0; i < tracks.length(); i++) {
                        JSONObject t = tracks.optJSONObject(i);
                        if (t == null) continue;
                        String tid = t.optString("id");
                        String title = t.optString("title");
                        if (tid.isEmpty() || title.isEmpty()) continue;
                        int dur = t.optInt("duration", 0);
                        String q = t.optString("audioQuality", t.optString("format", mod.isLossless() ? "LOSSLESS" : "HIGH"));
                        JSONObject row = new JSONObject()
                            .put("id", "mod::" + mod.id + "::" + tid)
                            .put("moduleId", mod.id)
                            .put("upstreamId", tid)
                            .put("title", title)
                            .put("artist", t.optString("artist", ""))
                            .put("album", t.optString("album", ""))
                            .put("cover", t.optString("albumCover", t.optString("cover", "")))
                            .put("duration", dur)
                            .put("durText", dur > 0 ? String.format(Locale.US, "%d:%02d", dur / 60, dur % 60) : "")
                            .put("quality", q)
                            .put("source", mod.name + (mod.isLossless() ? " (Hi-Res)" : ""))
                            .put("kind", "song");
                        hits.add(row);
                    }
                } catch (Exception e) {
                    Log.w(TAG, "search failed on " + mod.id + ": " + e.getMessage());
                }
                return hits;
            }));
        }

        List<List<JSONObject>> perMod = new ArrayList<>();
        for (Future<List<JSONObject>> f : futures) {
            try { perMod.add(f.get(9, TimeUnit.SECONDS)); } catch (Exception ignored) { perMod.add(Collections.emptyList()); }
        }
        JSONArray out = new JSONArray();
        int rank = 0;
        while (out.length() < limit) {
            boolean any = false;
            for (List<JSONObject> l : perMod) {
                if (rank < l.size()) { out.put(l.get(rank)); any = true; if (out.length() >= limit) break; }
            }
            if (!any) break;
            rank++;
        }
        if (searchCache.size() > 64) searchCache.clear();
        searchCache.put(key, new CacheVal(out.toString()));
        return out;
    }

    static YouTubeStreamResolver.Resolved resolveStream(String indexUrl, String moduleId, String upstreamId, String qualityTier) throws Exception {
        String key = indexUrl + "|" + moduleId + "|" + upstreamId + "|" + qualityTier;
        CacheVal cv = streamCache.get(key);
        if (cv != null && SystemClock.elapsedRealtime() - cv.at < STREAM_TTL_MS) {
            JSONObject cached = new JSONObject(cv.data);
            return new YouTubeStreamResolver.Resolved(
                cached.getString("url"), jsonHeaders(cached.optJSONObject("headers")),
                cached.optInt("kbps", 1411), cached.optString("mime", "audio/flac"),
                cached.optString("badge", "FLAC"), 0.0, -1L, cached.optString("source", moduleId)
            );
        }
        List<ModuleDesc> mods = fetchIndex(indexUrl);
        ModuleDesc target = null;
        for (ModuleDesc m : mods) if (moduleId.equals(m.id)) { target = m; break; }
        if (target == null) throw new IOException("Module " + moduleId + " not found");

        JSONArray args = new JSONArray().put(upstreamId).put(qualityTier).put(contextObj(qualityTier));
        String raw = callModuleExport(target, "getTrackStreamUrl", args);
        JSONObject obj = new JSONObject(raw);
        String streamUrl = obj.optString("streamUrl", obj.optString("url", ""));
        if (streamUrl.isEmpty() || !streamUrl.startsWith("https://")) {
            throw new IOException(obj.optString("error", "No lossless stream URL returned"));
        }
        JSONObject hdrObj = obj.optJSONObject("headers");
        Map<String, String> headers = jsonHeaders(hdrObj);
        if (!headers.containsKey("User-Agent")) headers.put("User-Agent", PlayerClient.WEB_USER_AGENT);
        if (!YouTubeStreamResolver.probeUrl(streamUrl, headers, -1L)) {
            throw new IOException("Module stream URL unreachable or refused");
        }
        JSONObject tk = obj.optJSONObject("track");
        String fmt = (tk != null ? tk.optString("format", "") + " " + tk.optString("audioQuality", "") : obj.optString("format", "")).toUpperCase(Locale.ROOT);
        boolean isAlac = fmt.contains("ALAC");
        boolean isFlac = fmt.contains("FLAC") || streamUrl.toLowerCase(Locale.ROOT).contains(".flac");
        String mime = isFlac ? "audio/flac" : (isAlac ? "audio/mp4" : "audio/flac");
        String badge = isAlac ? "ALAC Hi-Res" : (fmt.contains("HI-RES") || fmt.contains("24") ? "FLAC 24-bit" : "FLAC 16-bit");
        if (!isFlac && !isAlac && (fmt.contains("AAC") || fmt.contains("320"))) { mime = "audio/mp4"; badge = "AAC 320 kbps"; }

        JSONObject saveObj = new JSONObject().put("url", streamUrl).put("mime", mime).put("badge", badge)
            .put("kbps", isFlac || isAlac ? 1411 : 320).put("source", target.name + " • " + badge);
        if (hdrObj != null) saveObj.put("headers", hdrObj);
        if (streamCache.size() > 64) streamCache.clear();
        streamCache.put(key, new CacheVal(saveObj.toString()));
        return new YouTubeStreamResolver.Resolved(streamUrl, headers, isFlac || isAlac ? 1411 : 320, mime, badge, 0.0, -1L, target.name + " • " + badge);
    }

    /** Matches a YouTube / Spotify track against the configured lossless module source, returning null on miss. */
    static YouTubeStreamResolver.Resolved matchAndResolve(String indexUrl, String title, String artist, int durationSec, String qualityTier) {
        try {
            if (indexUrl == null || indexUrl.isEmpty() || title == null || title.isEmpty()) return null;
            String cleanTitle = cleanSearchTitle(title);
            String primaryArtist = primaryArtist(artist);
            String query = primaryArtist.isEmpty() ? cleanTitle : (cleanTitle + " " + primaryArtist);
            JSONArray hits = search(indexUrl, query, 12);
            if (hits.length() == 0 && !primaryArtist.isEmpty()) hits = search(indexUrl, cleanTitle, 12);
            JSONObject best = pickBestMatch(hits, title, artist, durationSec);
            if (best == null) return null;
            return resolveStream(indexUrl, best.getString("moduleId"), best.getString("upstreamId"), qualityTier);
        } catch (Exception e) {
            Log.w(TAG, "Lossless match failed for " + title + ": " + e.getMessage());
            return null;
        }
    }

    private static JSONObject pickBestMatch(JSONArray hits, String title, String artist, int durationSec) {
        String wantCore = coreOf(title);
        Set<String> wantVer = versionWords(title);
        Set<String> wantArtists = artistsOf(artist);
        JSONObject best = null;
        int bestScore = -1;
        for (int i = 0; i < hits.length(); i++) {
            JSONObject h = hits.optJSONObject(i);
            if (h == null) continue;
            String hTitle = h.optString("title"), hArtist = h.optString("artist");
            if (!coreOf(hTitle).equals(wantCore)) continue;
            if (!versionWords(hTitle).equals(wantVer)) continue;
            if (!wantArtists.isEmpty() && !artistsOf(hArtist).isEmpty()) {
                boolean shared = false;
                for (String a : artistsOf(hArtist)) if (wantArtists.contains(a)) { shared = true; break; }
                if (!shared) continue;
            }
            int hDur = h.optInt("duration", 0);
            if (durationSec > 0 && hDur > 0 && Math.abs(hDur - durationSec) > 6) continue;
            int score = 100 - (durationSec > 0 && hDur > 0 ? Math.abs(hDur - durationSec) : 0);
            if (h.optString("quality").toUpperCase(Locale.ROOT).contains("LOSSLESS")) score += 20;
            if (score > bestScore) { bestScore = score; best = h; }
        }
        return best;
    }

    private static final Pattern BRACKETED = Pattern.compile("[(\\[][^)\\]]*[)\\]]");
    private static final Set<String> VER_WORDS = new HashSet<>(Arrays.asList(
        "live","remix","remixed","mix","acoustic","unplugged","instrumental","karaoke","acapella","demo","edit","version","cover","sped","slowed","reverb","nightcore","lofi","orchestral","extended"
    ));

    static String cleanSearchTitle(String title) {
        String s = BRACKETED.matcher(title == null ? "" : title).replaceAll(" ");
        int dash = s.indexOf(" - ");
        if (dash > 0) s = s.substring(0, dash);
        return s.replaceAll("\\s+", " ").trim();
    }
    static String primaryArtist(String artist) {
        if (artist == null) return "";
        return artist.split(",|;|&| feat\\.? | ft\\.? ")[0].trim();
    }
    private static String coreOf(String t) {
        String c = cleanSearchTitle(t);
        String n = norm(c);
        return n.isEmpty() ? norm(t) : n;
    }
    private static Set<String> versionWords(String t) {
        Set<String> out = new HashSet<>();
        Matcher m = BRACKETED.matcher(t == null ? "" : t);
        StringBuilder sb = new StringBuilder();
        while (m.find()) sb.append(' ').append(m.group());
        String s = t == null ? "" : t;
        int dash = s.indexOf(" - ");
        if (dash >= 0) sb.append(' ').append(s.substring(dash + 3));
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
    static String norm(String s) {
        if (s == null) return "";
        String n = Normalizer.normalize(s, Normalizer.Form.NFD).replaceAll("\\p{Mn}+", "").toLowerCase(Locale.ROOT);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < n.length(); i++) {
            char c = n.charAt(i);
            sb.append(Character.isLetterOrDigit(c) ? c : ' ');
        }
        return sb.toString().replaceAll("\\s+", " ").trim();
    }

    private static Map<String, String> jsonHeaders(JSONObject obj) {
        Map<String, String> m = new LinkedHashMap<>();
        if (obj == null) return m;
        Iterator<String> k = obj.keys();
        while (k.hasNext()) { String key = k.next(); m.put(key, obj.optString(key)); }
        return m;
    }

    private static String preprocessJs(String code) {
        String c = code.trim();
        Matcher tpl = Pattern.compile("^export\\s+const\\s+\\w+\\s*=\\s*`([\\s\\S]*)`\\s*;?\\s*$").matcher(c);
        if (tpl.find()) return tpl.group(1).trim();
        c = c.replaceAll("\\bexport\\s+default\\s+(?=function|class|const|let|var|async)", "");
        c = c.replaceAll("\\bexport\\s+(const|let|var|function|class|async)\\b", "$1");
        c = c.replaceAll("\\bexport\\s*\\{[^}]*\\}\\s*;?", "");
        return c;
    }

    private static String resolveUrl(String u, String base) {
        if (u.startsWith("http://") || u.startsWith("https://")) return u;
        if (base == null || base.isEmpty()) return u;
        if (u.startsWith("/")) {
            int idx = base.indexOf("/", 8);
            return (idx > 0 ? base.substring(0, idx) : base) + u;
        }
        return base + "/" + u;
    }

    private static String simpleGet(String url, int maxBytes) throws IOException {
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        try {
            c.setConnectTimeout(8000);
            c.setReadTimeout(12000);
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            if (c.getResponseCode() != 200) throw new IOException("HTTP " + c.getResponseCode());
            return readBounded(c.getInputStream(), maxBytes);
        } finally {
            c.disconnect();
        }
    }

    private static String readBounded(InputStream in, int max) throws IOException {
        try (InputStream src = in; ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] buf = new byte[16384];
            int n;
            while ((n = src.read(buf)) != -1) {
                if (out.size() + n > max) throw new IOException("Response exceeds cap");
                out.write(buf, 0, n);
            }
            return out.toString("UTF-8");
        }
    }
}
