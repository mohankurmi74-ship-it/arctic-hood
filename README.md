<div align="center">
  <img src="Assets/Brand/arctic-hood.png" alt="Arctic hood logo" width="128" height="128" />
  <h1>Arctic hood</h1>
  <p><strong>A modern, lyric-first music player for Windows &amp; Android.</strong></p>
  <p>
    YouTube Music &amp; Audius streaming • Local lossless playback • 27 kinetic lyric styles • 31 themes • 10-band EQ • SponsorBlock
  </p>
  <p>
    <a href="https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest"><img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-790B13?style=for-the-badge&logo=windows" alt="Windows 10/11 x64" /></a>
    <a href="https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest"><img src="https://img.shields.io/badge/Android-7.0%2B%20(v2.7.0)-790B13?style=for-the-badge&logo=android" alt="Android 7.0+ v2.7.0" /></a>
    <img src="https://img.shields.io/badge/Lyric%20Styles-27-1f1f24?style=for-the-badge" alt="27 Lyric Styles" />
    <img src="https://img.shields.io/badge/Themes-31-1f1f24?style=for-the-badge" alt="31 Themes" />
  </p>
</div>

---

## What's New in v2.7.0

- **Animated Replay Stories (Weekly / Monthly / Yearly)**: Instagram-Story-style interactive Replay on Android featuring a cover-art mosaic intro, orbit-ring top artist & song reveals, top 5 artists/songs/albums, 12x31 listening heatmap grid, top sounds/genres, timeline breakdown, summary poster, tap/hold/swipe gestures, and soundtrack toggle.
- **Redesigned Mini Player & Full-Screen Now Playing**: Floating pill mini player on Android, full edge-to-edge blurred artwork hero, swipe-down gesture to collapse back to mini player, full song title display, and an animated lock-screen/notification player.
- **Windows Floating Mini Player & Auto-Advance**: Added a dedicated floating `MiniPlayerWindow` for Windows and fixed automatic queue advance when a track ends.
- **Spotify Login Fix & Faster Streaming + Lyric Sync**: Fixed the Android Spotify WebView login hang (`sp_dc` cookie + session token harvesting), pre-warmed online playback for faster track startup, parallelized multi-provider lyric fetching, and tightened playback clock polling for smoother lyric synchronization.

---

## Downloads (Latest Releases)

Get the latest pre-built releases for both **Windows** and **Android** from the [**Latest Release**](https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest) page:

| Platform | File | Version / Format | Size | Requirements | Direct Download |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Windows** | `Arctic-hood-Windows.zip` | Portable x64 ZIP (`Arctic hood.exe`) | 77.3 MB | Windows 10 / 11 (64-bit) | [**Download for Windows**](https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest/download/Arctic-hood-Windows.zip) |
| **Android** | `Arctic-hood.apk` | v2.7.0 (`versionCode 14`) APK | 19.7 MB | Android 7.0+ (API 24+) | [**Download for Android**](https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest/download/Arctic-hood.apk) |

> [!NOTE]
> The Android package ID is `com.sonora.music`, signed with the project key so new builds install cleanly over previous versions while keeping your local library and settings.

---

## Installation Guide

### Windows (Portable Desktop App)

1. **Download** [`Arctic-hood-Windows.zip`](https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest/download/Arctic-hood-Windows.zip) from the Latest Release.
2. **Extract** the ZIP file anywhere (for example, right-click → **Extract All…** into `C:\Apps\Arctic hood` or your Desktop).
   - The ZIP bundles `Arctic hood.exe`, the required WebView2 loader DLLs (`Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.Wpf.dll`, `WebView2Loader.dll`), and the 3 bundled studio tracks in `Music/`.
3. **Launch** by double-clicking **`Arctic hood.exe`** (or run `& '.\Arctic hood.exe'` in PowerShell).
   - No installer or registry writes are needed. To uninstall, simply delete the extracted folder.
4. **First-run prompts (if shown):**
   - If Windows SmartScreen appears, click **More info** → **Run anyway**.
   - If prompted for the WebView2 Runtime, install the official Microsoft Edge WebView2 Runtime once.

---

### Android (APK)

