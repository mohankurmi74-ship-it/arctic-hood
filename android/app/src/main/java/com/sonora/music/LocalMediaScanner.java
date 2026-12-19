package com.sonora.music;

import android.Manifest;
import android.content.*;
import android.content.pm.PackageManager;
import android.database.Cursor;
import android.net.Uri;
import android.os.Build;
import android.provider.MediaStore;
import java.util.*;
import org.json.*;

/**
 * Local music library scanner (port of BitChord's LocalMediaRepository).
 * Scans MediaStore audio tracks while filtering non-music folders (alarms, notifications,
 * ringtones, voice recordings) and short non-music clips (< 30s unless lossless/unmeasured).
 */
final class LocalMediaScanner {
    private static final long MIN_MUSIC_MS = 30_000L;
    private static final Set<String> MUSIC_EXT = new HashSet<>(Arrays.asList(
        "mp3", "m4a", "mp4", "flac", "ogg", "opus", "aac", "webm", "wav", "alac"
    ));
    private static final String[] NON_MUSIC_SEGMENTS = {
        "/alarms/", "/notifications/", "/ringtones/", "/podcasts/", "/audiobooks/",
        "/recordings/", "/voice recorder/", "/sound_recorder/", "/call_rec/", "/whatsapp voice notes/"
    };

    static boolean hasPermission(Context ctx) {
        String perm = Build.VERSION.SDK_INT >= 33
            ? Manifest.permission.READ_MEDIA_AUDIO
            : Manifest.permission.READ_EXTERNAL_STORAGE;
        return ctx.checkSelfPermission(perm) == PackageManager.PERMISSION_GRANTED;
    }

    static JSONArray scan(Context ctx) {
        JSONArray out = new JSONArray();
        if (!hasPermission(ctx)) return out;

        List<String> proj = new ArrayList<>(Arrays.asList(
            MediaStore.Audio.Media._ID,
            MediaStore.Audio.Media.TITLE,
            MediaStore.Audio.Media.ARTIST,
            MediaStore.Audio.Media.ALBUM,
            MediaStore.Audio.Media.ALBUM_ID,
            MediaStore.Audio.Media.DURATION,
            MediaStore.Audio.Media.DISPLAY_NAME,
            MediaStore.Audio.Media.DATA
        ));
        if (Build.VERSION.SDK_INT >= 29) proj.add(MediaStore.Audio.Media.RELATIVE_PATH);

        StringBuilder sel = new StringBuilder(MediaStore.Audio.Media.IS_MUSIC + " != 0");
        sel.append(" AND (").append(MediaStore.Audio.Media.DURATION).append(" >= ").append(MIN_MUSIC_MS)
           .append(" OR ").append(MediaStore.Audio.Media.DURATION).append(" <= 0")
           .append(" OR ").append(MediaStore.Audio.Media.DURATION).append(" IS NULL)");
        sel.append(" AND ").append(MediaStore.Audio.Media.IS_ALARM).append(" = 0");
        sel.append(" AND ").append(MediaStore.Audio.Media.IS_NOTIFICATION).append(" = 0");
        sel.append(" AND ").append(MediaStore.Audio.Media.IS_RINGTONE).append(" = 0");
        if (Build.VERSION.SDK_INT >= 29) sel.append(" AND ").append(MediaStore.Audio.Media.IS_PODCAST).append(" = 0");

        try (Cursor c = ctx.getContentResolver().query(
            MediaStore.Audio.Media.EXTERNAL_CONTENT_URI,
            proj.toArray(new String[0]),
            sel.toString(),
            null,
            MediaStore.Audio.Media.TITLE + " ASC"
        )) {
            if (c == null) return out;
            int idC = c.getColumnIndexOrThrow(MediaStore.Audio.Media._ID);
            int titC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.TITLE);
            int artC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.ARTIST);
            int albC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.ALBUM);
            int aidC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.ALBUM_ID);
            int durC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.DURATION);
            int namC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.DISPLAY_NAME);
            int datC = c.getColumnIndexOrThrow(MediaStore.Audio.Media.DATA);
            int relC = Build.VERSION.SDK_INT >= 29 ? c.getColumnIndex(MediaStore.Audio.Media.RELATIVE_PATH) : -1;

            while (c.moveToNext()) {
                long id = c.getLong(idC);
                String displayName = safe(c.getString(namC));
                String dataPath = safe(c.getString(datC)).toLowerCase(Locale.ROOT);
                String relPath = relC >= 0 ? safe(c.getString(relC)).toLowerCase(Locale.ROOT) : "";
                String ext = extOf(displayName);
                if (!ext.isEmpty() && !MUSIC_EXT.contains(ext)) continue;

                boolean skip = false;
                for (String seg : NON_MUSIC_SEGMENTS) {
                    if (dataPath.contains(seg) || ("/" + relPath).contains(seg)) { skip = true; break; }
                }
                if (skip) continue;

                long durMs = Math.max(0L, c.getLong(durC));
                int durSec = (int) (durMs / 1000L);
                String title = cleanTag(c.getString(titC));
                if (title.isEmpty()) {
                    int dot = displayName.lastIndexOf('.');
                    title = dot > 0 ? displayName.substring(0, dot) : displayName;
                }
                if (title.isEmpty()) continue;

                String artist = cleanTag(c.getString(artC));
                if (artist.isEmpty()) artist = "Local Artist";
                String album = cleanTag(c.getString(albC));
                long albumId = c.getLong(aidC);
                Uri contentUri = ContentUris.withAppendedId(MediaStore.Audio.Media.EXTERNAL_CONTENT_URI, id);
                Uri albumArtUri = albumId > 0 ? ContentUris.withAppendedId(Uri.parse("content://media/external/audio/albumart"), albumId) : null;

                JSONObject item = new JSONObject();
                item.put("id", "ms-" + id);
                item.put("url", contentUri.toString());
                item.put("title", title);
                item.put("artist", artist);
                item.put("album", album);
                item.put("duration", durSec);
                item.put("durText", durSec > 0 ? String.format(Locale.US, "%d:%02d", durSec / 60, durSec % 60) : "");
                item.put("cover", albumArtUri != null ? albumArtUri.toString() : "");
                item.put("ext", ext);
                item.put("kind", "song");
                item.put("source", ext.equals("flac") ? "Local FLAC" : ext.equals("m4a") ? "Local M4A" : "On Device");
                out.put(item);
            }
        } catch (Exception ignored) {}
        return out;
    }

    private static String safe(String s) { return s == null ? "" : s; }
    private static String cleanTag(String s) {
        if (s == null) return "";
        String t = s.trim();
        return t.isEmpty() || "<unknown>".equalsIgnoreCase(t) ? "" : t;
    }
    private static String extOf(String name) {
        int dot = name.lastIndexOf('.');
        return dot >= 0 && dot + 1 < name.length() ? name.substring(dot + 1).toLowerCase(Locale.ROOT) : "";
    }
}
