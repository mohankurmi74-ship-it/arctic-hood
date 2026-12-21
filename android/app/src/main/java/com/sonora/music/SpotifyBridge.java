package com.sonora.music;

import android.app.*;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Color;
import android.net.Uri;
import android.os.*;
import android.util.Base64;
import android.util.Log;
import android.view.ViewGroup;
import android.webkit.*;
import android.webkit.CookieManager;
import android.widget.FrameLayout;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import org.json.*;

/**
 * Spotify integration ported from BitChord (SpotifyLoginScreen + SpotifyToken + SpotifyLibrary):
 * - In-app Spotify sign-in captures sp_dc cookie.
 * - Offscreen WebView harvests the live Bearer accessToken + Client-Token from open.spotify.com.
 * - Pathfinder GraphQL queries fetch user's Playlists and Liked Songs to play via YouTube Music / Hi-Res fallback.
 */
final class SpotifyBridge {
    private static final String TAG = "SonoraSpotify";
    private static final String PREFS = "sonora_spotify";
    private static final String KEY_SPDC = "sp_dc";
    private static final String GQL = "https://api-partner.spotify.com/pathfinder/v2/query";
    private static final String HASH_LIBRARY = "973e511ca44261fda7eebac8b653155e7caee3675abb4fb110cc1b8c78b091c3";
    private static final String HASH_PLAYLIST = "346811f856fb0b7e4f6c59f8ebea78dd081c6e2fb01b77c954b26259d5fc6763";
    private static final String HASH_LIKED = "087278b20b743578a6262c2b0b4bcd20d879c503cc359a2285baf083ef944240";
    private static final String LIKED_COVER = "https://misc.scdn.co/liked-songs/liked-songs-640.png";
    private static final String[] SPOTIFY_URLS = {
        "https://open.spotify.com", "https://accounts.spotify.com", "https://www.spotify.com", "https://spotify.com"
    };

    private static volatile Context appCtx;
    private static volatile String cachedBearer, cachedClientId, cachedClientToken, cachedClientVer, cachedDeviceId;
    private static volatile long bearerExp, clientTokExp;
    private static final Object tokLock = new Object();
    private static final Handler main = new Handler(Looper.getMainLooper());

    static void init(Context ctx) {
        if (appCtx == null) appCtx = ctx.getApplicationContext();
    }

    static boolean isConnected(Context ctx) {
        init(ctx);
        return !getSpDc().isEmpty();
    }

