package com.sonora.music;

import android.content.Context;
import android.os.*;
import android.util.Base64;
import android.util.Log;
import android.webkit.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicLong;
import org.json.*;

/**
 * Pure-Java port of BitChord's BotGuard PoTokenWebView + PoTokenGenerator.
 * Mints session streaming & per-video PoTokens so InnerTube clients avoid
 * "Sign in to confirm you're not a bot" blocks during playback and downloads.
 */
final class PoTokenMinter {
    private static final String TAG = "SonoraPoT";
    private static final String GOOGLE_API_KEY = "AIzaSyDyT5W0Jh49F30Pqqtyfdf7pDLFKLJoAnw";
    private static final String REQUEST_KEY = "O43z0dpjhgX20SCx4KAo";
    private static final String UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";

    static final class Pair {
        final String playerPoToken;
        final String streamingPoToken;
        Pair(String p, String s) { playerPoToken = p; streamingPoToken = s; }
    }

    private static volatile Context appCtx;
    private static final Handler main = new Handler(Looper.getMainLooper());
    private static final ExecutorService bg = Executors.newCachedThreadPool();
    private static final Object lock = new Object();

    private static volatile WebView minterWeb;
    private static volatile long expiresAtMs;
    private static volatile String cachedSessionId, cachedSessionPot;
    private static volatile CompletableFuture<Void> initFuture;
    private static final Map<String, CompletableFuture<String>> mintFutures = new ConcurrentHashMap<>();
    private static final AtomicLong reqSeq = new AtomicLong();

    static void init(Context ctx) {
        if (appCtx == null && ctx != null) appCtx = ctx.getApplicationContext();
    }

    static Pair mint(String videoId, String visitorData) {
        if (appCtx == null || visitorData == null || visitorData.isEmpty()) return null;
        try {
            synchronized (lock) {
                long now = System.currentTimeMillis();
                if (minterWeb == null || now > expiresAtMs || !visitorData.equals(cachedSessionId)) {
                    resetInternal();
                    ensureMinterCreated();
                    cachedSessionId = visitorData;
                    cachedSessionPot = generateSingle(visitorData);
                }
            }
            String playerPot = generateSingle(videoId);
            if (cachedSessionPot != null && playerPot != null) {
                return new Pair(playerPot, cachedSessionPot);
            }
        } catch (Exception e) {
            Log.w(TAG, "PoToken mint failed: " + e.getMessage());
            synchronized (lock) { resetInternal(); }
        }
        return null;
    }

    private static void resetInternal() {
        cachedSessionId = null; cachedSessionPot = null; expiresAtMs = 0;
        final WebView old = minterWeb; minterWeb = null;
        if (old != null) main.post(() -> { try { old.loadUrl("about:blank"); old.destroy(); } catch (Exception ignored) {} });
    }

    private static void ensureMinterCreated() throws Exception {
        CompletableFuture<Void> fut = new CompletableFuture<>();
        initFuture = fut;
        final String html = loadHtml();
        main.post(() -> {
            try {
                WebView w = new WebView(appCtx);
                WebSettings s = w.getSettings();
                s.setJavaScriptEnabled(true);
                s.setUserAgentString(UA);
                s.setBlockNetworkLoads(true);
                w.addJavascriptInterface(new Bridge(), "SonoraPoToken");
                w.setWebChromeClient(new WebChromeClient() {
                    @Override public boolean onConsoleMessage(ConsoleMessage m) {
                        if (m.message() != null && m.message().contains("Uncaught") && !fut.isDone()) {
                            fut.completeExceptionally(new IOException(m.message()));
                        }
                        return true;
                    }
                });
                minterWeb = w;
                w.loadDataWithBaseURL("https://www.youtube.com", html, "text/html", "utf-8", null);
            } catch (Exception e) {
                fut.completeExceptionally(e);
            }
        });
        fut.get(18, TimeUnit.SECONDS);
    }

