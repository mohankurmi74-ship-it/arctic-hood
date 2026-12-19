using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Sonora
{
    internal static class OutputMeter
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            int GetPeakValue(out float pfPeak);
        }

        private static IAudioMeterInformation _meter;
        private static DateTime _lastInit = DateTime.MinValue;

        public static float GetPeak()
        {
            try
            {
                if (_meter == null && (DateTime.UtcNow - _lastInit).TotalSeconds > 3)
                {
                    _lastInit = DateTime.UtcNow;
                    var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                    IMMDevice dev;
                    if (enumerator.GetDefaultAudioEndpoint(0, 1, out dev) == 0 && dev != null)
                    {
                        Guid iid = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
                        object obj;
                        if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0)
                            _meter = obj as IAudioMeterInformation;
                    }
                }
                if (_meter != null)
                {
                    float peak;
                    if (_meter.GetPeakValue(out peak) == 0)
                        return Math.Max(0f, Math.Min(1f, peak));
                }
            }
            catch { _meter = null; }
            return 0f;
        }
    }

    /// <summary>
    /// trylumn.xyz inspired 60fps sweeping screen-edge ambient aura controller.
    /// </summary>
    public class AmbientController : IDisposable
    {
        private readonly AudioEngine _audio;
        private readonly AppSettings _settings;
        private readonly List<LumnEdgeWindow> _windows = new List<LumnEdgeWindow>();
        private readonly DispatcherTimer _timer;
        private string _lastTrackId;
        private Color _albumPrimary = Color.FromRgb(255, 118, 54);
        private Color _albumSecondary = Color.FromRgb(236, 48, 128);
        private double _envelope;
        private double _averageEnergy = 0.08;
        private double _beatFlash;
        private double _orbitAngle;
        private long _lastTickMs;

        public bool IsActive { get; private set; }
        public event Action<bool> StateChanged;
        public event Action<Color, Color> ColorsUpdated;

        public Color CurrentPrimaryColor
        {
            get { return _settings.AmbientAlbumColors ? _albumPrimary : ParseColor(_settings.AmbientFirstColor, Color.FromRgb(255, 118, 54)); }
        }

        public Color CurrentSecondaryColor
        {
            get { return _settings.AmbientAlbumColors ? _albumSecondary : ParseColor(_settings.AmbientSecondColor, Color.FromRgb(236, 48, 128)); }
        }

        public static Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return fallback; }
        }

        public static string FormatHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static List<int> ParseDisplays(string raw)
        {
            var list = new List<int>();
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string p in parts)
                {
                    int idx;
                    if (int.TryParse(p.Trim(), out idx) && !list.Contains(idx)) list.Add(idx);
                }
            }
            if (list.Count == 0) list.Add(0);
            return list;
        }

        public static string JoinDisplays(List<int> list)
        {
            if (list == null || list.Count == 0) return "0";
            var parts = new string[list.Count];
            for (int i = 0; i < list.Count; i++) parts[i] = list[i].ToString();
            return string.Join(",", parts);
        }

        public AmbientController(AudioEngine audio, AppSettings settings)
        {
            _audio = audio;
            _settings = settings;
            _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            _timer.Tick += OnTick;
        }

        public void Toggle()
        {
            if (IsActive) Stop();
            else Start();
        }

        public void Start()
        {
            RebuildWindows();
            SyncAlbumColors(true);
            _lastTickMs = Environment.TickCount;
            IsActive = true;
            _timer.Start();
            if (StateChanged != null) StateChanged(true);
        }

        public void Stop()
        {
            IsActive = false;
            _timer.Stop();
            foreach (LumnEdgeWindow w in _windows)
            {
                try { w.Close(); } catch { }
            }
            _windows.Clear();
            if (StateChanged != null) StateChanged(false);
        }

        public void RefreshConfiguration()
        {
            if (IsActive)
            {
                RebuildWindows();
                SyncAlbumColors(false);
            }
        }

        public void SyncAlbumColors(bool force)
        {
            TrackItem current = _audio != null ? _audio.CurrentTrack : null;
            if (current == null) return;
            if (!force && current.Id == _lastTrackId) return;

            _lastTrackId = current.Id;
            string captureId = current.Id;

            Color[] fallback = ThemePalette.GetFallbackAlbumColors(current.ArtKey);
            _albumPrimary = fallback[0];
            _albumSecondary = fallback[1];
            NotifyColors();

            if (!string.IsNullOrEmpty(current.ArtworkUrl))
            {
                ThemePalette.ExtractAlbumColorsAsync(current.ArtKey, current.ArtworkUrl, delegate(Color primary, Color deep)
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_audio.CurrentTrack != null && _audio.CurrentTrack.Id == captureId)
                        {
                            _albumPrimary = primary;
                            // Richer brighter harmonic secondary for glowing dual-tone Lumn edges
                            _albumSecondary = Color.FromRgb(
                                (byte)Math.Min(255, Math.Max(45, deep.R + 95)),
                                (byte)Math.Min(255, Math.Max(28, deep.G + 45)),
                                (byte)Math.Min(255, Math.Max(65, deep.B + 115)));
                            NotifyColors();
                        }
                    }));
                });
            }
        }

        private void NotifyColors()
        {
            if (ColorsUpdated != null) ColorsUpdated(CurrentPrimaryColor, CurrentSecondaryColor);
        }

        private void RebuildWindows()
        {
            foreach (LumnEdgeWindow w in _windows)
            {
                try { w.Close(); } catch { }
            }
            _windows.Clear();

            System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
            List<int> displays = ParseDisplays(_settings.AmbientDisplays);

            foreach (int screenIdx in displays)
            {
                if (screenIdx < 0 || screenIdx >= screens.Length) continue;
                var w = new LumnEdgeWindow(screens[screenIdx].Bounds);
                w.Show();
                _windows.Add(w);
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!IsActive) return;

            if (_settings.AmbientAlbumColors)
                SyncAlbumColors(false);

            long nowMs = Environment.TickCount;
            double dt = Math.Max(0.005, Math.Min(0.05, (nowMs - _lastTickMs) / 1000.0));
            _lastTickMs = nowMs;

            float peak = OutputMeter.GetPeak();
            double wave = 0.25 + 0.18 * Math.Sin(nowMs / 320.0);
            double input = peak > 0.01 ? peak : (_audio.IsPlaying ? wave : 0.06);

            if (input > _envelope) _envelope = _envelope * 0.42 + input * 0.58;
            else _envelope = _envelope * 0.90 + input * 0.10;

            _averageEnergy = _averageEnergy * 0.95 + input * 0.05;
            if (input > _averageEnergy * 1.38 && input > 0.15)
                _beatFlash = Math.Min(1.0, _beatFlash + 0.48);
            else
                _beatFlash *= 0.86;

            int mode = _settings.AmbientMode; // 0=Default, 1=Music Sync, 2=Idle, 3=No Animation
            double angularSpeedDegPerSec = mode == 3 ? 0.0 : (mode == 2 ? 42.0 : (36.0 + _envelope * 95.0));
            _orbitAngle = (_orbitAngle + angularSpeedDegPerSec * dt) % 360.0;

            double opacity = _settings.AmbientBrightness;
            if (mode == 0) // Default
                opacity = Math.Max(0.28, Math.Min(1.0, _settings.AmbientBrightness * (0.62 + _envelope * 0.48)));
            else if (mode == 1) // Music Sync
                opacity = Math.Max(0.20, Math.Min(1.0, _settings.AmbientBrightness * (0.42 + _envelope * 0.72 + _beatFlash * 0.30)));
            else if (mode == 2) // Idle gentle wave
                opacity = Math.Max(0.35, Math.Min(1.0, _settings.AmbientBrightness * (0.72 + 0.16 * Math.Sin(nowMs / 800.0))));

            double normalizedGlow = _settings.AmbientGlow <= 1.5 ? _settings.AmbientGlow : (_settings.AmbientGlow / 100.0);
            double glowScale = Math.Max(0.15, Math.Min(1.0, normalizedGlow));
            double thickness = Math.Max(10, Math.Min(110, _settings.AmbientWidth));

            Color c1 = CurrentPrimaryColor;
            Color c2 = CurrentSecondaryColor;

            foreach (LumnEdgeWindow w in _windows)
            {
                w.UpdateFrame(c1, c2, _orbitAngle, opacity, thickness, glowScale, _beatFlash, mode == 3);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }

    /// <summary>
    /// Single transparent click-through GPU-rotated perimeter neon edge overlay (trylumn.xyz fidelity).
    /// </summary>
    public sealed class LumnEdgeWindow : Window
    {
        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private readonly Border _outerGlowBorder;
        private readonly Border _coreRimBorder;
        private readonly Border _counterGlowBorder;
        private readonly BlurEffect _outerBlur;
        private readonly BlurEffect _coreBlur;
        private readonly LinearGradientBrush _sweepBrush;
        private readonly LinearGradientBrush _counterBrush;
        private readonly GradientStop _stop0, _stop1, _stop2, _stop3, _stop4;
        private readonly GradientStop _cStop0, _cStop1, _cStop2;
        private readonly RotateTransform _sweepRotate;
        private readonly RotateTransform _counterRotate;
        private Color _cachedC1, _cachedC2;
        private bool _hasCachedColors;

        public LumnEdgeWindow(System.Drawing.Rectangle bounds)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            IsHitTestVisible = false;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;

            _sweepRotate = new RotateTransform(0, 0.5, 0.5);
            _sweepBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                RelativeTransform = _sweepRotate
            };
            _stop0 = new GradientStop(Colors.OrangeRed, 0.00);
            _stop1 = new GradientStop(Colors.DeepPink, 0.30);
            _stop2 = new GradientStop(Color.FromArgb(40, 255, 110, 60), 0.58);
            _stop3 = new GradientStop(Color.FromArgb(15, 255, 110, 60), 0.78);
            _stop4 = new GradientStop(Colors.OrangeRed, 1.00);
            _sweepBrush.GradientStops.Add(_stop0);
            _sweepBrush.GradientStops.Add(_stop1);
            _sweepBrush.GradientStops.Add(_stop2);
            _sweepBrush.GradientStops.Add(_stop3);
            _sweepBrush.GradientStops.Add(_stop4);

            _counterRotate = new RotateTransform(180, 0.5, 0.5);
            _counterBrush = new LinearGradientBrush
            {
                StartPoint = new Point(1, 0),
                EndPoint = new Point(0, 1),
                RelativeTransform = _counterRotate
            };
            _cStop0 = new GradientStop(Colors.DeepPink, 0.0);
            _cStop1 = new GradientStop(Color.FromArgb(20, 255, 100, 180), 0.5);
            _cStop2 = new GradientStop(Colors.OrangeRed, 1.0);
            _counterBrush.GradientStops.Add(_cStop0);
            _counterBrush.GradientStops.Add(_cStop1);
            _counterBrush.GradientStops.Add(_cStop2);

            _outerBlur = new BlurEffect { Radius = 36, RenderingBias = RenderingBias.Performance };
            _coreBlur = new BlurEffect { Radius = 5, RenderingBias = RenderingBias.Performance };

            Grid root = new Grid { IsHitTestVisible = false };

            // Outer feathered bloom perimeter
            _outerGlowBorder = new Border
            {
                BorderBrush = _sweepBrush,
                BorderThickness = new Thickness(18),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(-8),
                Effect = _outerBlur,
                IsHitTestVisible = false
            };

            // Counter-rotating liquid trance glow wave
            _counterGlowBorder = new Border
            {
                BorderBrush = _counterBrush,
                BorderThickness = new Thickness(12),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(-4),
                Effect = _outerBlur,
                IsHitTestVisible = false
            };

            // Inner razor-crisp neon rim matching Lumn's glowing bezel edge
            _coreRimBorder = new Border
            {
                BorderBrush = _sweepBrush,
                BorderThickness = new Thickness(3.5),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(1),
                Effect = _coreBlur,
                IsHitTestVisible = false
            };

            root.Children.Add(_outerGlowBorder);
            root.Children.Add(_counterGlowBorder);
            root.Children.Add(_coreRimBorder);
            Content = root;

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, -20);
                SetWindowLong(hwnd, -20, ex | 0x20 | 0x80 | 0x08000000);
                SetWindowPos(hwnd, new IntPtr(-1), bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0010 | 0x0040);
            };
        }

        public void UpdateFrame(Color c1, Color c2, double angleDeg, double opacity, double thickness, double glowScale, double beatFlash, bool steadyFullRim)
        {
            _sweepRotate.Angle = angleDeg;
            _counterRotate.Angle = (360.0 - angleDeg * 0.65) % 360.0;

            double outerThick = Math.Max(8, thickness * 0.42 + beatFlash * 10);
            double coreThick = Math.Max(2.2, Math.Min(7.0, thickness * 0.08 + beatFlash * 1.5));
            _outerGlowBorder.BorderThickness = new Thickness(outerThick);
            _counterGlowBorder.BorderThickness = new Thickness(outerThick * 0.72);
            _coreRimBorder.BorderThickness = new Thickness(coreThick);

            _outerBlur.Radius = 16 + glowScale * 44 + beatFlash * 12;
            _outerGlowBorder.Opacity = Math.Min(1.0, opacity * (0.55 + glowScale * 0.45));
            _counterGlowBorder.Opacity = Math.Min(0.85, opacity * (0.35 + beatFlash * 0.45));
            _coreRimBorder.Opacity = Math.Min(1.0, opacity * 0.96);

            if (!_hasCachedColors || _cachedC1 != c1 || _cachedC2 != c2 || steadyFullRim)
            {
                _hasCachedColors = true;
                _cachedC1 = c1;
                _cachedC2 = c2;
                _stop0.Color = c1;
                _stop1.Color = c2;
                _stop2.Color = steadyFullRim ? c1 : Color.FromArgb(55, c1.R, c1.G, c1.B);
                _stop3.Color = steadyFullRim ? c2 : Color.FromArgb(20, c2.R, c2.G, c2.B);
                _stop4.Color = c1;
                _cStop0.Color = c2;
                _cStop1.Color = Color.FromArgb(25, c1.R, c1.G, c1.B);
                _cStop2.Color = c1;
            }
        }
    }

    /// <summary>
    /// Floating Lumn Settings Drawer modeled directly on trylumn.xyz UI.
    /// </summary>
    public class AmbientWindow : Window
    {
        private readonly AudioEngine _audio;
        private readonly AppSettings _settings;
        private readonly AmbientController _controller;

        private ComboBox _modeBox;
        private Slider _widthSlider, _glowSlider, _brightSlider;
        private CheckBox _albumCb;
        private Button _toggleBtn, _firstColorBtn, _secondColorBtn;
        private StackPanel _displaysPanel;
        private TextBlock _statusText;
        private Border _previewSwatch;

        public AmbientWindow(AudioEngine audio, AppSettings settings, AmbientController controller)
        {
            _audio = audio;
            _settings = settings;
            _controller = controller;

            Title = "Lumn Ambient Lighting - Arctic hood";
            Width = 420;
            Height = 610;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(24, 22, 30));
            Foreground = Brushes.White;

            BuildUi();
            _controller.StateChanged += OnControllerStateChanged;
            _controller.ColorsUpdated += OnColorsUpdated;
            Closed += delegate
            {
                _controller.StateChanged -= OnControllerStateChanged;
                _controller.ColorsUpdated -= OnColorsUpdated;
                _settings.Save();
            };
        }

        private void BuildUi()
        {
            var root = new StackPanel { Margin = new Thickness(22) };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 118, 54)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock { Text = "LUMN GLOW", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.Black };
            DockPanel.SetDock(badge, Dock.Right);
            header.Children.Add(badge);

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock { Text = "Lumn Edge Aura", FontFamily = ThemePalette.HeadlineFont, FontSize = 22, FontWeight = FontWeights.Bold });
            titleStack.Children.Add(new TextBlock { Text = "60fps sweeping screen-edge aura synced to playback", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(175, 175, 185)), Margin = new Thickness(0, 2, 0, 0) });
            header.Children.Add(titleStack);
            root.Children.Add(header);

            _previewSwatch = new Border
            {
                Height = 42,
                CornerRadius = new CornerRadius(10),
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(2),
                Margin = new Thickness(0, 0, 0, 16),
                Padding = new Thickness(12, 0, 12, 0)
            };
            _previewSwatch.Child = new TextBlock { Text = "Perimeter Gradient Blend", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            UpdatePreviewSwatch();
            root.Children.Add(_previewSwatch);

            root.Children.Add(Label("Animation"));
            _modeBox = new ComboBox { Margin = new Thickness(0, 4, 0, 12), Padding = new Thickness(8, 6, 8, 6) };
            _modeBox.Items.Add("Default (Smooth Orbit + Audio)");
            _modeBox.Items.Add("Music Sync (WASAPI Beat Envelope)");
            _modeBox.Items.Add("Idle (Slow Continuous Orbit)");
            _modeBox.Items.Add("No Animation (Full Static Rim)");
            _modeBox.SelectedIndex = Math.Max(0, Math.Min(3, _settings.AmbientMode));
            _modeBox.SelectionChanged += delegate
            {
                _settings.AmbientMode = _modeBox.SelectedIndex;
                _controller.RefreshConfiguration();
            };
            root.Children.Add(_modeBox);

            root.Children.Add(Label("Thickness"));
            _widthSlider = new Slider { Minimum = 12, Maximum = 110, Value = Math.Max(12, Math.Min(110, _settings.AmbientWidth)), Margin = new Thickness(0, 2, 0, 10) };
            _widthSlider.ValueChanged += delegate { _settings.AmbientWidth = _widthSlider.Value; };
            root.Children.Add(_widthSlider);

            root.Children.Add(Label("Glow"));
            double initGlow = _settings.AmbientGlow <= 1.5 ? _settings.AmbientGlow * 100.0 : _settings.AmbientGlow;
            _glowSlider = new Slider { Minimum = 15, Maximum = 100, Value = Math.Max(15, Math.Min(100, initGlow)), Margin = new Thickness(0, 2, 0, 10) };
            _glowSlider.ValueChanged += delegate { _settings.AmbientGlow = _glowSlider.Value / 100.0; };
            root.Children.Add(_glowSlider);

            root.Children.Add(Label("Brightness"));
            _brightSlider = new Slider { Minimum = 0.2, Maximum = 1.0, Value = Math.Max(0.2, _settings.AmbientBrightness), Margin = new Thickness(0, 2, 0, 14) };
            _brightSlider.ValueChanged += delegate { _settings.AmbientBrightness = _brightSlider.Value; };
            root.Children.Add(_brightSlider);

            _albumCb = new CheckBox
            {
                Content = "Sync colors automatically from playing album art",
                Foreground = Brushes.White,
                IsChecked = _settings.AmbientAlbumColors,
                Margin = new Thickness(0, 0, 0, 12)
            };
            _albumCb.Checked += delegate { _settings.AmbientAlbumColors = true; _controller.SyncAlbumColors(true); UpdatePreviewSwatch(); };
            _albumCb.Unchecked += delegate { _settings.AmbientAlbumColors = false; UpdatePreviewSwatch(); };
            root.Children.Add(_albumCb);

            var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            Color c1Init = AmbientController.ParseColor(_settings.AmbientFirstColor, Color.FromRgb(255, 118, 54));
            Color c2Init = AmbientController.ParseColor(_settings.AmbientSecondColor, Color.FromRgb(236, 48, 128));
            _firstColorBtn = CreateColorBtn("Primary Color", c1Init, delegate(Color c) { _settings.AmbientFirstColor = AmbientController.FormatHex(c); _settings.AmbientAlbumColors = false; _albumCb.IsChecked = false; UpdatePreviewSwatch(); });
            _secondColorBtn = CreateColorBtn("Secondary Color", c2Init, delegate(Color c) { _settings.AmbientSecondColor = AmbientController.FormatHex(c); _settings.AmbientAlbumColors = false; _albumCb.IsChecked = false; UpdatePreviewSwatch(); });
            colorRow.Children.Add(_firstColorBtn);
            colorRow.Children.Add(_secondColorBtn);
            root.Children.Add(colorRow);

            root.Children.Add(Label("Display"));
            _displaysPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 16) };
            System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
            List<int> selectedDisplays = AmbientController.ParseDisplays(_settings.AmbientDisplays);
            for (int i = 0; i < screens.Length; i++)
            {
                int idx = i;
                var cb = new CheckBox
                {
                    Content = string.Format("Display {0} ({1}x{2})", i + 1, screens[i].Bounds.Width, screens[i].Bounds.Height),
                    Foreground = Brushes.White,
                    IsChecked = selectedDisplays.Contains(i),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                cb.Checked += delegate
                {
                    if (!selectedDisplays.Contains(idx)) selectedDisplays.Add(idx);
                    _settings.AmbientDisplays = AmbientController.JoinDisplays(selectedDisplays);
                    _controller.RefreshConfiguration();
                };
                cb.Unchecked += delegate
                {
                    selectedDisplays.Remove(idx);
                    _settings.AmbientDisplays = AmbientController.JoinDisplays(selectedDisplays);
                    _controller.RefreshConfiguration();
                };
                _displaysPanel.Children.Add(cb);
            }
            root.Children.Add(_displaysPanel);

            _toggleBtn = new Button
            {
                Height = 40,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _toggleBtn.Click += delegate { _controller.Toggle(); };
            root.Children.Add(_toggleBtn);

            _statusText = new TextBlock { Margin = new Thickness(0, 10, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 180)), FontSize = 11 };
            root.Children.Add(_statusText);

            Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            OnControllerStateChanged(_controller.IsActive);
        }

        private void OnControllerStateChanged(bool active)
        {
            if (_toggleBtn == null) return;
            _toggleBtn.Content = active ? "Turn Off Lumn Edge Aura" : "Turn On Lumn Edge Aura";
            _toggleBtn.Background = active ? new SolidColorBrush(Color.FromRgb(54, 52, 64)) : new SolidColorBrush(Color.FromRgb(255, 118, 54));
            _toggleBtn.Foreground = active ? Brushes.White : Brushes.Black;
            _statusText.Text = active ? "60fps sweeping edge glow active" : "Inactive";
        }

        private void OnColorsUpdated(Color c1, Color c2)
        {
            UpdatePreviewSwatch();
        }

        private void UpdatePreviewSwatch()
        {
            if (_previewSwatch == null) return;
            Color c1 = _controller.CurrentPrimaryColor;
            Color c2 = _controller.CurrentSecondaryColor;
            _previewSwatch.Background = new LinearGradientBrush(c1, c2, 0);
        }

        private Button CreateColorBtn(string text, Color init, Action<Color> onPicked)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(init),
                Foreground = (init.R * 0.299 + init.G * 0.587 + init.B * 0.114 > 140) ? Brushes.Black : Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += delegate
            {
                using (var dlg = new System.Windows.Forms.ColorDialog())
                {
                    dlg.Color = System.Drawing.Color.FromArgb(init.A, init.R, init.G, init.B);
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        Color c = Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
                        init = c;
                        b.Background = new SolidColorBrush(c);
                        b.Foreground = (c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 140) ? Brushes.Black : Brushes.White;
                        onPicked(c);
                    }
                }
            };
            return b;
        }

        private TextBlock Label(string t)
        {
            return new TextBlock { Text = t, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(210, 210, 220)) };
        }
    }
}
