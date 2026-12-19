using System;
using System.Runtime.InteropServices;

namespace Sonora
{
    // Windows Media Player exposes the decoder's own clock and per-player volume.
    internal sealed class WindowsPlayback : IDisposable
    {
        private dynamic player, controls, settings;
        public WindowsPlayback()
        {
            var type = Type.GetTypeFromProgID("WMPlayer.OCX", true);
            player = Activator.CreateInstance(type);
            controls = player.controls;
            settings = player.settings;
            settings.autoStart = false;
        }
        public void Open(string source)
        {
            player.close();
            player.error.clearErrorQueue();
            player.URL = source;
            controls.play();
        }
        public void Play() { controls.play(); }
        public void Pause() { controls.pause(); }
        public double Position { get { return controls.currentPosition; } set { controls.currentPosition = value; } }
        public bool Failed { get { return player.error.errorCount > 0; } }
        public string ErrorMessage { get { try { return player.error.Item(0).errorDescription; } catch { return "Playback error"; } } }
        public int State { get { return player.playState; } }
        public double Duration
        {
            get
            {
                object media = player.currentMedia;
                if (media == null) return 0;
                try { return ((dynamic)media).duration; }
                finally { Marshal.ReleaseComObject(media); }
            }
        }
        public void Volume(double value) { settings.volume = (int)Math.Round(value * 100); }
        public void Stop() { player.close(); }
        public void Dispose()
        {
            player.close();
            Marshal.ReleaseComObject((object)controls);
            Marshal.ReleaseComObject((object)settings);
            Marshal.ReleaseComObject((object)player);
        }
    }
}