    private static String generateSingle(String identifier) throws Exception {
        String reqKey = identifier + "#" + reqSeq.incrementAndGet();
        CompletableFuture<String> fut = new CompletableFuture<>();
        mintFutures.put(reqKey, fut);
        String u8 = toUint8ArrayJs(identifier.getBytes(StandardCharsets.UTF_8));
        String js = "(function(){var k=" + JSONObject.quote(reqKey) + ";try{var id=" + u8 +
            ";obtainPoToken(id).then(function(r){SonoraPoToken.onObtainPoTokenResult(k,r.join(','));})" +
            ".catch(function(e){SonoraPoToken.onObtainPoTokenError(k,String(e));});}catch(e){SonoraPoToken.onObtainPoTokenError(k,String(e));}})();";
        main.post(() -> {
            if (minterWeb != null) minterWeb.evaluateJavascript(js, null);
            else {
                CompletableFuture<String> p = mintFutures.remove(reqKey);
                if (p != null) p.completeExceptionally(new IOException("No minter WebView"));
            }
        });
        return fut.get(10, TimeUnit.SECONDS);
    }

    private static final class Bridge {
        @JavascriptInterface public void downloadAndRunBotguard() {
            bg.execute(() -> {
                try {
                    String resp = postBotguard("https://www.youtube.com/api/jnn/v1/Create", "[ \"" + REQUEST_KEY + "\" ]");
                    String challengeJson = parseChallengeData(resp);
                    main.post(() -> {
                        if (minterWeb == null) return;
                        minterWeb.evaluateJavascript(
                            "try{var data=" + challengeJson + ";runBotGuard(data).then(function(res){" +
                            "window.webPoSignalOutput=res.webPoSignalOutput;" +
                            "SonoraPoToken.onRunBotguardResult(res.botguardResponse);" +
                            "},function(err){SonoraPoToken.onError(String(err));});}catch(e){SonoraPoToken.onError(String(e));}",
                            null
                        );
                    });
                } catch (Exception e) { failInit(e); }
            });
        }

        @JavascriptInterface public void onRunBotguardResult(String botguardResponse) {
            bg.execute(() -> {
                try {
                    String resp = postBotguard("https://www.youtube.com/api/jnn/v1/GenerateIT",
                        "[ \"" + REQUEST_KEY + "\", " + JSONObject.quote(botguardResponse) + " ]");
                    JSONArray arr = new JSONArray(resp);
                    String itB64 = arr.getString(0);
                    long expSec = arr.getLong(1);
                    expiresAtMs = System.currentTimeMillis() + Math.max(60, expSec - 600) * 1000L;
                    String u8It = toUint8ArrayJs(decodeUrlB64(itB64));
                    main.post(() -> {
                        if (minterWeb == null) return;
                        minterWeb.evaluateJavascript(
                            "try{window.integrityToken=" + u8It + ";createPoTokenMinter(window.webPoSignalOutput,window.integrityToken)" +
                            ".then(function(){SonoraPoToken.onMinterCreated();})" +
                            ".catch(function(e){SonoraPoToken.onError(String(e));});}catch(e){SonoraPoToken.onError(String(e));}",
                            null
                        );
                    });
                } catch (Exception e) { failInit(e); }
            });
        }

        @JavascriptInterface public void onMinterCreated() {
            CompletableFuture<Void> f = initFuture;
            if (f != null) f.complete(null);
        }

        @JavascriptInterface public void onError(String err) {
            failInit(new IOException(err));
        }

        @JavascriptInterface public void onObtainPoTokenResult(String key, String csv) {
            CompletableFuture<String> f = mintFutures.remove(key);
            if (f == null) return;
            try {
                String[] parts = csv.split(",");
                byte[] bytes = new byte[parts.length];
                for (int i = 0; i < parts.length; i++) bytes[i] = (byte) Integer.parseInt(parts[i].trim());
                String b64 = Base64.encodeToString(bytes, Base64.NO_WRAP).replace('+', '-').replace('/', '_');
                f.complete(b64);
            } catch (Exception e) { f.completeExceptionally(e); }
        }

