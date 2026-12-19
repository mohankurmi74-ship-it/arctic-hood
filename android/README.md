# Arctic hood for Android 2.2

The displayed name and launcher art use Arctic hood branding. The package remains com.sonora.music and uses the existing signing key so this APK can update the earlier app. build-local.ps1 now outputs app/build/outputs/apk/debug/Arctic-hood.apk.

The phone UI is packaged locally. Android MediaPlayer and a foreground MediaSession service handle native playback. The YouTube IFrame player runs in a separate, visible WebView without access to the local app bridge.

## Listening

- Search includes a separate Audius filter for direct audio. The recording and artist can differ between providers. Only tracks marked streamable and ungated are listed. Download is available for direct file links and Audius tracks with an enabled, ungated download.
- For YouTube results the app opens the embedded player. Tap the video when autoplay requires a gesture. If embedding is disabled, choose Find on Audius to search for an alternative recording.

- Open **Library → After Hours** for the three original Sonora Studio instrumentals included in the Windows project. No connection is needed.
- Use **Library → Import audio** to copy tracks from the Android file picker, or **Library → Audio link** to stream a direct HTTPS audio URL. In the player, tap the download icon to save an available track. Downloads are private to this app. Android removes them when app data is cleared or the app is uninstalled.
- **Library → Downloads** shows complete files and the bundled recordings. A remote source must offer a full audio file. The app checks the file size when reported and asks Android to recognize the audio before saving.
- The queue retains the selected list. Previous steps back even after three seconds of playback. Liked Songs excludes unrelated radio recommendations. Repeat all wraps the list.
- **Lyrics** supports synced and plain text, a stage view, song offsets and file import. Enhanced LRC supplies exact word timings. Line-only LRC uses estimates for word highlighting. Plain text has no automatic timing. Recordings, metadata and lyric availability vary by provider.
- To use a Windows settings export, open **Settings → Import JSON** and review the proposed theme. Only supported settings transfer. Likes, files and history are local to this phone.

## Implementation and limits

The 31 Windows theme definitions and 10 EQ presets are generated from the C# source by export-themes.cjs. Android uses platform fonts and device EQ bands. The 27 lyric styles use mobile CSS and canvas effects. They are adaptations of the WPF originals.

The web player depends on Android WebView and content availability. Native audio effects, offline storage and background controls apply to native audio. PackTrail.java converts the original Amber Trail AVI to a mobile frame pack at the original 24 fps. Queue changes depend on the activity remaining alive. The app does not provide desktop notch widgets, multi-monitor lighting, Discord RPC, Last.fm or ListenBrainz integration, or account synchronization.

## Build and checks

Run build-local.ps1 in PowerShell 7 with the existing Studio JBR, Android SDK platform 37.0, build tools 36.0.0, Node and the local debug keystore. It packages app/build/outputs/apk/debug/Sonora-2.1.apk for Android API 24 and later. The package targets API 35. The separate Gradle project uses compile SDK 35.

Run node android/check.cjs from the project root. This runs the shipped scripts against simulated controls and a simulated playback bridge. It does not measure device performance or exercise the Android decoder.

The 2.1 APK passed signature, alignment and packaged asset checks. A full Audius stream and permitted download of Janam Janam returned the same 9,477,293 bytes and the stream decoded on Windows. The YouTube IFrame API script and embed document were reachable. No on-device playback, transfer or performance result has been confirmed.
