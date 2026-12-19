package com.sonora.music;

import android.content.Context;
import android.media.*;
import android.net.Uri;
import java.io.File;
import java.nio.ByteBuffer;
import org.json.*;

/**
 * Decodes local / offline audio in a background pass via MediaExtractor + MediaCodec
 * to find extended silent spans (>450 ms below -42 dBFS) for seamless Skip Silence.
 */
final class SilenceSkipper {
    private static final int SILENCE_THRESHOLD_RMS = 260; // ~ -42 dBFS in 16-bit PCM
    private static final long MIN_SILENCE_US = 450_000L;
    private static final long EDGE_MARGIN_MS = 120L;

    static JSONArray analyze(Context ctx, File localFile, String contentUri) {
        JSONArray spans = new JSONArray();
        MediaExtractor ex = new MediaExtractor();
        MediaCodec dec = null;
        try {
            if (localFile != null && localFile.isFile()) ex.setDataSource(localFile.getAbsolutePath());
            else if (contentUri != null && !contentUri.isEmpty()) ex.setDataSource(ctx, Uri.parse(contentUri), null);
            else return spans;

            int trackIdx = -1;
            MediaFormat fmt = null;
            for (int i = 0; i < ex.getTrackCount(); i++) {
                MediaFormat f = ex.getTrackFormat(i);
                String mime = f.getString(MediaFormat.KEY_MIME);
                if (mime != null && mime.startsWith("audio/")) { trackIdx = i; fmt = f; break; }
            }
            if (trackIdx < 0 || fmt == null) return spans;
            ex.selectTrack(trackIdx);

            String mime = fmt.getString(MediaFormat.KEY_MIME);
            dec = MediaCodec.createDecoderByType(mime);
            dec.configure(fmt, null, null, 0);
            dec.start();

            MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
            boolean inDone = false, outDone = false;
            long silentStartUs = -1, lastPtsUs = 0;
            final int limitLoops = 24000; // cap CPU work on abnormally long files
            int loops = 0;

            while (!outDone && !Thread.currentThread().isInterrupted() && ++loops < limitLoops) {
                if (!inDone) {
                    int inIdx = dec.dequeueInputBuffer(4000);
                    if (inIdx >= 0) {
                        ByteBuffer ib = dec.getInputBuffer(inIdx);
                        int sz = ex.readSampleData(ib, 0);
                        if (sz < 0) {
                            dec.queueInputBuffer(inIdx, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
                            inDone = true;
                        } else {
                            dec.queueInputBuffer(inIdx, 0, sz, ex.getSampleTime(), 0);
                            ex.advance();
                        }
                    }
                }
                int outIdx = dec.dequeueOutputBuffer(info, 4000);
                if (outIdx >= 0) {
                    if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) outDone = true;
                    ByteBuffer ob = dec.getOutputBuffer(outIdx);
                    if (ob != null && info.size >= 4) {
                        ob.position(info.offset);
                        ob.limit(info.offset + info.size);
                        long rms = computeRms16(ob, info.size);
                        lastPtsUs = info.presentationTimeUs;
                        if (rms < SILENCE_THRESHOLD_RMS) {
                            if (silentStartUs < 0) silentStartUs = lastPtsUs;
                        } else if (silentStartUs >= 0) {
                            if (lastPtsUs - silentStartUs >= MIN_SILENCE_US) {
                                addSpan(spans, silentStartUs / 1000L, lastPtsUs / 1000L);
                            }
                            silentStartUs = -1;
                        }
                    }
                    dec.releaseOutputBuffer(outIdx, false);
                }
            }
            if (silentStartUs >= 0 && lastPtsUs - silentStartUs >= MIN_SILENCE_US) {
                addSpan(spans, silentStartUs / 1000L, lastPtsUs / 1000L);
            }
        } catch (Throwable ignored) {
        } finally {
            try { if (dec != null) { dec.stop(); dec.release(); } } catch (Exception ignored) {}
            try { ex.release(); } catch (Exception ignored) {}
        }
        return spans;
    }

    private static void addSpan(JSONArray out, long startMs, long endMs) {
        long s = startMs + EDGE_MARGIN_MS;
        long e = endMs - EDGE_MARGIN_MS;
        if (e - s >= 250) out.put(new JSONArray().put(s).put(e));
    }

    private static long computeRms16(ByteBuffer buf, int size) {
        long sumSq = 0;
        int samples = 0;
        // Sample every 4th 16-bit frame for fast RMS estimation
        for (int i = buf.position(); i + 1 < buf.limit(); i += 8) {
            int lo = buf.get(i) & 0xFF;
            int hi = buf.get(i + 1);
            short sample = (short) ((hi << 8) | lo);
            sumSq += (long) sample * sample;
            samples++;
        }
        return samples == 0 ? 0 : (long) Math.sqrt((double) sumSq / samples);
    }
}