        @JavascriptInterface public void onObtainPoTokenError(String key, String err) {
            CompletableFuture<String> f = mintFutures.remove(key);
            if (f != null) f.completeExceptionally(new IOException(err));
        }
    }

    private static void failInit(Exception e) {
        CompletableFuture<Void> f = initFuture;
        if (f != null && !f.isDone()) f.completeExceptionally(e);
    }

    private static String postBotguard(String url, String payload) throws Exception {
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        try {
            c.setRequestMethod("POST"); c.setDoOutput(true);
            c.setConnectTimeout(6000); c.setReadTimeout(8000);
            c.setRequestProperty("User-Agent", UA);
            c.setRequestProperty("Accept", "application/json");
            c.setRequestProperty("Content-Type", "application/json+protobuf");
            c.setRequestProperty("x-goog-api-key", GOOGLE_API_KEY);
            c.setRequestProperty("x-user-agent", "grpc-web-javascript/0.1");
            try (OutputStream o = c.getOutputStream()) { o.write(payload.getBytes(StandardCharsets.UTF_8)); }
            if (c.getResponseCode() != 200) throw new IOException("BotGuard HTTP " + c.getResponseCode());
            try (InputStream in = c.getInputStream(); ByteArrayOutputStream out = new ByteArrayOutputStream()) {
                byte[] b = new byte[8192]; int n; while ((n = in.read(b)) != -1) out.write(b, 0, n);
                return out.toString("UTF-8");
            }
        } finally { c.disconnect(); }
    }

    private static String parseChallengeData(String raw) throws Exception {
        JSONArray scrambled = new JSONArray(raw);
        JSONArray cd;
        if (scrambled.length() > 1 && scrambled.opt(1) instanceof String) {
            byte[] rawBytes = decodeUrlB64(scrambled.getString(1));
            for (int i = 0; i < rawBytes.length; i++) rawBytes[i] = (byte) (rawBytes[i] + 97);
            cd = new JSONArray(new String(rawBytes, StandardCharsets.UTF_8));
        } else {
            cd = scrambled.getJSONArray(0);
        }
        String safeJs = findString(cd.optJSONArray(1));
        JSONObject interp = new JSONObject();
        interp.put("privateDoNotAccessOrElseSafeScriptWrappedValue", safeJs == null ? JSONObject.NULL : safeJs);
        JSONObject res = new JSONObject();
        res.put("messageId", cd.optString(0));
        res.put("interpreterJavascript", interp);
        res.put("interpreterHash", cd.optString(3));
        res.put("program", cd.optString(4));
        res.put("globalName", cd.optString(5));
        res.put("clientExperimentsStateBlob", cd.optString(7));
        return res.toString();
    }

    private static String findString(JSONArray arr) {
        if (arr == null) return null;
        for (int i = 0; i < arr.length(); i++) {
            Object v = arr.opt(i);
            if (v instanceof String) return (String) v;
        }
        return null;
    }

    private static byte[] decodeUrlB64(String b64) {
        String s = b64.replace('-', '+').replace('_', '/').replace('.', '=');
        return Base64.decode(s, Base64.DEFAULT);
    }

    private static String toUint8ArrayJs(byte[] b) {
        StringBuilder sb = new StringBuilder("new Uint8Array([");
        for (int i = 0; i < b.length; i++) {
            if (i > 0) sb.append(',');
            sb.append(b[i] & 0xFF);
        }
        sb.append("])");
        return sb.toString();
    }

    private static String loadHtml() throws IOException {
        try (InputStream in = appCtx.getAssets().open("potoken.html"); ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] b = new byte[8192]; int n; while ((n = in.read(b)) != -1) out.write(b, 0, n);
            return out.toString("UTF-8");
        }
    }
}
