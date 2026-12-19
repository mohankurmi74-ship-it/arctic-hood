package com.sonora.music;

import android.content.Context;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;
import android.webkit.ConsoleMessage;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.SequenceInputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.TimeUnit;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import org.json.JSONArray;
import org.json.JSONObject;

/**
 * Deciphers YouTube `signatureCipher` (`s`) and `n` throttle parameters using YouTube's live
 * player `base.js` executed inside an isolated warm WebView, using ZemerTeam's player_configs.json
 * with local regex extraction fallback on `base.js`.
 */
final class YouTubeCipherSolver {
    private static final String TAG = "SonoraCipher";
    private static final String ZEMER_CONFIG_URL = "https://raw.githubusercontent.com/ZemerTeam/zemer-cipher/main/player_configs.json";
    private static final Pattern HASH_PAT = Pattern.compile("player\\\\?/([0-9a-f]{8})\\\\?/");
    private static final Pattern STS_PAT = Pattern.compile("signatureTimestamp\\s*:\\s*(\\d{4,6})");
    private static final Pattern NCLASS_PAT = Pattern.compile("new\\s+g\\.([A-Za-z0-9_$]+)\\([^,]+,!0\\)\\)\\.get\\(\"n\"\\)");
    private static final Pattern SIG_PAT = Pattern.compile("([A-Za-z0-9_$]+\\(\\d+,\\d+,)[A-Za-z0-9_$]+\\(\\d+,\\d+,([A-Za-z0-9_$.]+)\\)\\)");
    private static final long CONFIG_TTL_MS = 6L * 60 * 60 * 1000L;

    static final class CipherItem {
        final String url;
        final String s;
        final String sp;
        CipherItem(String url, String s, String sp) {
            this.url = url == null ? "" : url;
            this.s = s == null ? "" : s;
            this.sp = sp == null || sp.isEmpty() ? "sig" : sp;
        }
    }

    private static final class PlayerState {
        final String hash;
        final File baseFile;
        final int tailOffset;
        final int sts;
        final String sigExpr;
        final String nClass;
        PlayerState(String hash, File baseFile, int tailOffset, int sts, String sigExpr, String nClass) {
            this.hash = hash;
            this.baseFile = baseFile;
            this.tailOffset = tailOffset;
            this.sts = sts;
            this.sigExpr = sigExpr;
            this.nClass = nClass;
        }
    }

    private static volatile Context appCtx;
    private static final Handler main = new Handler(Looper.getMainLooper());
    private static final Object lock = new Object();
    private static volatile PlayerState state;
    private static volatile long lastCheckedMs;
    private static volatile WebView webView;
    private static volatile String loadedHash;

    static void init(Context ctx) {
        if (appCtx == null && ctx != null) appCtx = ctx.getApplicationContext();
    }

    static int getSts() {
        try {
            PlayerState s = ensureState();
            return s != null && s.sts > 0 ? s.sts : 20800;
        } catch (Exception e) {
            return 20800;
        }
    }

    static List<String> decipher(List<CipherItem> items) {
        List<String> out = new ArrayList<>(items.size());
        for (CipherItem it : items) out.add(it.url);
        if (appCtx == null || items.isEmpty()) return out;
        try {
            PlayerState st = ensureState();
            if (st == null || st.tailOffset <= 0) return out;
            ensureWebReady(st);

            JSONArray arr = new JSONArray();
            for (CipherItem it : items) {
                arr.put(new JSONObject().put("url", it.url).put("s", it.s));
            }
            CompletableFuture<String> fut = new CompletableFuture<>();
            final String js = "(function(){try{return typeof window.__sonoraCipher==='function'?window.__sonoraCipher(" + arr.toString() + "):'';}catch(e){return '';}})()";
            main.post(() -> {
                if (webView == null) { fut.complete(""); return; }
                webView.evaluateJavascript(js, res -> fut.complete(res == null ? "" : res));
            });
            String raw = fut.get(6, TimeUnit.SECONDS);
            if (raw == null || raw.length() < 4 || "null".equals(raw)) return out;
            Object decoded = new org.json.JSONTokener(raw).nextValue();
            if (!(decoded instanceof String)) return out;
            JSONArray solved = new JSONArray((String) decoded);
            for (int i = 0; i < Math.min(items.size(), solved.length()); i++) {
                JSONObject row = solved.optJSONObject(i);
                CipherItem it = items.get(i);
                if (row == null) continue;
                String u = it.url;
                String decN = row.optString("n", "");
                if (!decN.isEmpty()) {
                    u = replaceQueryParam(u, "n", decN);
                }
                if (!it.s.isEmpty()) {
                    String decSig = row.optString("sig", "");
                    if (decSig.isEmpty()) continue;
                    u += (u.contains("?") ? "&" : "?") + URLEncoder.encode(it.sp, "UTF-8") + "=" + URLEncoder.encode(decSig, "UTF-8");
                }
                out.set(i, u);
            }
        } catch (Exception e) {
            Log.w(TAG, "decipher failed: " + e.getMessage());
        }
        return out;
    }

