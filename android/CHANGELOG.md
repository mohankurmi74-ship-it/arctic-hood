# Arctic hood 2.3

- The Windows and Android playback clocks reject stale samples during seeks. Unexpected backward source resets request the last confirmed position, with bounded retries.
- Android releases timeline drag mode after touch or pointer cancellation. Forward and backward seeks are checked against actual playback acknowledgements.
- Android uses a custom notification on all supported versions. The collapsed view shows album art and controls. Expanding it shows the album-backed frosted panel, progress wave, elapsed time, previous/play/next and stop. The separate MediaSession supports hardware controls. This replaces the system-styled media card; Android and the phone manufacturer still control notification chrome. The background is a visual treatment, not true wallpaper transparency.
- The app stops playback and removes its notification when its task is removed from Recents, or when the notification is dismissed.
- Both platforms retain the pink Typewriter Paper renderer. Exact word timings are used when available; line-only lyrics require estimated character timing.

Both builds and the APK signature/alignment checks passed. Simulated UI checks and tests of the actual Android and Windows seek guard code passed. There was no connected ADB device. Full-song, screen-off, Bluetooth and notification appearance checks on the user's phone remain unverified.
