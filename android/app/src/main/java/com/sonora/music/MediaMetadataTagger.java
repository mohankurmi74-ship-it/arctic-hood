package com.sonora.music;

import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.util.Log;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

/**
 * Pure-Java streaming FLAC and M4A/MP4 metadata tagger (based on BitChord's FlacTagger + Mp4Tagger).
 * Embeds Title, Artist, Album, Lyrics (LYRICS / ilst.©lyr) and Cover Art into downloaded audio files.
 */
final class MediaMetadataTagger {
    private static final String TAG = "SonoraTagger";
    private static final int FLAC_HEAD_MAX = 8 * 1024 * 1024;
    private static final int COVER_MAX_SIDE = 1000;

    static String detectExtension(File f, String hintMime) {
        try (FileInputStream in = new FileInputStream(f)) {
            byte[] h = new byte[12];
            int n = in.read(h);
            if (n >= 4 && h[0] == 'f' && h[1] == 'L' && h[2] == 'a' && h[3] == 'C') return "flac";
            if (n >= 8 && h[4] == 'f' && h[5] == 't' && h[6] == 'y' && h[7] == 'p') return "m4a";
            if (n >= 4 && (h[0] & 0xff) == 0x1A && (h[1] & 0xff) == 0x45 && (h[2] & 0xff) == 0xDF && (h[3] & 0xff) == 0xA3) return "webm";
            if (n >= 3 && h[0] == 'I' && h[1] == 'D' && h[2] == '3') return "mp3";
        } catch (Exception ignored) {}
        if (hintMime != null) {
            String m = hintMime.toLowerCase(Locale.ROOT);
            if (m.contains("flac")) return "flac";
            if (m.contains("mp4") || m.contains("m4a") || m.contains("alac") || m.contains("aac")) return "m4a";
            if (m.contains("webm")) return "webm";
        }
        return "m4a";
    }

