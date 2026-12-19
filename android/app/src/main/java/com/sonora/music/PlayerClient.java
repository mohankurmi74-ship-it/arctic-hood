package com.sonora.music;

import android.net.Uri;
import java.util.*;

/**
 * Mirrors InnerTubeX/BitChord's PlayerClient identity table so googlevideo and
 * InnerTube requests match the exact client/cver headers expected for unthrottled
 * streaming. VISIONOS is the current working direct-audio client (returns
 * plain, unsigned, un-ciphered audio URLs that serve ranges past 1 MiB).
 */
final class PlayerClient {
    final String clientName;
    final String clientVersion;
    final String clientId;
    final String userAgent;
    final String origin;
    final String deviceMake;
    final String deviceModel;
    final String osName;
    final String osVersion;
    final String platform;
    final int androidSdk;
    final boolean useMusicPlayerEndpoint;

    PlayerClient(String clientName, String clientVersion, String clientId, String userAgent, String origin,
                 String deviceMake, String deviceModel, String osName, String osVersion, String platform,
                 int androidSdk, boolean useMusicPlayerEndpoint) {
        this.clientName = clientName;
        this.clientVersion = clientVersion;
        this.clientId = clientId;
        this.userAgent = userAgent;
        this.origin = origin;
        this.deviceMake = deviceMake;
        this.deviceModel = deviceModel;
        this.osName = osName;
        this.osVersion = osVersion;
        this.platform = platform;
        this.androidSdk = androidSdk;
        this.useMusicPlayerEndpoint = useMusicPlayerEndpoint;
    }

    static final String WEB_USER_AGENT =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";