    static String getSpDc() {
        if (appCtx == null) return "";
        return appCtx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY_SPDC, "");
    }

    static void setSpDc(String token) {
        if (appCtx == null) return;
        appCtx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString(KEY_SPDC, token == null ? "" : token.trim()).apply();
        invalidateTokens();
    }

    static void invalidateTokens() {
        cachedBearer = null; cachedClientId = null; cachedClientToken = null;
        bearerExp = 0; clientTokExp = 0;
    }

    static void disconnect(Context ctx) {
        init(ctx);
        setSpDc("");
        try {
            CookieManager cm = CookieManager.getInstance();
            for (String u : SPOTIFY_URLS) {
                String raw = cm.getCookie(u);
                if (raw == null) continue;
                for (String p : raw.split(";")) {
                    String name = p.split("=")[0].trim();
                    if (name.isEmpty()) continue;
                    String expired = name + "=; Max-Age=0; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/";
                    cm.setCookie(u, expired);
                    cm.setCookie(u, expired + "; Domain=.spotify.com");
                }
            }
            cm.flush();
            for (String u : SPOTIFY_URLS) WebStorage.getInstance().deleteOrigin(u);
        } catch (Exception ignored) {}
    }

    private static String extractSpDc(CookieManager cm) {
        for (String u : SPOTIFY_URLS) {
            String raw = cm.getCookie(u);
            if (raw == null) continue;
            for (String part : raw.split(";")) {
                String t = part.trim();
                if (t.startsWith("sp_dc=") && t.length() > 6) {
                    return t.substring(6).trim();
                }
            }
        }
        return "";
    }

    static void showLoginDialog(Activity act, Runnable onDone) {
        init(act);
        Dialog dlg = new Dialog(act, android.R.style.Theme_Black_NoTitleBar_Fullscreen);

        android.widget.LinearLayout root = new android.widget.LinearLayout(act);
        root.setOrientation(android.widget.LinearLayout.VERTICAL);
        root.setBackgroundColor(Color.rgb(18, 18, 18));

        android.widget.LinearLayout bar = new android.widget.LinearLayout(act);
        bar.setOrientation(android.widget.LinearLayout.HORIZONTAL);
        bar.setGravity(android.view.Gravity.CENTER_VERTICAL);
        int padH = Math.round(16 * act.getResources().getDisplayMetrics().density);
        int padV = Math.round(10 * act.getResources().getDisplayMetrics().density);
        bar.setPadding(padH, padV, padH, padV);
        bar.setBackgroundColor(Color.rgb(24, 24, 28));

        android.widget.TextView title = new android.widget.TextView(act);
        title.setText("Connect Spotify");
        title.setTextColor(Color.WHITE);
        title.setTextSize(16);
        title.setTypeface(android.graphics.Typeface.DEFAULT_BOLD);
        android.widget.LinearLayout.LayoutParams tp = new android.widget.LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f);
        bar.addView(title, tp);

        android.widget.Button closeBtn = new android.widget.Button(act);
        closeBtn.setText("Close");
        closeBtn.setTextColor(Color.WHITE);
        closeBtn.setBackgroundColor(Color.TRANSPARENT);
        closeBtn.setOnClickListener(v -> dlg.dismiss());
        bar.addView(closeBtn);

        WebView w = new WebView(act);
        w.setBackgroundColor(Color.rgb(18, 18, 18));
        android.widget.LinearLayout.LayoutParams wp = new android.widget.LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f);
        root.addView(bar);
        root.addView(w, wp);

        WebSettings s = w.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setJavaScriptCanOpenWindowsAutomatically(true);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_COMPATIBILITY_MODE);
        String ua = WebSettings.getDefaultUserAgent(act).replace("; wv)", ")");
        s.setUserAgentString(ua);
        CookieManager cm = CookieManager.getInstance();
        cm.setAcceptCookie(true);
        cm.setAcceptThirdPartyCookies(w, true);

        final String initialSpDc = extractSpDc(cm);
        final boolean[] sent = {false};
        final Runnable[] poller = {null};

        final Runnable checkDone = () -> {
            if (sent[0] || !dlg.isShowing()) return;
            String curUrl = w.getUrl();
            String spDc = extractSpDc(cm);
            if (spDc.isEmpty()) return;
            boolean changed = !spDc.equals(initialSpDc);
            boolean onOpen = curUrl != null && (curUrl.startsWith("https://open.spotify.com")
                || curUrl.contains("accounts.spotify.com/en/status")
                || curUrl.contains("accounts.spotify.com/status"));
            if (!changed && !onOpen) return;
            sent[0] = true;
            cm.flush();
            setSpDc(spDc);
            if (poller[0] != null) main.removeCallbacks(poller[0]);
            dlg.dismiss();
            if (onDone != null) onDone.run();
        };

        poller[0] = new Runnable() {
            @Override public void run() {
                if (sent[0] || !dlg.isShowing()) return;
                checkDone.run();
                if (!sent[0] && dlg.isShowing()) main.postDelayed(this, 450L);
            }
        };

        w.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onCreateWindow(WebView view, boolean isDialog, boolean isUserGesture, Message resultMsg) {
                WebView.HitTestResult res = view.getHitTestResult();
                if (res != null && res.getExtra() != null) view.loadUrl(res.getExtra());
                return false;
            }
        });
        w.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest req) {
                Uri u = req.getUrl();
                if (u == null) return true;
                String scheme = u.getScheme();
                if (!"https".equalsIgnoreCase(scheme) && !"http".equalsIgnoreCase(scheme)) return true;
                if (u.toString().startsWith("https://open.spotify.com")) {
                    main.post(checkDone);
                }
                return false;
            }
            @Override public void onPageStarted(WebView v, String url, Bitmap fav) {
                main.post(checkDone);
            }
            @Override public void onLoadResource(WebView v, String url) {
                if (url != null && (url.contains("spotify.com") || url.contains("challenge"))) {
                    main.post(checkDone);
                }
            }
            @Override public void onPageFinished(WebView v, String url) {
                main.post(checkDone);
            }
        });
        dlg.setContentView(root);
        dlg.setCancelable(true);
        dlg.setOnDismissListener(d -> {
            if (poller[0] != null) main.removeCallbacks(poller[0]);
            try { w.stopLoading(); w.destroy(); } catch (Exception ignored) {}
        });
        dlg.show();
        w.loadUrl("https://accounts.spotify.com/login?continue=https%3A%2F%2Fopen.spotify.com%2F");
        main.postDelayed(poller[0], 600L);
    }

    private static String[] tryDirectSessionFetch(String cookie) {
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL("https://open.spotify.com/").openConnection();
            c.setConnectTimeout(7000); c.setReadTimeout(9000);
            c.setInstanceFollowRedirects(true);
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            c.setRequestProperty("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            c.setRequestProperty("Cookie", "sp_dc=" + cookie);
            if (c.getResponseCode() == 200) {
                String sc = c.getHeaderField("Set-Cookie");
                if (sc != null) {
                    Matcher dm = Pattern.compile("sp_t=([^;]+)").matcher(sc);
                    if (dm.find()) cachedDeviceId = dm.group(1);
                }
                String html = readUtf8(c.getInputStream());
                Matcher cv = Pattern.compile("<script id=\"appServerConfig\" type=\"text/plain\">([^<]+)</script>").matcher(html);
                if (cv.find()) {
                    try {
                        String jsonStr = new String(Base64.decode(cv.group(1), Base64.DEFAULT), "UTF-8");
                        cachedClientVer = new JSONObject(jsonStr).optString("clientVersion", cachedClientVer);
                    } catch (Exception ignored) {}
                }
                Matcher sm = Pattern.compile("<script id=\"session\" type=\"application/json\">([^<]+)</script>").matcher(html);
                if (sm.find()) {
                    JSONObject root = new JSONObject(sm.group(1));
                    String tok = root.optString("accessToken");
                    boolean anon = root.optBoolean("isAnonymous", false);
                    if (!tok.isEmpty() && !anon) {
                        long exp = root.optLong("accessTokenExpirationTimestampMs", System.currentTimeMillis() + 3600_000L);
                        String cid = root.optString("clientId", "");
                        return new String[]{tok, String.valueOf(exp), cid};
                    }
                }
            }
        } catch (Exception ignored) {
        } finally {
            if (c != null) c.disconnect();
        }
        return null;
    }

    private static String harvestAccessToken() throws Exception {
        String cookie = getSpDc();
        if (cookie.isEmpty()) throw new IOException("Spotify not connected");
        synchronized (tokLock) {
            long now = System.currentTimeMillis();
            if (cachedBearer != null && now < bearerExp - 30_000L) return cachedBearer;

            String[] direct = tryDirectSessionFetch(cookie);
            if (direct != null && direct[0] != null && !direct[0].isEmpty()) {
                cachedBearer = direct[0];
                bearerExp = Long.parseLong(direct[1]);
                if (direct[2] != null && !direct[2].isEmpty()) cachedClientId = direct[2];
                return cachedBearer;
            }

            CompletableFuture<String[]> fut = new CompletableFuture<>();
            main.post(() -> {
                try {
                    CookieManager cm = CookieManager.getInstance();
                    cm.setAcceptCookie(true);
                    cm.setCookie("https://open.spotify.com/", "sp_dc=" + cookie + "; Domain=.spotify.com; Path=/; Secure");
                    cm.setCookie("https://accounts.spotify.com/", "sp_dc=" + cookie + "; Domain=.spotify.com; Path=/; Secure");
                    cm.flush();

                    WebView w = new WebView(appCtx);
                    WebSettings s = w.getSettings();
                    s.setJavaScriptEnabled(true);
                    s.setDomStorageEnabled(true);
                    s.setUserAgentString(PlayerClient.WEB_USER_AGENT);
                    cm.setAcceptThirdPartyCookies(w, true);

                    final String hook =
                        "(function(){try{var se=document.getElementById('session');if(se&&se.textContent)__spTok.onPayload(se.textContent);}catch(e){}" +
                        "if(window.__spHook)return;window.__spHook=true;" +
                        "var rep=function(b){try{__spTok.onPayload(b);}catch(e){}};" +
                        "var of=window.fetch;if(of)window.fetch=function(i){var u=(i&&i.url)?i.url:i;var r=of.apply(this,arguments);" +
                        "if(String(u).indexOf('/api/token')!==-1||String(u).indexOf('get_access_token')!==-1){r.then(function(x){x.clone().text().then(rep).catch(function(){});}).catch(function(){});}return r;};" +
                        "var oo=XMLHttpRequest.prototype.open;XMLHttpRequest.prototype.open=function(m,u){this.__su=u;return oo.apply(this,arguments);};" +
                        "var os=XMLHttpRequest.prototype.send;XMLHttpRequest.prototype.send=function(){var x=this;" +
                        "x.addEventListener('load',function(){var u=String(x.__su||'');if(u.indexOf('/api/token')!==-1||u.indexOf('get_access_token')!==-1)rep(x.responseText);});return os.apply(this,arguments);};})();";

                    w.addJavascriptInterface(new Object() {
                        @JavascriptInterface public void onPayload(String payload) {
                            if (payload == null || fut.isDone()) return;
                            try {
                                JSONObject root = new JSONObject(payload);
                                String tok = root.optString("accessToken");
                                boolean anon = root.optBoolean("isAnonymous", false);
                                if (tok.isEmpty() || anon) return;
                                long exp = root.optLong("accessTokenExpirationTimestampMs", System.currentTimeMillis() + 3600_000L);
                                String cid = root.optString("clientId", "");
                                fut.complete(new String[]{tok, String.valueOf(exp), cid});
                            } catch (Exception ignored) {}
                        }
                    }, "__spTok");

                    w.setWebViewClient(new WebViewClient() {
                        @Override public void onPageStarted(WebView v, String url, Bitmap f) { v.evaluateJavascript(hook, null); }
                        @Override public void onPageFinished(WebView v, String url) { v.evaluateJavascript(hook, null); }
                    });
                    w.loadUrl("https://open.spotify.com/");
                    main.postDelayed(() -> {
                        if (!fut.isDone()) fut.complete(null);
                        try { w.stopLoading(); w.destroy(); } catch (Exception ignored) {}
                    }, 18000L);
                    fut.whenComplete((r, e) -> main.post(() -> {
                        try { w.stopLoading(); w.destroy(); } catch (Exception ignored) {}
                    }));
                } catch (Exception e) {
                    fut.completeExceptionally(e);
                }
            });

            String[] harvested = fut.get(20, TimeUnit.SECONDS);
            if (harvested == null || harvested[0] == null || harvested[0].isEmpty()) {
                throw new IOException("Spotify session expired. Reconnect Spotify in Settings.");
            }
            cachedBearer = harvested[0];
            bearerExp = Long.parseLong(harvested[1]);
            if (harvested[2] != null && !harvested[2].isEmpty()) cachedClientId = harvested[2];
            return cachedBearer;
        }
    }

    private static String ensureClientToken() {
        long now = System.currentTimeMillis();
        if (cachedClientToken != null && now < clientTokExp - 30_000L) return cachedClientToken;
        if (cachedClientId == null || cachedClientId.isEmpty()) return null;
        try {
            if (cachedClientVer == null) {
                HttpURLConnection p = (HttpURLConnection) new URL("https://open.spotify.com").openConnection();
                p.setConnectTimeout(6000); p.setReadTimeout(7000);
                p.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
                String sc = p.getHeaderField("Set-Cookie");
                if (sc != null) {
                    Matcher m = Pattern.compile("sp_t=([^;]+)").matcher(sc);
                    if (m.find()) cachedDeviceId = m.group(1);
                }
                String html = readUtf8(p.getInputStream());
                p.disconnect();
                Matcher cm = Pattern.compile("<script id=\"appServerConfig\" type=\"text/plain\">([^<]+)</script>").matcher(html);
                if (cm.find()) {
                    String jsonStr = new String(Base64.decode(cm.group(1), Base64.DEFAULT), "UTF-8");
                    cachedClientVer = new JSONObject(jsonStr).optString("clientVersion", "");
                }
                if (cachedDeviceId == null) cachedDeviceId = UUID.randomUUID().toString();
            }
            if (cachedClientVer == null || cachedClientVer.isEmpty()) return null;

            JSONObject payload = new JSONObject().put("client_data", new JSONObject()
                .put("client_version", cachedClientVer)
                .put("client_id", cachedClientId)
                .put("js_sdk_data", new JSONObject()
                    .put("device_brand", "unknown").put("device_model", "unknown")
                    .put("os", "android").put("os_version", Build.VERSION.RELEASE)
                    .put("device_id", cachedDeviceId).put("device_type", "smartphone")));

            HttpURLConnection c = (HttpURLConnection) new URL("https://clienttoken.spotify.com/v1/clienttoken").openConnection();
            try {
                c.setRequestMethod("POST"); c.setDoOutput(true);
                c.setConnectTimeout(6000); c.setReadTimeout(7000);
                c.setRequestProperty("Content-Type", "application/json");
                c.setRequestProperty("Accept", "application/json");
                c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
                try (OutputStream o = c.getOutputStream()) { o.write(payload.toString().getBytes("UTF-8")); }
                if (c.getResponseCode() == 200) {
                    JSONObject res = new JSONObject(readUtf8(c.getInputStream()));
                    JSONObject gt = res.optJSONObject("granted_token");
                    if (gt != null && !gt.optString("token").isEmpty()) {
                        cachedClientToken = gt.optString("token");
                        clientTokExp = now + gt.optLong("expires_after_seconds", 3600L) * 1000L;
                        return cachedClientToken;
                    }
                }
            } finally { c.disconnect(); }
        } catch (Exception ignored) {}
        return null;
    }

    private static JSONObject gql(String op, String hash, JSONObject vars) throws Exception {
        String bearer = harvestAccessToken();
        String clientTok = ensureClientToken();
        JSONObject req = new JSONObject()
            .put("variables", vars)
            .put("operationName", op)
            .put("extensions", new JSONObject().put("persistedQuery", new JSONObject().put("version", 1).put("sha256Hash", hash)));

        HttpURLConnection c = (HttpURLConnection) new URL(GQL).openConnection();
        try {
            c.setRequestMethod("POST"); c.setDoOutput(true);
            c.setConnectTimeout(8000); c.setReadTimeout(12000);
            c.setRequestProperty("Authorization", "Bearer " + bearer);
            c.setRequestProperty("Accept", "application/json");
            c.setRequestProperty("Content-Type", "application/json; charset=utf-8");
            c.setRequestProperty("app-platform", "WebPlayer");
            c.setRequestProperty("Origin", "https://open.spotify.com");
            c.setRequestProperty("Referer", "https://open.spotify.com/");
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            if (clientTok != null) c.setRequestProperty("Client-Token", clientTok);
            try (OutputStream o = c.getOutputStream()) { o.write(req.toString().getBytes("UTF-8")); }
            int code = c.getResponseCode();
            if (code == 401) { invalidateTokens(); throw new IOException("Spotify session expired"); }
            if (code < 200 || code >= 300) throw new IOException("Spotify HTTP " + code);
            return new JSONObject(readUtf8(c.getInputStream()));
        } finally { c.disconnect(); }
    }

    static JSONArray playlists() throws Exception {
        JSONArray out = new JSONArray();
        out.put(new JSONObject().put("id", "liked").put("title", "Spotify Liked Songs").put("artist", "Spotify")
            .put("cover", LIKED_COVER).put("kind", "spotify_playlist"));

        int offset = 0;
        while (offset < 250) {
            JSONObject vars = new JSONObject()
                .put("filters", new JSONArray().put("Playlists"))
                .put("order", JSONObject.NULL)
                .put("textFilter", "")
                .put("features", new JSONArray().put("LIKED_SONGS").put("YOUR_EPISODES_V2").put("PRERELEASES").put("EVENTS"))
                .put("limit", 50).put("offset", offset).put("flatten", true)
                .put("expandedFolders", new JSONArray()).put("folderUri", JSONObject.NULL)
                .put("includeFoldersWhenFlattening", false);
            JSONObject root = gql("libraryV3", HASH_LIBRARY, vars);
            JSONObject lib = root.optJSONObject("data").optJSONObject("me").optJSONObject("libraryV3");
            if (lib == null) break;
            JSONArray raw = lib.optJSONArray("items");
            if (raw == null || raw.length() == 0) break;
            for (int i = 0; i < raw.length(); i++) {
                JSONObject item = raw.optJSONObject(i).optJSONObject("item");
                if (item == null) continue;
                String tn = item.optString("__typename");
                if (!tn.toLowerCase(Locale.ROOT).contains("playlist")) continue;
                JSONObject data = item.optJSONObject("data");
                if (data == null || !"Playlist".equals(data.optString("__typename"))) continue;
                String uri = item.optString("_uri");
                String name = data.optString("name");
                if (uri.isEmpty() || name.isEmpty()) continue;
                String pid = uri.substring(uri.lastIndexOf(':') + 1);
                String owner = data.optJSONObject("ownerV2") != null && data.optJSONObject("ownerV2").optJSONObject("data") != null
                    ? data.optJSONObject("ownerV2").optJSONObject("data").optString("name", "Spotify") : "Spotify";
                out.put(new JSONObject().put("id", pid).put("title", name).put("artist", owner)
                    .put("cover", largestCover(data.optJSONObject("images"))).put("kind", "spotify_playlist"));
            }
            offset += raw.length();
            if (offset >= lib.optInt("totalCount", offset)) break;
        }
        return out;
    }

    static JSONArray tracks(String playlistId) throws Exception {
        JSONArray out = new JSONArray();
        int offset = 0;
        while (offset < 400) {
            if ("liked".equals(playlistId)) {
                JSONObject root = gql("fetchLibraryTracks", HASH_LIKED, new JSONObject().put("offset", offset).put("limit", 100));
                JSONObject tr = root.optJSONObject("data").optJSONObject("me").optJSONObject("library").optJSONObject("tracks");
                if (tr == null) break;
                JSONArray raw = tr.optJSONArray("items");
                if (raw == null || raw.length() == 0) break;
                for (int i = 0; i < raw.length(); i++) {
                    JSONObject w = raw.optJSONObject(i).optJSONObject("track");
                    JSONObject d = w == null ? null : w.optJSONObject("data");
                    addTrack(out, w == null ? "" : w.optString("_uri"), d);
                }
                offset += raw.length();
                if (offset >= tr.optInt("totalCount", offset)) break;
            } else {
                JSONObject vars = new JSONObject().put("uri", "spotify:playlist:" + playlistId)
                    .put("offset", offset).put("limit", 100).put("enableWatchFeedEntrypoint", false);
                JSONObject root = gql("fetchPlaylist", HASH_PLAYLIST, vars);
                JSONObject ct = root.optJSONObject("data").optJSONObject("playlistV2").optJSONObject("content");
                if (ct == null) break;
                JSONArray raw = ct.optJSONArray("items");
                if (raw == null || raw.length() == 0) break;
                for (int i = 0; i < raw.length(); i++) {
                    JSONObject w = raw.optJSONObject(i).optJSONObject("itemV2");
                    JSONObject d = w == null ? null : w.optJSONObject("data");
                    addTrack(out, d == null ? "" : d.optString("uri"), d);
                }
                offset += raw.length();
                if (offset >= ct.optInt("totalCount", offset)) break;
            }
        }
        return out;
    }

    private static void addTrack(JSONArray out, String uri, JSONObject d) throws JSONException {
        if (d == null) return;
        String name = d.optString("name");
        if (name.isEmpty()) return;
        StringBuilder artists = new StringBuilder();
        JSONObject aObj = d.optJSONObject("artists");
        if (aObj != null) {
            JSONArray ai = aObj.optJSONArray("items");
            if (ai != null) for (int i = 0; i < ai.length(); i++) {
                String n = ai.optJSONObject(i).optJSONObject("profile").optString("name");
                if (!n.isEmpty()) { if (artists.length() > 0) artists.append(", "); artists.append(n); }
            }
        }
        JSONObject alb = d.optJSONObject("albumOfTrack");
        JSONObject durO = d.optJSONObject("trackDuration");
        if (durO == null) durO = d.optJSONObject("duration");
        int durSec = durO == null ? 0 : durO.optInt("totalMilliseconds", 0) / 1000;
        String cover = "";
        if (alb != null && alb.optJSONObject("coverArt") != null) {
            JSONArray srcs = alb.optJSONObject("coverArt").optJSONArray("sources");
            if (srcs != null && srcs.length() > 0) cover = srcs.optJSONObject(srcs.length() - 1).optString("url");
        }
        String sid = uri.contains(":") ? uri.substring(uri.lastIndexOf(':') + 1) : UUID.randomUUID().toString();
        out.put(new JSONObject()
            .put("id", "sp-" + sid)
            .put("spotifyId", sid)
            .put("title", name)
            .put("artist", artists.toString())
            .put("album", alb != null ? alb.optString("name") : "")
            .put("duration", durSec)
            .put("durText", durSec > 0 ? String.format(Locale.US, "%d:%02d", durSec / 60, durSec % 60) : "")
            .put("cover", cover)
            .put("kind", "song")
            .put("source", "Spotify"));
    }

    private static String largestCover(JSONObject images) {
        if (images == null) return "";
        JSONArray items = images.optJSONArray("items");
        if (items == null || items.length() == 0) return "";
        JSONArray srcs = items.optJSONObject(0).optJSONArray("sources");
        if (srcs == null) return "";
        String best = "";
        int bestW = -1;
        for (int i = 0; i < srcs.length(); i++) {
            JSONObject s = srcs.optJSONObject(i);
            int w = s.optInt("width", 0);
            String u = s.optString("url");
            if (!u.isEmpty() && w >= bestW) { bestW = w; best = u; }
        }
        return best;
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