1. **Download** [`Arctic-hood.apk`](https://github.com/mohankurmi74-ship-it/arctic-hood/releases/latest/download/Arctic-hood.apk) (v2.7.0) directly on your Android device.
2. **Open the APK** from your browser's download notification or your **Files** app.
3. **Allow unknown apps** when Android prompts: tap **Settings** → enable **Allow from this source** for your browser or file manager, then go back.
4. **Tap Install**, then open **Arctic hood** from your app drawer.
5. **Grant permissions** when prompted (Notifications for lock-screen media controls, Nearby devices/Bluetooth for headset output naming, and Media/Audio for local files).

---

## IMPORTANT: Turn ON SponsorBlock on Android

> [!IMPORTANT]
> **SponsorBlock is enabled by default on Windows, but it is OFF by default on Android.**  
> Turn it **ON** right after installing the Android app to automatically skip non-music intros, outros, skits, and sponsor segments!

### How to Enable SponsorBlock on Android

1. Open **Arctic hood** on your Android phone.
2. Tap the **Settings** (gear) icon in the top-right header.
3. Scroll down to the **Playback** section.
4. Switch **SponsorBlock** **ON** (check the toggle).

Once enabled, **Arctic hood** queries `sponsor.ajay.app` for `sponsor`, `music_offtopic`, `intro`, and `outro` segments and automatically skips non-music parts during online playback (including the currently playing track immediately).

---

## Key Features

### Shared Across Windows & Android
- **YouTube Music Streaming & Radio Queue**: Browse Home Quick Picks, regional Charts, Moods & Genres, Search (`All`, `Songs`, `Videos`, `Albums`, `Artists`, `Playlists`), and auto-refilling Up Next radio.
- **27 Kinetic Lyric Styles**: Switch live mid-song without restarting playback — including *Kinetic Glow*, *Fisheye Lens*, *Codestyle*, *Constellation*, *Branches*, *Message Bubbles*, *3D Wall*, *Raindrop Glass*, *Neon Vinyl Stage*, *Liquid Wave*, *Comic Pop*, *Aurora Wind*, *Snowfall Frost*, *Thunderstorm Neon*, *Golden Sunset*, *Cherry Blossom Wind*, *Fireflies & Embers*, *Karaoke Spotlight*, *Typewriter Paper*, *Equalizer Bars*, *3D Album Cover*, *3D Lyrics Tracking*, *Ocean Waves & Mist*, *Meteor Shower*, *Matrix Rain*, *Receipt*, and *Amber Trail*.
- **31 Built-in Themes & Album-Art Color Extraction**: Signature *Crimson Burgundy & Ivory* (`#790B13` / `#FFF0DC`) plus 30 additional themes, live album-cover palette extraction, and customizable accent colors.
- **Synced & Word-by-Word Lyrics**: Timestamped auto-scroll, click/tap-to-seek, translation & romanization, song offset tuning, and local `.lrc` import.
- **Local Audio & Bundled Studio Tracks**: Play `FLAC`, `WAV`, `MP3`, `M4A`, `AAC`, and `WMA`, plus 3 built-in *After Hours* studio tracks (*Glass Tide*, *Night Platform*, *Sunday Window*).
- **10-Band Graphic Equalizer & Audio Controls**: Presets, custom bands, playback speed (`0.5x`–`2.0x`), pitch preservation, and smart shuffle.

### Windows-Specific Highlights
- **Three-Pane Desktop UI**: Library sidebar (`All`, `Playlists`, `Local`, `Online`), center Discover/Lyrics canvas, and right Now Playing / Queue / Lyrics rail.
- **Pop-Out Karaoke Stage & Ambient Edge Lighting**: Dedicated fullscreen `LyricsWindow` and `AmbientWindow` edge halo.
- **Dynamic Top Notch / System HUD & Connected Services**: Discord Rich Presence, Last.fm, ListenBrainz, Listen Together Jam links, and Spotify track matching.
- **Drag & Drop + Keyboard Shortcuts**:
  - `Space` — Play / Pause
  - `Ctrl+F` — Focus search
  - `Ctrl+O` — Open local audio files
  - `Left` / `Right` — Seek ±5 seconds
  - `Esc` — Clear search or close Lyrics / Settings

### Android-Specific Highlights
- **Lock-Screen & Notification Controls**: Custom frosted artwork notification panel with `Previous`, `Play/Pause`, `Next`, `Stop`, and hardware `MediaSession` headset button support.
- **Screen-Off Continuity & Call Gate**: Foreground media service with `PARTIAL_WAKE_LOCK` + `WifiLock`, plus automatic pause/resume around phone calls.
- **Bluetooth Output Detection**: Displays the connected Bluetooth device name, Wired Headphones, or `This phone` in the player and notification.
- **Audius & Offline Saves + Multi-Provider Lyrics**: Stream & download ungated Audius tracks with metadata tags, attach local audio files to tracks, and use parallel lyric providers (`BiniLyrics`, `lrc.red`, `BetterLyrics`, `LyricsPlus`, `SimpMusic`, `Unison`, `Megalobiz`, `KuGou`, `LRCLIB`, `Genius`).
- **Stream Recovery & Playback Diagnostics**: Automatic checkpointed recovery on stalls plus a **Playback details** diagnostics view.

---

## Building from Source

### Windows (`Arctic hood.exe`)
Requires Windows 10/11 with .NET Framework 4.x (`csc.exe` at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):
```powershell
.\build.ps1
```

### Android (`Arctic-hood.apk`)
Requires Android Studio JBR, Android SDK (`platforms\android-37.0`, `build-tools\36.0.0`), and Node.js:
```powershell
powershell -ExecutionPolicy Bypass -File ".\android\build-local.ps1"
```

---

## Disclaimer
Arctic hood is free for personal use. Online streams and metadata are retrieved from third-party providers (YouTube Music, Audius, SponsorBlock, and lyric providers) and are not affiliated with Google, YouTube, or Audius.