    static final PlayerClient VISIONOS = new PlayerClient(
        "VISIONOS", "1.02", "101",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 15_7_3) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Safari/605.1.15",
        "https://music.youtube.com", "Apple", "RealityDevice17,1", "visionOS", "26.5.23O471", null, 0, true
    );

    static final PlayerClient VISIONOS_0_1 = new PlayerClient(
        "VISIONOS", "0.1", "101",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_6) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Safari/605.1.15",
        "https://music.youtube.com", "Apple", "RealityDevice14,1", "VISION_OS", "1.3", "MOBILE", 0, true
    );

    static final PlayerClient ANDROID_VR = new PlayerClient(
        "ANDROID_VR", "1.65.10", "28",
        "com.google.android.apps.youtube.vr.oculus/1.65.10 (Linux; U; Android 12L; eureka-user Build/SQ3A.220605.009.A1) gzip",
        null, "Oculus", "Quest 3", "Android", "12L", null, 32, false
    );

    static final PlayerClient ANDROID_VR_LEGACY = new PlayerClient(
        "ANDROID_VR", "1.43.32", "28",
        "com.google.android.apps.youtube.vr.oculus/1.43.32 (Linux; U; Android 12; en_US; Quest 3; Build/SQ3A.220605.009.A1; Cronet/107.0.5284.2)",
        null, "Oculus", "Quest 3", "Android", "12", null, 31, false
    );

    static final PlayerClient IOS = new PlayerClient(
        "IOS", "21.26.4", "5",
        "com.google.ios.youtube/21.26.4 (iPhone16,2; U; CPU iOS 18_3_2 like Mac OS X;)",
        null, "Apple", "iPhone16,2", "iPhone", "18.3.2.22D82", null, 0, false
    );

    static final PlayerClient IOS_PROG = new PlayerClient(
        "IOS", "20.03.02", "5",
        "com.google.ios.youtube/20.03.02 (iPhone16,2; U; CPU iOS 18_2 like Mac OS X;)",
        null, "Apple", "iPhone16,2", "iPhone", "18.2.0.22C152", null, 0, false
    );

    static final PlayerClient ANDROID_MUSIC = new PlayerClient(
        "ANDROID_MUSIC", "8.39.42", "21",
        "com.google.android.apps.youtube.music/8.39.42 (Linux; U; Android 15; en_US; Pixel 9 Pro; Build/AP4A.250205.002) gzip",
        "https://music.youtube.com", "Google", "Pixel 9 Pro", "Android", "15", null, 35, true
    );

    static final PlayerClient ANDROID = new PlayerClient(
        "ANDROID", "21.26.364", "3",
        "com.google.android.youtube/21.26.364 (Linux; U; Android 15; en_US; Pixel 9 Pro; Build/AP4A.250205.002; Cronet/132.0.6834.79) gzip",
        null, "Google", "Pixel 9 Pro", "Android", "15", null, 35, false
    );

    static final PlayerClient ANDROID_PROG = new PlayerClient(
        "ANDROID", "20.10.38", "3",
        "com.google.android.youtube/20.10.38 (Linux; U; Android 14) gzip",
        null, "Google", "Pixel 8", "Android", "14", null, 34, false
    );

    static final PlayerClient WEB_REMIX = new PlayerClient(
        "WEB_REMIX", "1.20260707.12.00", "67", WEB_USER_AGENT,
        "https://music.youtube.com", null, null, null, null, null, 0, true
    );

    static final PlayerClient WEB = new PlayerClient(
        "WEB", "2.20260708.00.00", "1", WEB_USER_AGENT,
        "https://www.youtube.com", null, null, null, null, null, 0, false
    );

    static final PlayerClient MWEB = new PlayerClient(
        "MWEB", "2.20260708.05.00", "2",
        "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Mobile Safari/537.36",
        "https://m.youtube.com", null, null, null, null, null, 0, false
    );

    static final PlayerClient TVHTML5 = new PlayerClient(
        "TVHTML5", "7.20260707.07.00", "7",
        "Mozilla/5.0(SMART-TV; Linux; Tizen 4.0.0.2) AppleWebkit/605.1.15 (KHTML, like Gecko) SamsungBrowser/9.2 TV Safari/605.1.15",
        "https://www.youtube.com", null, null, null, null, null, 0, false
    );

    Map<String, String> mediaHeaders() {
        Map<String, String> m = new LinkedHashMap<>();
        m.put("User-Agent", userAgent);
        if (origin != null) {
            m.put("Origin", origin);
            m.put("Referer", origin + "/");
        }
        return m;
    }

    static PlayerClient forStreamUrl(String url) {
        if (url == null) return VISIONOS;
        Uri u = Uri.parse(url);
        String c = u.getQueryParameter("c");
        if (c == null) return VISIONOS;
        String name = c.toUpperCase(Locale.ROOT);
        String ver = u.getQueryParameter("cver");
        if (name.startsWith("VISIONOS")) {
            return "0.1".equals(ver) ? VISIONOS_0_1 : VISIONOS;
        }
        if (name.startsWith("IOS")) return IOS_PROG.clientVersion.equals(ver) ? IOS_PROG : IOS;
        if ("ANDROID_VR".equals(name)) {
            return ANDROID_VR_LEGACY.clientVersion.equals(ver) ? ANDROID_VR_LEGACY : ANDROID_VR;
        }
        if ("ANDROID_MUSIC".equals(name)) return ANDROID_MUSIC;
        if (name.startsWith("ANDROID")) return ANDROID_PROG.clientVersion.equals(ver) ? ANDROID_PROG : ANDROID;
        if (name.startsWith("TVHTML5")) return TVHTML5;
        if ("WEB_REMIX".equals(name)) return WEB_REMIX;
        if ("MWEB".equals(name)) return MWEB;
        if (name.startsWith("WEB")) return WEB;
        return VISIONOS;
    }

    /** Largest single range googlevideo reliably serves without throttling for [url]'s client. */
    static long rangeBytesFor(String url) {
        if (url == null) return 1024L * 1024L;
        Uri u = Uri.parse(url);
        String host = u.getHost();
        if (host == null || !host.endsWith("googlevideo.com")) return 1024L * 1024L;
        String c = u.getQueryParameter("c");
        String name = c == null ? "" : c.toUpperCase(Locale.ROOT);
        if ("ANDROID_VR".equals(name) || name.startsWith("TVHTML5_SIMPLY")) return 512L * 1024L;
        return 1024L * 1024L;
    }
}
