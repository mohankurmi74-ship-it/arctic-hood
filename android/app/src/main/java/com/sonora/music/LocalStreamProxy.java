package com.sonora.music;

import android.util.Log;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;

/**
 * Loopback HTTP range-chunking proxy implementing BitChord's ChunkedDataSource strategy:
 * Android MediaPlayer connects to 127.0.0.1 and reads continuously or seeks at any byte offset,
 * while upstream requests to googlevideo / lossless FLAC servers are split into bounded 512 KB / 1 MB
 * Range chunks with exact PlayerClient headers to prevent 15 KB/s stream throttling.
 */
final class LocalStreamProxy {
    private static final String TAG = "SonoraProxy";
    private static final Pattern REQ_RANGE = Pattern.compile("bytes=(\\d*)-(\\d*)", Pattern.CASE_INSENSITIVE);
    private static final Pattern RESP_RANGE = Pattern.compile("bytes (\\d+)-(\\d+)/(\\d+|\\*)", Pattern.CASE_INSENSITIVE);

    static final class Target {
        final String url;
        final Map<String, String> headers;
        final String mimeType;
        volatile long totalLength;
        Target(String url, Map<String, String> headers, String mimeType, long totalLength) {
            this.url = url;
            this.headers = headers == null ? Collections.emptyMap() : new LinkedHashMap<>(headers);
            this.mimeType = mimeType == null || mimeType.isEmpty() ? "audio/mp4" : mimeType.split(";")[0].trim();
            this.totalLength = totalLength;
        }
    }

    private final Map<String, Target> targets = new ConcurrentHashMap<>();
    private final ExecutorService workers = Executors.newCachedThreadPool();
    private ServerSocket server;
    private volatile int port = -1;
    private volatile boolean closed;

    void start() throws IOException {
        if (server != null) return;
        server = new ServerSocket(0, 16, InetAddress.getByName("127.0.0.1"));
        port = server.getLocalPort();
        Thread acceptThread = new Thread(() -> {
            while (!closed && !server.isClosed()) {
                try {
                    Socket sock = server.accept();
                    workers.execute(() -> handleClient(sock));
                } catch (IOException ignored) {
                    if (closed) break;
                }
            }
        }, "SonoraProxyAccept");
        acceptThread.setDaemon(true);
        acceptThread.start();
        Log.i(TAG, "Started LocalStreamProxy on 127.0.0.1:" + port);
    }

    String register(String url, Map<String, String> headers, String mimeType, long contentLength) throws IOException {
        start();
        String token = UUID.randomUUID().toString().replace("-", "");
        if (targets.size() > 24) targets.clear();
        long clen = YouTubeStreamResolver.parseClen(url, contentLength);
        targets.put(token, new Target(url, headers, mimeType, clen));
        return "http://127.0.0.1:" + port + "/s/" + token;
    }

    void shutdown() {
        closed = true;
        targets.clear();
        try { if (server != null) server.close(); } catch (IOException ignored) {}
        workers.shutdownNow();
    }