    private static String replaceQueryParam(String url, String key, String value) {
        try {
            Uri u = Uri.parse(url);
            if (u.getQueryParameter(key) == null) return url;
            Uri.Builder b = u.buildUpon().clearQuery();
            for (String k : u.getQueryParameterNames()) {
                b.appendQueryParameter(k, key.equals(k) ? value : u.getQueryParameter(k));
            }
            return b.build().toString();
        } catch (Exception e) {
            return url;
        }
    }

    private static PlayerState ensureState() throws Exception {
        synchronized (lock) {
            long now = System.currentTimeMillis();
            if (state != null && (now - lastCheckedMs) < CONFIG_TTL_MS && state.baseFile.isFile()) {
                return state;
            }
            if (appCtx == null) return null;

            String iframeJs = fetchText("https://www.youtube.com/iframe_api", 6000);
            Matcher hm = HASH_PAT.matcher(iframeJs);
            if (!hm.find()) throw new IOException("No YouTube player hash");
            String hash = hm.group(1);

            File cacheDir = appCtx.getCacheDir();
            File baseFile = new File(cacheDir, "yt_base_" + hash + ".js");
            if (!baseFile.isFile() || baseFile.length() < 500_000L) {
                downloadToFile("https://www.youtube.com/s/player/" + hash + "/player_ias.vflset/en_US/base.js", baseFile);
            }
            String baseText = readFileUtf8(baseFile);
            int tailOffset = baseText.lastIndexOf("})(_yt_player);");
            if (tailOffset < 0) tailOffset = baseText.lastIndexOf("})(this._yt_player");

            int sts = 0;
            String sigExpr = "";
            String nClass = "";

            // 1. Check cached or live ZemerTeam player_configs.json for exact verified sig/nClass/sts
            File cfgFile = new File(cacheDir, "yt_cfg_" + hash + ".json");
            JSONObject cfgEntry = null;
            if (cfgFile.isFile()) {
                try { cfgEntry = new JSONObject(readFileUtf8(cfgFile)); } catch (Exception ignored) {}
            }
            if (cfgEntry == null) {
                try {
                    String all = fetchText(ZEMER_CONFIG_URL, 5000);
                    JSONObject root = new JSONObject(all);
                    JSONObject players = root.optJSONObject("players");
                    if (players != null && players.has(hash)) {
                        cfgEntry = players.getJSONObject(hash);
                        writeFileUtf8(cfgFile, cfgEntry.toString());
                    }
                } catch (Exception e) {
                    Log.w(TAG, "Zemer config fetch skipped: " + e.getMessage());
                }
            }
            if (cfgEntry != null) {
                sts = cfgEntry.optInt("sts", 0);
                sigExpr = cfgEntry.optString("sig", "");
                nClass = cfgEntry.optString("nClass", "");
            }

            // 2. Local regex extraction from base.js fills any missing pieces
            if (sts <= 0) {
                Matcher sm = STS_PAT.matcher(baseText);
                if (sm.find()) sts = Integer.parseInt(sm.group(1));
            }
            if (nClass.isEmpty()) {
                Matcher nm = NCLASS_PAT.matcher(baseText);
                if (nm.find()) nClass = nm.group(1);
            }
            if (sigExpr.isEmpty()) {
                Matcher sg = SIG_PAT.matcher(baseText);
                if (sg.find()) sigExpr = sg.group(1) + "INPUT)";
            }

            if (sts <= 0) sts = 20800;
            state = new PlayerState(hash, baseFile, tailOffset, sts, sigExpr, nClass);
            lastCheckedMs = now;
            Log.i(TAG, "Player ready hash=" + hash + " sts=" + sts + " nClass=" + nClass + " sig=" + sigExpr);
            return state;
        }
    }