    static byte[] fetchScaledCover(String coverUrl) {
        if (coverUrl == null || !coverUrl.startsWith("https://")) return null;
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL(coverUrl).openConnection();
            c.setConnectTimeout(6000);
            c.setReadTimeout(7000);
            c.setRequestProperty("User-Agent", PlayerClient.WEB_USER_AGENT);
            if (c.getResponseCode() != 200) return null;
            ByteArrayOutputStream ms = new ByteArrayOutputStream();
            try (InputStream in = c.getInputStream()) {
                byte[] buf = new byte[16384];
                int n;
                while ((n = in.read(buf)) != -1) {
                    if (ms.size() + n > 4 * 1024 * 1024) break;
                    ms.write(buf, 0, n);
                }
            }
            byte[] raw = ms.toByteArray();
            Bitmap bmp = BitmapFactory.decodeByteArray(raw, 0, raw.length);
            if (bmp == null) return null;
            int maxSide = Math.max(bmp.getWidth(), bmp.getHeight());
            Bitmap scaled = bmp;
            if (maxSide > COVER_MAX_SIDE) {
                float sc = (float) COVER_MAX_SIDE / maxSide;
                scaled = Bitmap.createScaledBitmap(bmp, Math.max(1, Math.round(bmp.getWidth() * sc)),
                    Math.max(1, Math.round(bmp.getHeight() * sc)), true);
                if (scaled != bmp) bmp.recycle();
            }
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            scaled.compress(Bitmap.CompressFormat.JPEG, 90, out);
            scaled.recycle();
            return out.toByteArray();
        } catch (Exception ignored) {
            return null;
        } finally {
            if (c != null) c.disconnect();
        }
    }

    static void embed(File file, String ext, String title, String artist, String album, String lyrics, byte[] jpegCover) {
        if (file == null || !file.isFile()) return;
        try {
            if ("flac".equals(ext)) {
                tagFlacStreaming(file, title, artist, album, lyrics, jpegCover);
            } else if ("m4a".equals(ext)) {
                if (file.length() > 64L * 1024 * 1024) return;
                byte[] orig = readAll(file);
                byte[] tagged = tagMp4(orig, title, artist, album, lyrics, jpegCover);
                if (tagged != orig) {
                    File tmp = new File(file.getParentFile(), file.getName() + ".tagtmp");
                    try (FileOutputStream fos = new FileOutputStream(tmp)) { fos.write(tagged); }
                    if (!tmp.renameTo(file)) tmp.delete();
                }
            }
        } catch (Throwable e) {
            Log.w(TAG, "Tag embed skipped: " + e.getMessage());
        }
    }

    // ---- Streaming FLAC VorbisComment + PICTURE ----
    private static void tagFlacStreaming(File file, String title, String artist, String album, String lyrics, byte[] cover) throws IOException {
        byte[] head = readPrefix(file, FLAC_HEAD_MAX);
        if (head.length < 42 || head[0] != 'f' || head[1] != 'L' || head[2] != 'a' || head[3] != 'C') return;

        List<int[]> blocks = new ArrayList<>(); // [type, startOffset, length]
        int off = 4;
        while (true) {
            if (off + 4 > head.length) return;
            int flags = head[off] & 0xFF;
            int len = ((head[off + 1] & 0xFF) << 16) | ((head[off + 2] & 0xFF) << 8) | (head[off + 3] & 0xFF);
            int start = off + 4;
            if (start + len > head.length) return;
            blocks.add(new int[]{flags & 0x7F, start, len});
            off = start + len;
            if ((flags & 0x80) != 0) break;
        }
        if (blocks.isEmpty() || blocks.get(0)[0] != 0) return; // STREAMINFO must be first

        byte[] vc = buildVorbisComment(title, artist, album, lyrics);
        byte[] pic = (cover != null && cover.length > 0) ? buildFlacPicture(cover) : null;
        if (vc == null && pic == null) return;

        List<Map.Entry<Integer, byte[]>> chain = new ArrayList<>();
        for (int[] b : blocks) {
            int t = b[0];
            if (t == 1 || t == 4 || (t == 6 && pic != null)) continue; // replace PADDING / VORBIS_COMMENT / PICTURE
            chain.add(new AbstractMap.SimpleEntry<>(t, Arrays.copyOfRange(head, b[1], b[1] + b[2])));
        }
        if (vc != null && vc.length <= 0xFFFFFF) chain.add(new AbstractMap.SimpleEntry<>(4, vc));
        if (pic != null && pic.length <= 0xFFFFFF) chain.add(new AbstractMap.SimpleEntry<>(6, pic));

        File tmp = new File(file.getParentFile(), file.getName() + ".flactag");
        try (OutputStream out = new BufferedOutputStream(new FileOutputStream(tmp), 65536);
             InputStream src = new BufferedInputStream(new FileInputStream(file), 65536)) {
            out.write(new byte[]{'f', 'L', 'a', 'C'});
            for (int i = 0; i < chain.size(); i++) {
                int t = chain.get(i).getKey();
                byte[] pl = chain.get(i).getValue();
                out.write(i == chain.size() - 1 ? (t | 0x80) : t);
                out.write((pl.length >>> 16) & 0xFF);
                out.write((pl.length >>> 8) & 0xFF);
                out.write(pl.length & 0xFF);
                out.write(pl);
            }
            skipFully(src, off);
            byte[] buf = new byte[65536];
            int n;
            while ((n = src.read(buf)) != -1) out.write(buf, 0, n);
        }
        if (!tmp.renameTo(file)) tmp.delete();
    }

    private static byte[] buildVorbisComment(String title, String artist, String album, String lyrics) throws IOException {
        List<String> fields = new ArrayList<>();
        if (title != null && !title.trim().isEmpty()) fields.add("TITLE=" + title.trim());
        if (artist != null && !artist.trim().isEmpty()) fields.add("ARTIST=" + artist.trim());
        if (album != null && !album.trim().isEmpty()) fields.add("ALBUM=" + album.trim());
        if (lyrics != null && !lyrics.trim().isEmpty()) fields.add("LYRICS=" + lyrics);
        if (fields.isEmpty()) return null;
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        byte[] vendor = "Sonora/2.4".getBytes(StandardCharsets.UTF_8);
        writeLe32(out, vendor.length);
        out.write(vendor);
        writeLe32(out, fields.size());
        for (String f : fields) {
            byte[] fb = f.getBytes(StandardCharsets.UTF_8);
            writeLe32(out, fb.length);
            out.write(fb);
        }
        return out.toByteArray();
    }

    private static byte[] buildFlacPicture(byte[] cover) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream(cover.length + 64);
        writeBe32(out, 3); // Front cover
        byte[] mime = "image/jpeg".getBytes(StandardCharsets.ISO_8859_1);
        writeBe32(out, mime.length);
        out.write(mime);
        writeBe32(out, 0); // desc len
        writeBe32(out, 0); writeBe32(out, 0); writeBe32(out, 0); writeBe32(out, 0);
        writeBe32(out, cover.length);
        out.write(cover);
        return out.toByteArray();
    }

    // ---- M4A / MP4 iTunes ilst tagger ----
    private static final class BoxRef {
        final int offset, headerLen, size; final long rawSize32; final String type;
        BoxRef(int o, int h, int s, long r, String t) { offset = o; headerLen = h; size = s; rawSize32 = r; type = t; }
        int contentOffset() { return offset + headerLen; }
        int end() { return offset + size; }
    }

    private static byte[] tagMp4(byte[] bytes, String title, String artist, String album, String lyrics, byte[] cover) throws IOException {
        List<byte[]> items = new ArrayList<>();
        if (title != null && !title.trim().isEmpty()) items.add(ilstTextItem("\u00A9nam", title.trim()));
        if (artist != null && !artist.trim().isEmpty()) items.add(ilstTextItem("\u00A9ART", artist.trim()));
        if (album != null && !album.trim().isEmpty()) items.add(ilstTextItem("\u00A9alb", album.trim()));
        if (lyrics != null && !lyrics.trim().isEmpty()) items.add(ilstTextItem("\u00A9lyr", lyrics));
        if (cover != null && cover.length > 0) items.add(ilstCoverItem(cover));
        if (items.isEmpty()) return bytes;

        BoxRef moov = null;
        for (BoxRef b : parseBoxes(bytes, 0, bytes.length)) if ("moov".equals(b.type)) { moov = b; break; }
        if (moov == null) return bytes;

        byte[] ilst = box("ilst", concat(items));
        ByteArrayOutputStream metaPl = new ByteArrayOutputStream();
        metaPl.write(new byte[4]); // FullBox version/flags
        metaPl.write(box("hdlr", new byte[]{0,0,0,0, 0,0,0,0, 'm','d','i','r', 'a','p','p','l', 0,0,0,0, 0,0,0,0, 0}));
        metaPl.write(ilst);
        byte[] udta = box("udta", box("meta", metaPl.toByteArray()));

        int insertAt = moov.end(), delta = udta.length;
        byte[] prefix = Arrays.copyOf(bytes, insertAt);
        if (moov.rawSize32 != 0L) {
            if (moov.headerLen == 16) writeU64(prefix, moov.offset + 8, (long) moov.size + delta);
            else writeU32(prefix, moov.offset, (long) moov.size + delta);
        }
        List<BoxRef> offBoxes = new ArrayList<>();
        collectOffsetBoxes(bytes, moov, offBoxes);
        for (BoxRef b : offBoxes) {
            if ("stco".equals(b.type)) {
                int base = b.contentOffset() + 4;
                int count = (int) readU32(prefix, base);
                for (int i = 0, p = base + 4; i < count && p + 4 <= prefix.length; i++, p += 4) {
                    long o = readU32(prefix, p);
                    if (o >= insertAt) writeU32(prefix, p, o + delta);
                }
            } else if ("co64".equals(b.type)) {
                int base = b.contentOffset() + 4;
                int count = (int) readU32(prefix, base);
                for (int i = 0, p = base + 4; i < count && p + 8 <= prefix.length; i++, p += 8) {
                    long o = readU64(prefix, p);
                    if (o >= insertAt) writeU64(prefix, p, o + delta);
                }
            }
        }
        byte[] out = new byte[bytes.length + delta];
        System.arraycopy(prefix, 0, out, 0, prefix.length);
        System.arraycopy(udta, 0, out, prefix.length, udta.length);
        System.arraycopy(bytes, insertAt, out, prefix.length + udta.length, bytes.length - insertAt);
        return out;
    }

    private static void collectOffsetBoxes(byte[] bytes, BoxRef b, List<BoxRef> out) {
        if ("stco".equals(b.type) || "co64".equals(b.type)) { out.add(b); return; }
        if ("moov".equals(b.type) || "trak".equals(b.type) || "mdia".equals(b.type) || "minf".equals(b.type) || "stbl".equals(b.type)) {
            for (BoxRef c : parseBoxes(bytes, b.contentOffset(), b.end())) collectOffsetBoxes(bytes, c, out);
        }
    }

    private static List<BoxRef> parseBoxes(byte[] bytes, int start, int end) {
        List<BoxRef> out = new ArrayList<>();
        int pos = start;
        while (pos + 8 <= end) {
            long sz32 = readU32(bytes, pos);
            String t = new String(bytes, pos + 4, 4, StandardCharsets.ISO_8859_1);
            int h = 8;
            long sz = sz32;
            if (sz32 == 1L) { if (pos + 16 > end) break; sz = readU64(bytes, pos + 8); h = 16; }
            else if (sz32 == 0L) sz = end - pos;
            if (sz < h || pos + sz > end || sz > Integer.MAX_VALUE) break;
            out.add(new BoxRef(pos, h, (int) sz, sz32, t));
            pos += (int) sz;
        }
        return out;
    }

    private static byte[] ilstTextItem(String atom, String value) throws IOException {
        byte[] val = value.getBytes(StandardCharsets.UTF_8);
        byte[] dataPl = new byte[8 + val.length];
        writeU32(dataPl, 0, 1); // UTF-8
        System.arraycopy(val, 0, dataPl, 8, val.length);
        return box(atom, box("data", dataPl));
    }

    private static byte[] ilstCoverItem(byte[] jpeg) throws IOException {
        byte[] dataPl = new byte[8 + jpeg.length];
        writeU32(dataPl, 0, 13); // JPEG
        System.arraycopy(jpeg, 0, dataPl, 8, jpeg.length);
        return box("covr", box("data", dataPl));
    }

    private static byte[] box(String type, byte[] payload) {
        byte[] out = new byte[8 + payload.length];
        writeU32(out, 0, out.length);
        byte[] tb = type.getBytes(StandardCharsets.ISO_8859_1);
        System.arraycopy(tb, 0, out, 4, 4);
        System.arraycopy(payload, 0, out, 8, payload.length);
        return out;
    }

    private static byte[] concat(List<byte[]> parts) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        for (byte[] p : parts) out.write(p);
        return out.toByteArray();
    }

    private static void writeLe32(OutputStream o, int v) throws IOException {
        o.write(v & 0xFF); o.write((v >>> 8) & 0xFF); o.write((v >>> 16) & 0xFF); o.write((v >>> 24) & 0xFF);
    }
    private static void writeBe32(OutputStream o, int v) throws IOException {
        o.write((v >>> 24) & 0xFF); o.write((v >>> 16) & 0xFF); o.write((v >>> 8) & 0xFF); o.write(v & 0xFF);
    }
    private static long readU32(byte[] b, int o) {
        return ((b[o] & 0xFFL) << 24) | ((b[o+1] & 0xFFL) << 16) | ((b[o+2] & 0xFFL) << 8) | (b[o+3] & 0xFFL);
    }
    private static long readU64(byte[] b, int o) {
        long v = 0; for (int i = 0; i < 8; i++) v = (v << 8) | (b[o + i] & 0xFFL); return v;
    }
    private static void writeU32(byte[] b, int o, long v) {
        b[o] = (byte)(v >>> 24); b[o+1] = (byte)(v >>> 16); b[o+2] = (byte)(v >>> 8); b[o+3] = (byte)v;
    }
    private static void writeU64(byte[] b, int o, long v) {
        for (int i = 0; i < 8; i++) b[o + i] = (byte)(v >>> (8 * (7 - i)));
    }
    private static byte[] readPrefix(File f, int max) throws IOException {
        int cap = (int) Math.min(max, f.length());
        byte[] buf = new byte[cap];
        try (InputStream in = new FileInputStream(f)) {
            int off = 0, n;
            while (off < cap && (n = in.read(buf, off, cap - off)) != -1) off += n;
            return off == cap ? buf : Arrays.copyOf(buf, off);
        }
    }
    private static byte[] readAll(File f) throws IOException {
        byte[] b = new byte[(int) f.length()];
        try (InputStream in = new FileInputStream(f)) {
            int off = 0, n;
            while (off < b.length && (n = in.read(b, off, b.length - off)) != -1) off += n;
            return b;
        }
    }
    private static void skipFully(InputStream in, long count) throws IOException {
        long left = count;
        while (left > 0) {
            long s = in.skip(left);
            if (s > 0) left -= s;
            else { if (in.read() == -1) throw new EOFException(); left--; }
        }
    }
}