    private void handleClient(Socket sock) {
        try (Socket s = sock) {
            s.setSoTimeout(20000);
            BufferedReader br = new BufferedReader(new InputStreamReader(s.getInputStream(), "US-ASCII"));
            OutputStream out = new BufferedOutputStream(s.getOutputStream(), 32768);
            String reqLine = br.readLine();
            if (reqLine == null) return;
            String[] parts = reqLine.split(" ");
            if (parts.length < 2) return;
            String method = parts[0].toUpperCase(Locale.ROOT);
            String path = parts[1];

            String rangeHeader = null;
            String line;
            while ((line = br.readLine()) != null && !line.isEmpty()) {
                int colon = line.indexOf(':');
                if (colon > 0 && "range".equalsIgnoreCase(line.substring(0, colon).trim())) {
                    rangeHeader = line.substring(colon + 1).trim();
                }
            }

            if (!path.startsWith("/s/")) { writeError(out, 404); return; }
            String token = path.substring(3);
            int q = token.indexOf('?');
            if (q >= 0) token = token.substring(0, q);
            Target tgt = targets.get(token);
            if (tgt == null) { writeError(out, 404); return; }

            // Ensure totalLength is discovered once if unknown (common for non-googlevideo lossless streams)
            if (tgt.totalLength <= 0) {
                tgt.totalLength = discoverLength(tgt);
            }
            long total = tgt.totalLength;

            long reqStart = 0;
            long reqEnd = total > 0 ? total - 1 : -1;
            boolean hasRange = false;
            if (rangeHeader != null) {
                Matcher m = REQ_RANGE.matcher(rangeHeader);
                if (m.find()) {
                    hasRange = true;
                    String sStart = m.group(1), sEnd = m.group(2);
                    if (!sStart.isEmpty()) reqStart = Long.parseLong(sStart);
                    if (!sEnd.isEmpty()) reqEnd = Long.parseLong(sEnd);
                    if (total > 0 && reqEnd >= total) reqEnd = total - 1;
                }
            }

            if (total > 0 && reqStart >= total) {
                out.write(("HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */" + total + "\r\nConnection: close\r\n\r\n").getBytes("US-ASCII"));
                out.flush();
                return;
            }

            // If upstream has unknown total length, pass through directly.
            if (total <= 0) {
                streamPassthrough(tgt, method, hasRange ? reqStart : -1, out);
                return;
            }

            long contentLen = (reqEnd - reqStart) + 1;
            StringBuilder hdr = new StringBuilder();
            hdr.append(hasRange ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
            hdr.append("Content-Type: ").append(tgt.mimeType).append("\r\n");
            hdr.append("Accept-Ranges: bytes\r\n");
            hdr.append("Content-Length: ").append(contentLen).append("\r\n");
            if (hasRange) hdr.append("Content-Range: bytes ").append(reqStart).append("-").append(reqEnd).append("/").append(total).append("\r\n");
            hdr.append("Connection: close\r\n\r\n");
            out.write(hdr.toString().getBytes("US-ASCII"));
            out.flush();
            if ("HEAD".equals(method)) return;

            long chunkMax = PlayerClient.rangeBytesFor(tgt.url);
            long pos = reqStart;
            byte[] buf = new byte[32768];
            while (pos <= reqEnd && !closed) {
                long end = Math.min(reqEnd, pos + chunkMax - 1);
                if (!fetchUpstreamChunk(tgt, pos, end, out, buf)) break;
                pos = end + 1;
            }
            out.flush();
        } catch (Exception ignored) {}
    }

    private long discoverLength(Target tgt) {
        HttpURLConnection conn = null;
        try {
            conn = (HttpURLConnection) new URL(tgt.url).openConnection();
            conn.setConnectTimeout(6000);
            conn.setReadTimeout(6000);
            conn.setRequestProperty("Accept-Encoding", "identity");
            conn.setRequestProperty("Range", "bytes=0-1");
            for (Map.Entry<String, String> e : tgt.headers.entrySet()) conn.setRequestProperty(e.getKey(), e.getValue());
            int code = conn.getResponseCode();
            if (code == 206) {
                Matcher m = RESP_RANGE.matcher(String.valueOf(conn.getHeaderField("Content-Range")));
                if (m.find() && !"*".equals(m.group(3))) return Long.parseLong(m.group(3));
            } else if (code == 200) {
                long cl = conn.getContentLengthLong();
                if (cl > 0) return cl;
            }
        } catch (Exception ignored) {
        } finally {
            if (conn != null) conn.disconnect();
        }
        return -1L;
    }

    private boolean fetchUpstreamChunk(Target tgt, long start, long end, OutputStream out, byte[] buf) throws IOException {
        for (int retry = 0; retry < 2; retry++) {
            HttpURLConnection conn = null;
            try {
                conn = (HttpURLConnection) new URL(tgt.url).openConnection();
                conn.setConnectTimeout(7000);
                conn.setReadTimeout(12000);
                conn.setRequestProperty("Accept-Encoding", "identity");
                conn.setRequestProperty("Range", "bytes=" + start + "-" + end);
                for (Map.Entry<String, String> e : tgt.headers.entrySet()) conn.setRequestProperty(e.getKey(), e.getValue());
                int code = conn.getResponseCode();
                if (code != 200 && code != 206) {
                    Log.w(TAG, "Upstream HTTP " + code + " for range " + start + "-" + end);
                    return false;
                }
                long expected = (end - start) + 1;
                long written = 0;
                try (InputStream in = conn.getInputStream()) {
                    if (code == 200 && start > 0) skipFully(in, start);
                    int n;
                    while (written < expected && (n = in.read(buf, 0, (int) Math.min(buf.length, expected - written))) != -1) {
                        out.write(buf, 0, n);
                        written += n;
                    }
                    out.flush();
                }
                return written > 0;
            } catch (SocketException | SocketTimeoutException ex) {
                if (retry == 1) throw ex;
            } finally {
                if (conn != null) conn.disconnect();
            }
        }
        return false;
    }

    private void streamPassthrough(Target tgt, String method, long start, OutputStream out) throws IOException {
        HttpURLConnection conn = null;
        try {
            conn = (HttpURLConnection) new URL(tgt.url).openConnection();
            conn.setRequestMethod(method);
            conn.setConnectTimeout(8000);
            conn.setReadTimeout(15000);
            conn.setRequestProperty("Accept-Encoding", "identity");
            if (start >= 0) conn.setRequestProperty("Range", "bytes=" + start + "-");
            for (Map.Entry<String, String> e : tgt.headers.entrySet()) conn.setRequestProperty(e.getKey(), e.getValue());
            int code = conn.getResponseCode();
            if (code != 200 && code != 206) { writeError(out, code); return; }
            StringBuilder hdr = new StringBuilder();
            hdr.append("HTTP/1.1 ").append(code).append(" OK\r\n");
            hdr.append("Content-Type: ").append(tgt.mimeType).append("\r\n");
            long cl = conn.getContentLengthLong();
            if (cl > 0) hdr.append("Content-Length: ").append(cl).append("\r\n");
            String cr = conn.getHeaderField("Content-Range");
            if (cr != null) hdr.append("Content-Range: ").append(cr).append("\r\n");
            hdr.append("Connection: close\r\n\r\n");
            out.write(hdr.toString().getBytes("US-ASCII"));
            out.flush();
            if ("HEAD".equals(method)) return;
            try (InputStream in = conn.getInputStream()) {
                byte[] buf = new byte[32768];
                int n;
                while ((n = in.read(buf)) != -1) out.write(buf, 0, n);
                out.flush();
            }
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private static void skipFully(InputStream in, long count) throws IOException {
        long left = count;
        byte[] tmp = new byte[8192];
        while (left > 0) {
            int n = in.read(tmp, 0, (int) Math.min(tmp.length, left));
            if (n == -1) break;
            left -= n;
        }
    }

    private static void writeError(OutputStream out, int code) throws IOException {
        out.write(("HTTP/1.1 " + code + " Error\r\nConnection: close\r\n\r\n").getBytes("US-ASCII"));
        out.flush();
    }
}