    private static void ensureWebReady(PlayerState st) throws Exception {
        synchronized (lock) {
            if (webView != null && st.hash.equals(loadedHash)) return;
            final WebView old = webView;
            webView = null;
            loadedHash = null;
            if (old != null) main.post(() -> { try { old.loadUrl("about:blank"); old.destroy(); } catch (Exception ignored) {} });

            CompletableFuture<Void> ready = new CompletableFuture<>();
            String sigBody = st.sigExpr.isEmpty() ? "''" : st.sigExpr;
            String nProp = JSONObject.quote(st.nClass);
            String hook = ";window.__sonoraCipher=function(items){var out=[];for(var i=0;i<items.length;i++){var it=items[i],dn='',ds='';try{if(" +
                (!st.nClass.isEmpty() ? "typeof g!=='undefined'&&g[" + nProp + "]" : "false") +
                "&&it.url){dn=(new g[" + nProp + "](it.url,!0)).get('n')||'';}}catch(e){}try{if(it.s){var INPUT=it.s;ds=" + sigBody +
                ";}}catch(e){}out.push({n:String(dn||''),sig:String(ds||'')});}return JSON.stringify(out);};";

            String scriptUrl = "https://www.youtube.com/__sonora_cipher_" + st.hash + ".js";
            String html = "<!DOCTYPE html><html><head><meta charset='utf-8'></head><body>" +
                "<script src='" + scriptUrl + "'></script>" +
                "<script>try{if(typeof window.__sonoraCipher==='function')SonoraCipher.onReady();}catch(e){}</script>" +
                "</body></html>";

            main.post(() -> {
                try {
                    WebView w = new WebView(appCtx);
                    WebSettings s = w.getSettings();
                    s.setJavaScriptEnabled(true);
                    s.setUserAgentString(PlayerClient.WEB_USER_AGENT);
                    w.addJavascriptInterface(new Object() {
                        @android.webkit.JavascriptInterface public void onReady() {
                            if (!ready.isDone()) ready.complete(null);
                        }
                    }, "SonoraCipher");
                    w.setWebChromeClient(new WebChromeClient() {
                        @Override public boolean onConsoleMessage(ConsoleMessage m) {
                            return true;
                        }
                    });
                    w.setWebViewClient(new WebViewClient() {
                        @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest req) {
                            String u = req.getUrl().toString();
                            if (scriptUrl.equals(u)) {
                                try {
                                    byte[] raw = readFileBytes(st.baseFile);
                                    int split = Math.min(st.tailOffset, raw.length);
                                    List<InputStream> parts = Arrays.asList(
                                        new ByteArrayInputStream(raw, 0, split),
                                        new ByteArrayInputStream(hook.getBytes(StandardCharsets.UTF_8)),
                                        new ByteArrayInputStream(raw, split, raw.length - split)
                                    );
                                    return new WebResourceResponse("application/javascript", "utf-8",
                                        new SequenceInputStream(Collections.enumeration(parts)));
                                } catch (Exception e) {
                                    if (!ready.isDone()) ready.completeExceptionally(e);
                                }
                            }
                            return new WebResourceResponse("text/plain", "utf-8", new ByteArrayInputStream(new byte[0]));
                        }
                        @Override public void onPageFinished(WebView view, String url) {
                            if (!ready.isDone()) ready.complete(null);
                        }
                    });
                    webView = w;
                    loadedHash = st.hash;
                    w.loadDataWithBaseURL("https://www.youtube.com/", html, "text/html", "utf-8", null);
                } catch (Exception e) {
                    if (!ready.isDone()) ready.completeExceptionally(e);
                }
            });
            ready.get(12, TimeUnit.SECONDS);
        }
    }

    private static String fetchText(String url, int timeoutMs) throws IOException {
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        try {
            c.setConnectTimeout(timeoutMs);
            c.setReadTimeout(timeoutMs);
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            if (c.getResponseCode() >= 400) throw new IOException("HTTP " + c.getResponseCode() + " for " + url);
            try (InputStream in = c.getInputStream(); ByteArrayOutputStream out = new ByteArrayOutputStream()) {
                byte[] b = new byte[16384];
                int n;
                while ((n = in.read(b)) != -1) out.write(b, 0, n);
                return out.toString("UTF-8");
            }
        } finally {
            c.disconnect();
        }
    }

    private static void downloadToFile(String url, File dest) throws IOException {
        File tmp = new File(dest.getAbsolutePath() + ".tmp");
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        try {
            c.setConnectTimeout(8000);
            c.setReadTimeout(15000);
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            if (c.getResponseCode() >= 400) throw new IOException("HTTP " + c.getResponseCode());
            try (InputStream in = c.getInputStream(); FileOutputStream out = new FileOutputStream(tmp)) {
                byte[] b = new byte[32768];
                int n;
                while ((n = in.read(b)) != -1) out.write(b, 0, n);
            }
            if (!tmp.renameTo(dest)) {
                byte[] bytes = readFileBytes(tmp);
                try (FileOutputStream out = new FileOutputStream(dest)) { out.write(bytes); }
                tmp.delete();
            }
        } finally {
            c.disconnect();
        }
    }

    private static byte[] readFileBytes(File f) throws IOException {
        byte[] buf = new byte[(int) f.length()];
        try (FileInputStream in = new FileInputStream(f)) {
            int off = 0, n;
            while (off < buf.length && (n = in.read(buf, off, buf.length - off)) != -1) off += n;
        }
        return buf;
    }

    private static String readFileUtf8(File f) throws IOException {
        return new String(readFileBytes(f), StandardCharsets.UTF_8);
    }

    private static void writeFileUtf8(File f, String content) throws IOException {
        try (FileOutputStream out = new FileOutputStream(f)) {
            out.write(content.getBytes(StandardCharsets.UTF_8));
        }
    }
}
