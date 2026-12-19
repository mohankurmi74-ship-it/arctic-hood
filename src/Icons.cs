using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sonora
{
    /// <summary>
    /// Crisp DPI-independent vector icons and procedural + async remote Hi-Fi album artwork.
    /// </summary>
    public static class Icons
    {
        public static UIElement Create(string name, Brush fill, double size)
        {
            string data = GetPathData(name);
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse(data);
            path.Fill = fill;
            path.Stretch = Stretch.Uniform;
            path.Width = size;
            path.Height = size;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        private static string GetPathData(string name)
        {
            switch (name)
            {
                case "graphic_eq":
                    return "M7,18h2V6H7V18z M11,22h2V2h-2V22z M3,14h2v-4H3V14z M15,18h2V6h-2V18z M19,10v4h2v-4H19z";
                case "chevron_left":
                    return "M15.41,7.41L14,6l-6,6l6,6l1.41-1.41L10.83,12L15.41,7.41z";
                case "chevron_right":
                    return "M10,6L8.59,7.41L13.17,12l-4.58,4.59L10,18l6-6L10,6z";
                case "home":
                    return "M10,20v-6h4v6h5v-8h3L12,3L2,12h3v8H10z";
                case "search":
                    return "M15.5,14h-0.79l-0.28-0.27C15.41,12.59,16,11.11,16,9.5C16,5.91,13.09,3,9.5,3S3,5.91,3,9.5S5.91,16,9.5,16 c1.61,0,3.09-0.59,4.23-1.57l0.27,0.28v0.79l5,4.99L20.49,19L15.5,14z M9.5,14C7.01,14,5,11.99,5,9.5S7.01,5,9.5,5S14,7.01,14,9.5 S11.99,14,9.5,14z";
                case "library_music":
                    return "M20,2H8C6.9,2,6,2.9,6,4v12c0,1.1,0.9,2,2,2h12c1.1,0,2-0.9,2-2V4C22,2.9,21.1,2,20,2z M18,7h-3v5.5 c0,1.38-1.12,2.5-2.5,2.5S10,13.88,10,12.5s1.12-2.5,2.5-2.5c0.57,0,1.08,0.19,1.5,0.51V5h4V7z M4,6H2v14c0,1.1,0.9,2,2,2h14v-2H4V6z";
                case "speaker_group":
                    return "M18.2,1H9.8C8.81,1,8,1.81,8,2.8v14.4c0,0.99,0.81,1.79,1.8,1.79l8.4,0.01c0.99,0,1.8-0.81,1.8-1.8V2.8 C20,1.81,19.19,1,18.2,1z M14,3c1.1,0,2,0.89,2,2s-0.9,2-2,2s-2-0.89-2-2S12.9,3,14,3z M14,16.5c-2.21,0-4-1.79-4-4 s1.79-4,4-4s4,1.79,4,4S16.21,16.5,14,16.5z M14,10c-1.38,0-2.5,1.12-2.5,2.5S12.62,15,14,15s2.5-1.12,2.5-2.5S15.38,10,14,10z M6,5H4v16c0,1.1,0.89,2,2,2h10v-2H6V5z";
                case "notifications":
                    return "M12,22c1.1,0,2-0.9,2-2h-4C10,21.1,10.89,22,12,22z M18,16v-5c0-3.07-1.64-5.64-4.5-6.32V4c0-0.83-0.67-1.5-1.5-1.5 S10.5,3.17,10.5,4v0.68C7.63,5.36,6,7.92,6,11v5l-2,2v1h16v-1L18,16z";
                case "remove":
                    return "M19,13H5v-2h14V13z";
                case "crop_square":
                    return "M18,4H6C4.9,4,4,4.9,4,6v12c0,1.1,0.9,2,2,2h12c1.1,0,2-0.9,2-2V6C20,4.9,19.1,4,18,4z M18,18H6V6h12V18z";
                case "close":
                    return "M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41z";
                case "bookmarks":
                    return "M19,18l2,1V3c0-1.1-0.9-2-2-2H8.99C7.89,1,7,1.9,7,3h10c1.1,0,2,0.9,2,2V18z M15,5H5C3.9,5,3,5.9,3,7v16l7-3l7,3V7 C17,5.9,16.1,5,15,5z";
                case "add":
                    return "M19,13h-6v6h-2v-6H5v-2h6V5h2v6h6V13z";
                case "arrow_forward":
                    return "M12,4l-1.41,1.41L16.17,11H4v2h12.17l-5.58,5.59L12,20l8-8L12,4z";
                case "sort":
                    return "M3,18h6v-2H3V18z M3,6v2h18V6H3z M3,13h12v-2H3V13z";
                case "favorite":
                    return "M12,21.35l-1.45-1.32C5.4,15.36,2,12.28,2,8.5C2,5.42,4.42,3,7.5,3c1.74,0,3.41,0.81,4.5,2.09 C13.09,3.81,14.76,3,16.5,3C19.58,3,22,5.42,22,8.5c0,3.78-3.4,6.86-8.55,11.54L12,21.35z";
                case "favorite_outline":
                    return "M16.5,3c-1.74,0-3.41,0.81-4.5,2.09C10.91,3.81,9.24,3,7.5,3C4.42,3,2,5.42,2,8.5c0,3.78,3.4,6.86,8.55,11.54L12,21.35 l1.45-1.32C18.6,15.36,22,12.28,22,8.5C22,5.42,19.58,3,16.5,3z M12.1,18.55l-0.1,0.1l-0.1-0.1C7.14,14.24,4,11.39,4,8.5 C4,6.5,5.5,5,7.5,5c1.54,0,3.04,0.99,3.57,2.36h1.87C13.46,5.99,14.96,5,16.5,5c2,0,3.5,1.5,3.5,3.5C20,11.39,16.86,14.24,12.1,18.55z";
                case "play_arrow":
                    return "M8,5v14l11-7L8,5z";
                case "pause":
                    return "M6,19h4V5H6V19z M14,5v14h4V5H14z";
                case "shuffle":
                    return "M10.59,9.17L5.41,4L4,5.41l5.17,5.17L10.59,9.17z M14.5,4l2.04,2.04L4,18.59L5.41,20L17.96,7.46L20,9.5V4H14.5z M14.83,13.41l-1.41,1.41l3.13,3.13L14.5,20H20v-5.5l-2.04,2.04L14.83,13.41z";
                case "skip_previous":
                    return "M6,6h2v12H6V6z M9.5,12l8.5,6V6L9.5,12z";
                case "skip_next":
                    return "M6,18l8.5-6L6,6V18z M16,6v12h2V6H16z";
                case "repeat":
                    return "M7,7h10v3l4-4l-4-4v3H5v6h2V7z M17,17H7v-3l-4,4l4,4v-3h12v-6h-2V17z";
                case "smart_display":
                    return "M20,4H4C2.9,4,2,4.9,2,6v12c0,1.1,0.9,2,2,2h16c1.1,0,2-0.9,2-2V6C22,4.9,21.1,4,20,4z M9.5,16.5v-9l7,4.5L9.5,16.5z";
                case "lyrics":
                    return "M14,9c0-2.04,1.24-3.79,3-4.57V4c0-1.1-0.9-2-2-2H4C2.9,2,2.01,2.9,2.01,4L2,22l4-4h9c1.1,0,2-0.9,2-2v-2.42 C15.24,12.8,14,11.05,14,9z M6,6h7v2H6V6z M10,12H6v-2h4V12z M19,3.5c-0.83,0-1.5,0.67-1.5,1.5v4.18c-0.31-0.11-0.65-0.18-1-0.18 c-1.66,0-3,1.34-3,3s1.34,3,3,3s3-1.34,3-3V6.5h2v-3H19z";
                case "queue_music":
                    return "M15,6H3v2h12V6z M15,10H3v2h12V10z M3,16h8v-2H3V16z M17,6v8.18C16.69,14.07,16.35,14,16,14c-1.66,0-3,1.34-3,3 s1.34,3,3,3s3-1.34,3-3V8h3V6H17z";
                case "volume_up":
                    return "M3,9v6h4l5,5V4L7,9H3z M16.5,12c0-1.77-1.02-3.29-2.5-4.03v8.05C15.48,15.29,16.5,13.77,16.5,12z M14,3.23v2.06 c2.89,0.86,5,3.54,5,6.71s-2.11,5.85-5,6.71v2.06c4.01-0.91,7-4.49,7-8.77S18.01,4.14,14,3.23z";
                case "volume_off":
                    return "M16.5,12c0-1.77-1.02-3.29-2.5-4.03v2.21l2.45,2.45C16.47,12.42,16.5,12.21,16.5,12z M19,12c0,0.94-0.2,1.82-0.54,2.64 l1.51,1.51C20.63,14.91,21,13.5,21,12c0-4.28-2.99-7.86-7-8.77v2.06C16.89,6.15,19,8.83,19,12z M4.27,3L3,4.27L7.73,9H3v6h4l5,5 v-6.73l4.25,4.25c-0.67,0.52-1.42,0.93-2.25,1.18v2.06c1.38-0.31,2.63-0.95,3.69-1.81L19.73,21L21,19.73l-9-9L4.27,3z M12,4L9.91,6.09 L12,8.18V4z";
                case "dark_mode":
                    return "M12,3c-4.97,0-9,4.03-9,9s4.03,9,9,9s9-4.03,9-9c0-0.46-0.04-0.92-0.1-1.36c-0.98,1.37-2.58,2.26-4.4,2.26 c-2.98,0-5.4-2.42-5.4-5.4c0-1.81,0.89-3.42,2.26-4.4C12.92,3.04,12.46,3,12,3z";
                case "light_mode":
                    return "M12,7c-2.76,0-5,2.24-5,5s2.24,5,5,5s5-2.24,5-5S14.76,7,12,7z M2,13h2c0.55,0,1-0.45,1-1s-0.45-1-1-1H2 c-0.55,0-1,0.45-1,1S1.45,13,2,13z M20,13h2c0.55,0,1-0.45,1-1s-0.45-1-1-1h-2c-0.55,0-1,0.45-1,1S19.45,13,20,13z M11,2v2 c0,0.55,0.45,1,1,1s1-0.45,1-1V2c0-0.55-0.45-1-1-1S11,1.45,11,2z M11,20v2c0,0.55,0.45,1,1,1s1-0.45,1-1v-2c0-0.55-0.45-1-1-1 S11,19.45,11,20z M5.99,4.58c-0.39-0.39-1.03-0.39-1.41,0c-0.39,0.39-0.39,1.03,0,1.41l1.06,1.06c0.39,0.39,1.03,0.39,1.41,0 s0.39-1.03,0-1.41L5.99,4.58z M18.36,16.95c-0.39-0.39-1.03-0.39-1.41,0c-0.39,0.39-0.39,1.03,0,1.41l1.06,1.06 c0.39,0.39,1.03,0.39,1.41,0c0.39-0.39,0.39-1.03,0-1.41L18.36,16.95z M19.42,5.99c0.39-0.39,0.39-1.03,0-1.41 c-0.39-0.39-1.03-0.39-1.41,0l-1.06,1.06c-0.39,0.39-0.39,1.03,0,1.41s1.03,0.39,1.41,0L19.42,5.99z M7.05,18.36 c0.39-0.39,0.39-1.03,0-1.41c-0.39-0.39-1.03-0.39-1.41,0l-1.06,1.06c-0.39,0.39-0.39,1.03,0,1.41s1.03,0.39,1.41,0L7.05,18.36z";
                case "tune":
                    return "M3,17v2h6v-2H3z M3,5v2h10V5H3z M13,21v-2h8v-2h-8v-2h-2v6H13z M7,9v2H3v2h4v2h2V9H7z M21,13v-2H11v2H21z M15,9h2V7h4V5h-4V3h-2V9z";
                case "refresh":
                    return "M17.65,6.35C16.2,4.9,14.21,4,12,4c-4.42,0-7.99,3.58-7.99,8s3.57,8,7.99,8c3.73,0,6.84-2.55,7.73-6h-2.08 c-0.82,2.33-3.04,4-5.65,4c-3.31,0-6-2.69-6-6s2.69-6,6-6c1.66,0,3.14,0.69,4.22,1.78L13,11h7V4L17.65,6.35z";
                case "download":
                    return "M5,20h14v-2H5V20z M19,9h-4V3H9v6H5l7,7L19,9z";
                case "download_done":
                    return "M5,18v2h14v-2H5z M9.6,15.3L5,10.7l1.4-1.4l3.2,3.2l8-8L19,5.9L9.6,15.3z";
                case "history":
                    return "M13,3c-4.97,0-9,4.03-9,9H1l3.89,3.89l0.07,0.14L9,12H6c0-3.87,3.13-7,7-7s7,3.13,7,7s-3.13,7-7,7 c-1.93,0-3.68-0.79-4.94-2.06l-1.42,1.42C8.27,19.99,10.51,21,13,21c4.97,0,9-4.03,9-9S17.97,3,13,3z M12,8v5l4.28,2.54l0.72-1.21 l-3.5-2.08V8H12z";
                case "dock_top":
                    return "M19,3H5C3.89,3,3,3.9,3,5v14c0,1.1,0.89,2,2,2h14c1.1,0,2-0.9,2-2V5C21,3.9,20.1,3,19,3z M19,19H5V9h14V19z";
                case "bluetooth":
                    return "M17.71,7.71L12,2h-1v7.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L11,14.41V22h1l5.71-5.71l-4.3-4.29L17.71,7.71z M13,5.83 l1.88,1.88L13,9.59V5.83z M14.88,16.29L13,18.17v-3.76L14.88,16.29z";
                case "videocam":
                    return "M17,10.5V7c0-0.55-0.45-1-1-1H4C3.45,6,3,6.45,3,7v10c0,0.55,0.45,1,1,1h12c0.55,0,1-0.45,1-1v-3.5l4,4v-11L17,10.5z";
                case "lock":
                    return "M18,8h-1V6c0-2.76-2.24-5-5-5S7,3.24,7,6v2H6c-1.1,0-2,0.9-2,2v10c0,1.1,0.9,2,2,2h12c1.1,0,2-0.9,2-2V10 C20,8.9,19.1,8,18,8z M12,17c-1.1,0-2-0.9-2-2s0.9-2,2-2s2,0.9,2,2S13.1,17,12,17z M15.1,8H8.9V6c0-1.71,1.39-3.1,3.1-3.1 s3.1,1.39,3.1,3.1V8z";
                default:
                    return "M12,2C6.48,2,2,6.48,2,12s4.48,10,10,10s10-4.48,10-10S17.52,2,12,2z";
            }
        }
    }

    public static class AlbumArtFactory
    {
        private static readonly object SyncLock = new object();
        private static readonly Dictionary<string, ImageSource> ProceduralCache = new Dictionary<string, ImageSource>();
        private static readonly Dictionary<string, ImageSource> RemoteCache = new Dictionary<string, ImageSource>();
        private static readonly Dictionary<string, List<WeakReference>> PendingTargets = new Dictionary<string, List<WeakReference>>();

        public static void BindArt(Image target, string artKey, string artworkUrl)
        {
            if (target == null) return;
            RenderOptions.SetBitmapScalingMode(target, BitmapScalingMode.LowQuality);
            target.Source = GetArt(artKey);

            if (string.IsNullOrEmpty(artworkUrl)) return;

            ImageSource cached = null;
            bool shouldFetch = false;
            lock (SyncLock)
            {
                if (RemoteCache.TryGetValue(artworkUrl, out cached))
                {
                    target.Source = cached;
                    return;
                }
                List<WeakReference> waiters;
                if (!PendingTargets.TryGetValue(artworkUrl, out waiters))
                {
                    waiters = new List<WeakReference>();
                    PendingTargets[artworkUrl] = waiters;
                    shouldFetch = true;
                }
                waiters.Add(new WeakReference(target));
            }

            if (!shouldFetch) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                ImageSource downloaded = DownloadImage(artworkUrl);
                List<WeakReference> targets = null;
                lock (SyncLock)
                {
                    PendingTargets.TryGetValue(artworkUrl, out targets);
                    PendingTargets.Remove(artworkUrl);
                    if (downloaded != null)
                    {
                        RemoteCache[artworkUrl] = downloaded;
                    }
                }
                if (downloaded != null && targets != null)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        Image img = targets[i].Target as Image;
                        if (img != null && img.Dispatcher != null)
                        {
                            img.Dispatcher.BeginInvoke(new Action(delegate { img.Source = downloaded; }));
                        }
                    }
                }
            });
        }

        private static ImageSource DownloadImage(string url)
        {
            try
            {
                if (File.Exists(url))
                {
                    BitmapImage localBmp = new BitmapImage();
                    localBmp.BeginInit();
                    localBmp.CacheOption = BitmapCacheOption.OnLoad;
                    localBmp.DecodePixelWidth = 360;
                    localBmp.UriSource = new Uri(url, UriKind.Absolute);
                    localBmp.EndInit();
                    localBmp.Freeze();
                    return localBmp;
                }
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 8000;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:88.0) Gecko/20100101 Firefox/88.0";
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null) return null;
                    MemoryStream ms = new MemoryStream();
                    stream.CopyTo(ms);
                    ms.Position = 0;

                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 360;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        public static ImageSource GetArt(string artKey)
        {
            if (string.IsNullOrEmpty(artKey)) artKey = "local_audio";
            lock (SyncLock)
            {
                ImageSource cached;
                if (ProceduralCache.TryGetValue(artKey, out cached))
                {
                    return cached;
                }
                ImageSource generated = RenderArtwork(artKey);
                ProceduralCache[artKey] = generated;
                return generated;
            }
        }

        private static ImageSource RenderArtwork(string artKey)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                Rect full = new Rect(0, 0, 256, 256);

                if (artKey == "glass_harbor")
                {
                    LinearGradientBrush bg = new LinearGradientBrush(
                        Color.FromRgb(26, 46, 64),
                        Color.FromRgb(120, 0, 55),
                        45.0);
                    dc.DrawRectangle(bg, null, full);

                    Brush sun = new SolidColorBrush(Color.FromArgb(200, 255, 175, 194));
                    dc.DrawEllipse(sun, null, new Point(128, 108), 58, 58);

                    Brush wave1 = new SolidColorBrush(Color.FromArgb(140, 151, 245, 204));
                    dc.DrawRectangle(wave1, null, new Rect(0, 166, 256, 18));
                    Brush wave2 = new SolidColorBrush(Color.FromArgb(190, 16, 30, 44));
                    dc.DrawRectangle(wave2, null, new Rect(0, 184, 256, 72));
                    Pen line = new Pen(new SolidColorBrush(Color.FromArgb(180, 255, 248, 247)), 2.5);
                    dc.DrawLine(line, new Point(36, 166), new Point(220, 166));
                }
                else if (artKey == "midnight_telemetry")
                {
                    LinearGradientBrush bg = new LinearGradientBrush(
                        Color.FromRgb(17, 22, 34),
                        Color.FromRgb(0, 108, 78),
                        120.0);
                    dc.DrawRectangle(bg, null, full);

                    Pen gridPen = new Pen(new SolidColorBrush(Color.FromArgb(65, 151, 245, 204)), 1.5);
                    for (int i = 32; i < 256; i += 32)
                    {
                        dc.DrawLine(gridPen, new Point(i, 0), new Point(i, 256));
                        dc.DrawLine(gridPen, new Point(0, i), new Point(256, i));
                    }

                    Pen ring = new Pen(new SolidColorBrush(Color.FromRgb(151, 245, 204)), 3.0);
                    dc.DrawEllipse(null, ring, new Point(128, 128), 72, 72);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 177, 195)), null, new Point(128, 128), 22, 22);
                }
                else if (artKey == "koto_tape")
                {
                    LinearGradientBrush bg = new LinearGradientBrush(
                        Color.FromRgb(235, 212, 216),
                        Color.FromRgb(157, 23, 77),
                        30.0);
                    dc.DrawRectangle(bg, null, full);

                    Pen strings = new Pen(new SolidColorBrush(Color.FromArgb(200, 37, 24, 27)), 2.0);
                    for (int i = 0; i < 7; i++)
                    {
                        double y = 44 + i * 26;
                        dc.DrawLine(strings, new Point(24, y), new Point(232, y));
                    }
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(220, 120, 0, 55)), null, new Point(164, 128), 40, 40);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 248, 247)), null, new Point(164, 128), 14, 14);
                }
                else if (artKey == "velvet_static")
                {
                    LinearGradientBrush bg = new LinearGradientBrush(
                        Color.FromRgb(59, 45, 48),
                        Color.FromRgb(120, 0, 55),
                        60.0);
                    dc.DrawRectangle(bg, null, full);

                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 255, 177, 195)), null, new Rect(46, 46, 110, 110));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(165, 151, 245, 204)), null, new Rect(100, 100, 110, 110));
                    Pen border = new Pen(new SolidColorBrush(Color.FromRgb(255, 248, 247)), 3.0);
                    dc.DrawRectangle(null, border, new Rect(74, 74, 108, 108));
                }
                else if (artKey == "solaris_echoes")
                {
                    RadialGradientBrush bg = new RadialGradientBrush(
                        Color.FromRgb(255, 175, 194),
                        Color.FromRgb(64, 10, 38));
                    dc.DrawRectangle(bg, null, full);

                    Pen orbit = new Pen(new SolidColorBrush(Color.FromArgb(210, 255, 248, 247)), 2.5);
                    dc.DrawEllipse(null, orbit, new Point(128, 128), 92, 92);
                    dc.DrawEllipse(null, orbit, new Point(128, 128), 64, 64);
                    dc.DrawEllipse(null, orbit, new Point(128, 128), 36, 36);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0, 108, 78)), null, new Point(128, 128), 14, 14);
                }
                else
                {
                    LinearGradientBrush bg = new LinearGradientBrush(
                        Color.FromRgb(120, 0, 55),
                        Color.FromRgb(0, 108, 78),
                        45.0);
                    dc.DrawRectangle(bg, null, full);
                    Pen ring = new Pen(new SolidColorBrush(Color.FromArgb(210, 255, 248, 247)), 4.0);
                    dc.DrawEllipse(null, ring, new Point(128, 128), 68, 68);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 248, 247)), null, new Point(128, 128), 16, 16);
                }
            }

            RenderTargetBitmap bmp = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }
    }
}
