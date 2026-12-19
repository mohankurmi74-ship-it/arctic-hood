using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Sonora
{
    public sealed class NotchCalendarEvent
    {
        public string Id { get; set; }
        public string DateKey { get; set; } // yyyy-MM-dd
        public string Time { get; set; }
        public string Title { get; set; }
    }

    public sealed class NotchReminderItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public bool Done { get; set; }
    }

    public sealed class NotchShelfItem
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public long SizeBytes { get; set; }
    }

    public sealed class NotchNotificationItem
    {
        public string Title { get; set; }
        public string Body { get; set; }
        public string TimeLabel { get; set; }
        public string Icon { get; set; }
    }

    public sealed class NotchBluetoothDevice
    {
        public string Name { get; set; }
        public string Status { get; set; }
        public bool Connected { get; set; }
    }

    // Software display backlight dimming overlay (fallback/complement to WMI brightness)
    public sealed class BacklightDimOverlayWindow : Window
    {
        private readonly Border _scrim;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        public BacklightDimOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            Focusable = false;
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            _scrim = new Border { Background = Brushes.Black, Opacity = 0.0, IsHitTestVisible = false };
            Content = _scrim;
            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int exStyle = GetWindowLong(hwnd, -20);
                SetWindowLong(hwnd, -20, exStyle | 0x20 | 0x80); // WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW
            };
        }

        public void SetBacklightLevel(double percent)
        {
            double clamped = Math.Max(15, Math.Min(100, percent));
            double dimOpacity = (100.0 - clamped) / 100.0 * 0.72;
            _scrim.Opacity = dimOpacity;
            if (dimOpacity <= 0.01)
            {
                if (IsVisible) Hide();
            }
            else
            {
                if (!IsVisible) Show();
            }
        }
    }

    // Floating Lock Screen / Desktop Companion Widget
    public sealed class LockScreenWidgetWindow : Window
    {
        private readonly AudioEngine _audio;
        private readonly Action _openApp;
        private readonly TextBlock _clockText;
        private readonly TextBlock _dateText;
        private readonly TextBlock _trackTitle;
        private readonly TextBlock _trackArtist;
        private readonly TextBlock _weatherText;
        private readonly TextBlock _batteryText;
        private readonly Image _artImg;
        private readonly Button _playBtn;
        private readonly DispatcherTimer _clockTimer;

        public LockScreenWidgetWindow(AudioEngine audio, Action openApp)
        {
            _audio = audio;
            _openApp = openApp;
            Icon = Brand.Logo();
            Title = "Arctic hood Lock Widget";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = false;
            Width = 310;
            SizeToContent = SizeToContent.Height;
            Left = Math.Max(30, SystemParameters.WorkArea.Right - 350);
            Top = 74;

            Border card = new Border
            {
                CornerRadius = new CornerRadius(24),
                Padding = new Thickness(20, 18, 20, 18),
                Background = new SolidColorBrush(Color.FromArgb(228, 12, 14, 22)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 8, Opacity = 0.55 }
            };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            StackPanel root = new StackPanel();

            Grid topMeta = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            _dateText = new TextBlock
            {
                Text = DateTime.Now.ToString("ddd, MMM d"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 220, 228, 244)),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            StackPanel rightStatus = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _weatherText = new TextBlock
            {
                Text = "⛅ --°",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(215, 195, 224, 255)),
                Margin = new Thickness(0, 0, 8, 0)
            };
            _batteryText = new TextBlock
            {
                Text = "🔋 100%",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(215, 140, 240, 175))
            };
            rightStatus.Children.Add(_weatherText);
            rightStatus.Children.Add(_batteryText);
            topMeta.Children.Add(_dateText);
            topMeta.Children.Add(rightStatus);
            root.Children.Add(topMeta);

            _clockText = new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm"),
                FontSize = 46,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 14)
            };
            root.Children.Add(_clockText);

            Border mediaPill = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 8, 10, 8),
                Background = new SolidColorBrush(Color.FromArgb(145, 28, 32, 46)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            Grid mGrid = new Grid();
            mGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            mGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border artClip = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(30, 34, 48)) };
            _artImg = new Image { Stretch = Stretch.UniformToFill };
            artClip.Child = _artImg;
            Grid.SetColumn(artClip, 0);
            mGrid.Children.Add(artClip);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            _trackTitle = new TextBlock { Text = "Nothing Playing", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis };
            _trackArtist = new TextBlock { Text = "Tap to open Arctic hood", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(165, 178, 200)), TextTrimming = TextTrimming.CharacterEllipsis };
            meta.Children.Add(_trackTitle);
            meta.Children.Add(_trackArtist);
            meta.MouseLeftButtonUp += delegate { if (_openApp != null) _openApp(); };
            meta.Cursor = Cursors.Hand;
            Grid.SetColumn(meta, 1);
            mGrid.Children.Add(meta);

            _playBtn = new Button
            {
                Content = "▶",
                Width = 30,
                Height = 30,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            _playBtn.Click += delegate { if (_audio != null) _audio.TogglePlay(); };
            Grid.SetColumn(_playBtn, 2);
            mGrid.Children.Add(_playBtn);

            mediaPill.Child = mGrid;
            root.Children.Add(mediaPill);
            card.Child = root;
            Content = card;

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += delegate { RefreshClockAndBattery(); };
            _clockTimer.Start();
            RefreshTrack();
        }

        public void SetWeatherSummary(string summary)
        {
            if (!string.IsNullOrEmpty(summary)) _weatherText.Text = summary;
        }

        public void RefreshTrack()
        {
            if (_audio == null) return;
            TrackItem t = _audio.CurrentTrack;
            if (t != null)
            {
                _trackTitle.Text = t.Title ?? "Unknown";
                _trackArtist.Text = t.Artist ?? "Artist";
                AlbumArtFactory.BindArt(_artImg, t.Id ?? t.Title, t.ArtworkUrl);
            }
            _playBtn.Content = _audio.IsPlaying ? "❚❚" : "▶";
        }

        private void RefreshClockAndBattery()
        {
            _clockText.Text = DateTime.Now.ToString("HH:mm");
            _dateText.Text = DateTime.Now.ToString("ddd, MMM d");
            try
            {
                WF.PowerStatus ps = WF.SystemInformation.PowerStatus;
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                if (pct > 100 || pct < 0) pct = 100;
                bool chg = ps.PowerLineStatus == WF.PowerLineStatus.Online;
                _batteryText.Text = (chg ? "⚡ " : "🔋 ") + pct + "%";
            }
            catch { }
        }

        protected override void OnClosed(EventArgs e)
        {
            _clockTimer.Stop();
            base.OnClosed(e);
        }
    }

    public sealed class NotchWindow : Window
    {
        private readonly AudioEngine _audio;
        private readonly AppSettings _settings;
        private readonly Action _focusMainApp;
        private readonly Action<int> _onSelectWeatherLyricsStyle;

        private readonly Border _shell;
        private readonly Border _compactPanel;
        private readonly Grid _expandedPanel;
        private readonly StackPanel _tabBar;
        private readonly Grid _contentHost;

        // Compact pill widgets
        private readonly Image _miniArt;
        private readonly TextBlock _miniTitle;
        private readonly TextBlock _miniWeather;
        private readonly TextBlock _miniBattery;
        private readonly Border _miniBatteryBadge;
        private readonly Border _miniWaveDot;

        // Home Playback controls
        private Image _homeArt;
        private TextBlock _homeTitle;
        private TextBlock _homeArtist;
        private TextBlock _homeElapsed;
        private TextBlock _homeTotal;
        private Border _homeSeekTrack;
        private Border _homeSeekFill;
        private Button _homePlayBtn;
        private TextBlock _homeTickerText;

        // Home Calendar
        private DateTime _selectedDate = DateTime.Today;
        private TextBlock _calMonthLabel;
        private TextBlock _calYearLabel;
        private StackPanel _calDaysRow;
        private StackPanel _calEventsStack;
        private TextBox _calInputBox;

        // Top expanded status bar
        private TextBlock _topBatteryText;
        private Border _topChargePill;
        private TextBlock _topPomodoroBadge;

        // Feature collections persisted in LocalAppData
        private readonly List<NotchCalendarEvent> _events = new List<NotchCalendarEvent>();
        private readonly List<NotchReminderItem> _reminders = new List<NotchReminderItem>();
        private readonly List<NotchShelfItem> _shelf = new List<NotchShelfItem>();
        private readonly List<NotchNotificationItem> _notifications = new List<NotchNotificationItem>();
        private readonly List<NotchBluetoothDevice> _btDevices = new List<NotchBluetoothDevice>();

        private string _weatherSummary = "⛅ 24°C Clear";
        private string _weatherDetail = "Fetching weather...";
        private int _suggestedWeatherStyle = -1;

        private int _activeTab; // 0=Home, 1=Shelf, 2=Reminders, 3=Mirror, 4=Weather, 5=HUD/BT, 6=Extensions, 7=Notifications, 8=Customize
        private bool _isExpanded;
        private bool _pinnedOpen;
        private readonly DispatcherTimer _autoHideTimer;
        private readonly DispatcherTimer _statusTimer;
        private readonly DispatcherTimer _pomodoroTimer;
        private int _pomodoroSec = 25 * 60;
        private bool _pomodoroRunning;
        private double _softwareBacklight = 100.0;
        private double _wmiBrightness = 80.0;
        private Point _gestureStart;
        private bool _gestureTracking;

        private BacklightDimOverlayWindow _dimOverlay;
        private LockScreenWidgetWindow _lockWidget;

        // Mirror camera state (avicap32 frame callback -> WPF WriteableBitmap, zero HwndHost glitch)
        private Image _mirrorImg;
        private TextBlock _mirrorStatus;
        private bool _mirrorActive;
        private bool _mirrorFlip = true;
        private IntPtr _capHwnd = IntPtr.Zero;
        private FrameCallbackDelegate _capCallbackKeepAlive;
        private WriteableBitmap _mirrorBitmap;
        private int _camW = 320;
        private int _camH = 240;

        private delegate IntPtr FrameCallbackDelegate(IntPtr hWnd, IntPtr lpVHdr);

        [StructLayout(LayoutKind.Sequential)]
        private struct VIDEOHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesUsed;
            public uint dwTimeCaptured;
            public IntPtr dwUser;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
            public IntPtr[] dwReserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [DllImport("avicap32.dll", EntryPoint = "capCreateCaptureWindowW", CharSet = CharSet.Unicode)]
        private static extern IntPtr CapCreateCaptureWindow(string lpszWindowName, int dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hwndParent, int nID);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, FrameCallbackDelegate lParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hwnd);

        private const int WM_USER = 0x0400;
        private const int WM_CAP_DRIVER_CONNECT = WM_USER + 10;
        private const int WM_CAP_DRIVER_DISCONNECT = WM_USER + 11;
        private const int WM_CAP_SET_PREVIEW = WM_USER + 50;
        private const int WM_CAP_SET_PREVIEWRATE = WM_USER + 52;
        private const int WM_CAP_SET_VIDEOFORMAT = WM_USER + 45;
        private const int WM_CAP_GET_VIDEOFORMAT = WM_USER + 44;
        private const int WM_CAP_SET_CALLBACK_FRAME = WM_USER + 5;

        public NotchWindow(AudioEngine audio, AppSettings settings, Action focusMainApp, Action<int> onSelectWeatherLyricsStyle)
        {
            _audio = audio;
            _settings = settings;
            _focusMainApp = focusMainApp;
            _onSelectWeatherLyricsStyle = onSelectWeatherLyricsStyle;

            Icon = Brand.Logo();
            Title = "Arctic hood Dynamic Notch";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            AllowDrop = true;

            LoadPersistedData();
            AddNotification("Arctic hood Notch Ready", "Hover the top pill for Playback, Calendar, Mirror, Shelf & HUD.", "✨");

            _shell = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 5, 8)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 165, 32, 42)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 6, Opacity = 0.65 },
                ClipToBounds = true
            };

            Grid outer = new Grid();

            // 1. Compact Pill View
            _compactPanel = new Border
            {
                Padding = new Thickness(14, 6, 14, 6),
                Height = Math.Max(30, Math.Min(48, _settings.NotchHeight)),
                MinWidth = 228,
                Cursor = Cursors.Hand
            };
            StackPanel compactRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border miniArtClip = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(5), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(26, 28, 36)), Margin = new Thickness(0, 0, 8, 0) };
            _miniArt = new Image { Stretch = Stretch.UniformToFill };
            miniArtClip.Child = _miniArt;
            compactRow.Children.Add(miniArtClip);

            _miniWaveDot = new Border
            {
                Width = 7, Height = 7, CornerRadius = new CornerRadius(99),
                Background = new SolidColorBrush(Color.FromRgb(30, 215, 96)),
                Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center
            };
            compactRow.Children.Add(_miniWaveDot);

            _miniTitle = new TextBlock
            {
                Text = "Arctic hood",
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                MaxWidth = 170, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            compactRow.Children.Add(_miniTitle);

            _miniWeather = new TextBlock
            {
                Text = "⛅",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(200, 200, 224, 255)),
                Margin = new Thickness(10, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            compactRow.Children.Add(_miniWeather);

            _miniBattery = new TextBlock
            {
                Text = "74%",
                FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(225, 240, 244, 250)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            compactRow.Children.Add(_miniBattery);

            _miniBatteryBadge = new Border
            {
                Width = 18, Height = 10, CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromRgb(48, 209, 88)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "⚡", FontSize = 7.5, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            compactRow.Children.Add(_miniBatteryBadge);

            _compactPanel.Child = compactRow;
            outer.Children.Add(_compactPanel);

            // 2. Expanded Dynamic Island View
            _expandedPanel = new Grid { Visibility = Visibility.Collapsed };
            _expandedPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            _expandedPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top bar: icons left, battery & settings right
            Grid topHeader = new Grid { Margin = new Thickness(14, 6, 14, 0) };
            _tabBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            BuildTabStrip();
            topHeader.Children.Add(_tabBar);

            StackPanel topRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            _topPomodoroBadge = new TextBlock
            {
                Text = "",
                FontSize = 11, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 180, 90)),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            topRight.Children.Add(_topPomodoroBadge);

            Button pinBtn = MakeMiniIconBtn("📌", "Pin / Keep Notch Expanded", delegate
            {
                _pinnedOpen = !_pinnedOpen;
                AddNotification("Notch Pin", _pinnedOpen ? "Notch pinned expanded." : "Auto-collapse restored.", "📌");
            });
            topRight.Children.Add(pinBtn);

            Button gearBtn = MakeMiniIconBtn("⚙", "Notch Sizing & Gestures", delegate { SelectTab(8); });
            gearBtn.Margin = new Thickness(4, 0, 8, 0);
            topRight.Children.Add(gearBtn);

            _topBatteryText = new TextBlock
            {
                Text = "74%",
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            topRight.Children.Add(_topBatteryText);

            _topChargePill = new Border
            {
                Width = 22, Height = 12, CornerRadius = new CornerRadius(3.5),
                Background = new SolidColorBrush(Color.FromRgb(48, 209, 88)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "⚡", FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            topRight.Children.Add(_topChargePill);

            topHeader.Children.Add(topRight);
            Grid.SetRow(topHeader, 0);
            _expandedPanel.Children.Add(topHeader);

            _contentHost = new Grid { Margin = new Thickness(14, 4, 14, 12) };
            Grid.SetRow(_contentHost, 1);
            _expandedPanel.Children.Add(_contentHost);

            outer.Children.Add(_expandedPanel);
            _shell.Child = outer;
            Content = _shell;

            // Drag & Drop directly onto notch (opens Shelf tab smoothly!)
            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    Expand();
                    SelectTab(1);
                }
            };
            Drop += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0)
                    {
                        AddFilesToShelf(files);
                    }
                }
            };

            // Mouse hover & customizable gestures
            _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
            _autoHideTimer.Tick += delegate
            {
                _autoHideTimer.Stop();
                if (!_pinnedOpen && _settings.NotchAutoHide && !IsMouseOver && !_mirrorActive)
                {
                    Collapse();
                }
            };

            MouseEnter += delegate
            {
                _autoHideTimer.Stop();
                if (!_isExpanded) Expand();
            };
            MouseLeave += delegate
            {
                if (_settings.NotchAutoHide && !_pinnedOpen && !_mirrorActive)
                {
                    _autoHideTimer.Stop();
                    _autoHideTimer.Start();
                }
            };

            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _gestureStart = e.GetPosition(this);
                _gestureTracking = true;
            };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!_gestureTracking) return;
                _gestureTracking = false;
                Point end = e.GetPosition(this);
                double dx = end.X - _gestureStart.X;
                if (Math.Abs(dx) > 48)
                {
                    HandleSwipeGesture(dx < 0);
                    e.Handled = true;
                }
                else if (!_isExpanded)
                {
                    HandleCompactClickGesture();
                }
            };
            MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                if (_audio != null && _settings.NotchSwipeAction == 1)
                {
                    _audio.SetVolume(_audio.Volume + (e.Delta > 0 ? 0.05 : -0.05));
                    AddNotification("Volume HUD", "Volume set to " + (int)Math.Round(_audio.Volume * 100) + "%", "🎚️");
                }
            };

            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _statusTimer.Tick += delegate { RefreshSystemTelemetry(); };
            _statusTimer.Start();

            _pomodoroTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _pomodoroTimer.Tick += delegate
            {
                if (_pomodoroRunning && _pomodoroSec > 0)
                {
                    _pomodoroSec--;
                    UpdatePomodoroBadge();
                    if (_pomodoroSec == 0)
                    {
                        _pomodoroRunning = false;
                        AddNotification("Focus Timer Complete", "25-minute session finished! Take a 5-min break.", "🍅");
                        _pomodoroSec = 25 * 60;
                        UpdatePomodoroBadge();
                    }
                }
            };
            _pomodoroTimer.Start();

            ApplyGeometrySettings();
            SelectTab(0);
            RefreshAudioState();
            RefreshSystemTelemetry();
            Task.Run(delegate { return RefreshWeatherAsync(); });
        }

        private void HandleSwipeGesture(bool isLeft)
        {
            int mode = _settings.NotchSwipeAction;
            if (mode == 1)
            {
                if (_audio != null) _audio.SetVolume(_audio.Volume + (isLeft ? -0.10 : 0.10));
            }
            else if (mode == 2)
            {
                int next = isLeft ? (_activeTab + 1) % 9 : (_activeTab + 8) % 9;
                if (!_isExpanded) Expand();
                SelectTab(next);
            }
            else
            {
                if (_audio != null)
                {
                    if (isLeft) _audio.Next();
                    else _audio.Previous();
                }
            }
        }

        private void HandleCompactClickGesture()
        {
            int act = _settings.NotchClickAction;
            if (act == 1)
            {
                if (_audio != null) _audio.TogglePlay();
            }
            else if (act == 2)
            {
                Expand();
                SelectTab(1);
            }
            else if (act == 3)
            {
                if (_focusMainApp != null) _focusMainApp();
            }
            else
            {
                Expand();
            }
        }

        private void BuildTabStrip()
        {
            _tabBar.Children.Clear();
            string[] icons = { "🏠", "📚", "☑️", "📷", "⛅", "🎚️", "🧩", "🔔" };
            string[] tips = { "Playback & Calendar", "Shelf & AirDrop Share", "Reminders", "Mirror Camera", "Live Weather", "System HUD & Bluetooth", "Extensions & Lock Widget", "Notifications" };
            for (int i = 0; i < icons.Length; i++)
            {
                int tabIdx = i;
                Button btn = MakeMiniIconBtn(icons[i], tips[i], delegate { SelectTab(tabIdx); });
                btn.Tag = tabIdx;
                btn.Margin = new Thickness(0, 0, 4, 0);
                _tabBar.Children.Add(btn);
            }
        }

        private Button MakeMiniIconBtn(string glyph, string tip, Action onClick)
        {
            Button b = new Button
            {
                Content = glyph,
                ToolTip = tip,
                Width = 26,
                Height = 24,
                FontSize = 12,
                Foreground = Brushes.White,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            b.Click += delegate { if (onClick != null) onClick(); };
            return b;
        }

        public void ApplyGeometrySettings()
        {
            double w = _isExpanded ? Math.Max(420, Math.Min(780, _settings.NotchWidth)) : 265;
            double h = _isExpanded ? Math.Max(155, Math.Min(330, _settings.NotchHeight)) : 32;
            _shell.Width = w;
            _shell.Height = h;

            double r = Math.Max(10, Math.Min(36, _settings.NotchCornerRadius));
            _shell.CornerRadius = _settings.NotchTopOffset <= 2
                ? new CornerRadius(0, 0, r, r)
                : new CornerRadius(r);

            WF.Screen[] screens = WF.Screen.AllScreens;
            WF.Screen target = WF.Screen.PrimaryScreen;
            if (screens != null && screens.Length > 0)
            {
                int idx = Math.Max(0, Math.Min(screens.Length - 1, _settings.NotchDisplayIndex));
                target = screens[idx];
            }

            // Convert screen pixels to WPF DIPs cleanly
            double dpiScaleX = 1.0;
            try
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    dpiScaleX = src.CompositionTarget.TransformToDevice.M11;
                }
            }
            catch { }
            if (dpiScaleX <= 0.1) dpiScaleX = 1.0;

            double scrLeft = target.Bounds.Left / dpiScaleX;
            double scrTop = target.Bounds.Top / dpiScaleX;
            double scrWidth = target.Bounds.Width / dpiScaleX;

            Left = scrLeft + (scrWidth - w) * 0.5;
            Top = scrTop + Math.Max(0, Math.Min(28, _settings.NotchTopOffset));
        }

        public void Expand()
        {
            if (_isExpanded) return;
            _isExpanded = true;
            _compactPanel.Visibility = Visibility.Collapsed;
            _expandedPanel.Visibility = Visibility.Visible;
            ApplyGeometrySettings();
            _shell.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.82, 1.0, TimeSpan.FromMilliseconds(160)));
        }

        public void Collapse()
        {
            if (!_isExpanded) return;
            StopMirrorCamera();
            _isExpanded = false;
            _expandedPanel.Visibility = Visibility.Collapsed;
            _compactPanel.Visibility = Visibility.Visible;
            ApplyGeometrySettings();
        }

        public void ToggleExpand()
        {
            if (_isExpanded) Collapse();
            else Expand();
        }

        public void SyncLockWidgetVisibility()
        {
            if (_settings.LockWidgetEnabled)
            {
                if (_lockWidget == null)
                {
                    _lockWidget = new LockScreenWidgetWindow(_audio, _focusMainApp);
                    _lockWidget.SetWeatherSummary(_weatherSummary);
                    _lockWidget.Closed += delegate { _lockWidget = null; };
                }
                _lockWidget.Show();
                _lockWidget.RefreshTrack();
            }
            else if (_lockWidget != null)
            {
                _lockWidget.Close();
                _lockWidget = null;
            }
        }

        public void AddNotification(string title, string body, string icon)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _notifications.Insert(0, new NotchNotificationItem
                {
                    Title = title,
                    Body = body,
                    Icon = string.IsNullOrEmpty(icon) ? "🔔" : icon,
                    TimeLabel = DateTime.Now.ToString("HH:mm")
                });
                if (_notifications.Count > 24) _notifications.RemoveAt(_notifications.Count - 1);
                if (_isExpanded && _activeTab == 7) RenderActiveTab();
            }));
        }

        public void RefreshAudioState()
        {
            if (_audio == null) return;
            TrackItem t = _audio.CurrentTrack;
            string title = (t != null && !string.IsNullOrEmpty(t.Title)) ? t.Title : "Arctic hood";
            string artist = (t != null && !string.IsNullOrEmpty(t.Artist)) ? t.Artist : "Ready to play";
            string artUrl = t != null ? t.ArtworkUrl : null;
            string artKey = t != null ? (t.Id ?? t.Title) : "none";

            _miniTitle.Text = title;
            _miniWaveDot.Background = new SolidColorBrush(_audio.IsPlaying ? Color.FromRgb(30, 215, 96) : Color.FromRgb(120, 130, 150));
            AlbumArtFactory.BindArt(_miniArt, artKey, artUrl);

            if (_homeTitle != null)
            {
                _homeTitle.Text = title;
                _homeArtist.Text = artist;
                AlbumArtFactory.BindArt(_homeArt, artKey, artUrl);
                if (_homePlayBtn != null) _homePlayBtn.Content = _audio.IsPlaying ? "❚❚" : "▶";
            }
            if (_lockWidget != null) _lockWidget.RefreshTrack();
        }

        public void RefreshProgress(TimeSpan pos, TimeSpan dur, List<SyncedLyricLine> syncedLyrics)
        {
            if (_homeElapsed != null && _homeTotal != null && _homeSeekFill != null && _homeSeekTrack != null)
            {
                _homeElapsed.Text = FormatClock(pos);
                _homeTotal.Text = FormatClock(dur);
                double ratio = dur.TotalSeconds > 0.5 ? Math.Max(0, Math.Min(1.0, pos.TotalSeconds / dur.TotalSeconds)) : 0;
                double trackW = _homeSeekTrack.ActualWidth > 10 ? _homeSeekTrack.ActualWidth : 180;
                _homeSeekFill.Width = trackW * ratio;
            }
            if (_settings.NotchExtLyricsTicker && syncedLyrics != null && syncedLyrics.Count > 0 && _audio != null && _audio.IsPlaying)
            {
                int idx = LyricsParser.ActiveLine(syncedLyrics, pos);
                if (idx >= 0 && idx < syncedLyrics.Count)
                {
                    string txt = syncedLyrics[idx].Text;
                    if (_homeTickerText != null) _homeTickerText.Text = "♪ " + txt;
                    if (!_isExpanded) _miniTitle.Text = txt;
                }
            }
        }

        private static string FormatClock(TimeSpan t)
        {
            if (t.TotalSeconds < 0) t = TimeSpan.Zero;
            return ((int)t.TotalMinutes) + ":" + t.Seconds.ToString("00");
        }

        private void RefreshSystemTelemetry()
        {
            try
            {
                WF.PowerStatus ps = WF.SystemInformation.PowerStatus;
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                if (pct < 0 || pct > 100) pct = 100;
                bool charging = ps.PowerLineStatus == WF.PowerLineStatus.Online;
                string pctStr = pct + "%";
                _miniBattery.Text = pctStr;
                _topBatteryText.Text = pctStr;
                Color c = charging ? Color.FromRgb(48, 209, 88) : (pct <= 20 ? Color.FromRgb(255, 69, 58) : Color.FromRgb(120, 130, 145));
                _miniBatteryBadge.Background = new SolidColorBrush(c);
                _topChargePill.Background = new SolidColorBrush(c);
            }
            catch { }
        }

        private void SelectTab(int tab)
        {
            if (_activeTab == 3 && tab != 3) StopMirrorCamera();
            _activeTab = tab;
            foreach (object obj in _tabBar.Children)
            {
                Button b = obj as Button;
                if (b != null && b.Tag is int)
                {
                    bool sel = ((int)b.Tag) == tab;
                    b.Background = sel ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)) : Brushes.Transparent;
                }
            }
            RenderActiveTab();
        }

        private void RenderActiveTab()
        {
            _contentHost.Children.Clear();
            switch (_activeTab)
            {
                case 0: RenderHomeSplitTab(); break;
                case 1: RenderShelfTab(); break;
                case 2: RenderRemindersTab(); break;
                case 3: RenderMirrorTab(); break;
                case 4: RenderWeatherTab(); break;
                case 5: RenderHudAndBluetoothTab(); break;
                case 6: RenderExtensionsTab(); break;
                case 7: RenderNotificationsTab(); break;
                case 8: RenderCustomizeTab(); break;
            }
        }

        // TAB 0: Exact Screenshot Split View (Left Playback Live Activity + Right Calendar Week Strip)
        private void RenderHomeSplitTab()
        {
            int layout = _settings.NotchLayoutMode;
            Grid split = new Grid();

            if (layout == 1)
            {
                split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                UIElement media = BuildPlaybackLivePanel();
                Grid.SetColumn(media, 0);
                split.Children.Add(media);
                _contentHost.Children.Add(split);
                return;
            }

            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.18, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            UIElement leftMedia = BuildPlaybackLivePanel();
            Grid.SetColumn(leftMedia, 0);
            split.Children.Add(leftMedia);

            UIElement rightCal = BuildCalendarSplitPanel();
            Grid.SetColumn(rightCal, 2);
            split.Children.Add(rightCal);

            _contentHost.Children.Add(split);
        }

        private UIElement BuildPlaybackLivePanel()
        {
            Grid card = new Grid { VerticalAlignment = VerticalAlignment.Center };
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Album Art + Spotify-style green badge bottom-right (matches screenshot)
            Grid artHost = new Grid { Width = 84, Height = 84, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand };
            artHost.MouseLeftButtonUp += delegate { if (_focusMainApp != null) _focusMainApp(); };
            Border artClip = new Border { Width = 84, Height = 84, CornerRadius = new CornerRadius(14), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(22, 26, 38)) };
            _homeArt = new Image { Stretch = Stretch.UniformToFill };
            artClip.Child = _homeArt;
            artHost.Children.Add(artClip);

            Border badge = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(99),
                Background = new SolidColorBrush(Color.FromRgb(30, 215, 96)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -4, -4),
                Child = new TextBlock { Text = "♫", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            artHost.Children.Add(badge);
            Grid.SetColumn(artHost, 0);
            card.Children.Add(artHost);

            // Right Info + Progress + Transport
            StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _homeTitle = new TextBlock
            {
                Text = "Green Light",
                FontSize = 14.5, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 240, 220)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _homeArtist = new TextBlock
            {
                Text = "Lorde",
                FontSize = 12, FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(235, 175, 165)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 4)
            };
            _homeTickerText = new TextBlock
            {
                Text = _settings.NotchExtLyricsTicker ? "♪ Waiting for synced lyrics..." : "",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromArgb(195, 220, 232, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Visibility = _settings.NotchExtLyricsTicker ? Visibility.Visible : Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 4)
            };
            info.Children.Add(_homeTitle);
            info.Children.Add(_homeArtist);
            info.Children.Add(_homeTickerText);

            _homeSeekTrack = new Border
            {
                Height = 5, CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 4, 0, 3)
            };
            _homeSeekFill = new Border
            {
                Height = 5, Width = 0, CornerRadius = new CornerRadius(3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Color.FromRgb(255, 240, 220))
            };
            _homeSeekTrack.Child = _homeSeekFill;
            _homeSeekTrack.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_audio != null && _audio.CurrentDuration.TotalSeconds > 1)
                {
                    double p = Math.Max(0, Math.Min(1, e.GetPosition(_homeSeekTrack).X / Math.Max(1, _homeSeekTrack.ActualWidth)));
                    _audio.Seek(TimeSpan.FromSeconds(_audio.CurrentDuration.TotalSeconds * p));
                }
            };
            info.Children.Add(_homeSeekTrack);

            Grid timeRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            _homeElapsed = new TextBlock { Text = "0:00", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(235, 198, 170)), HorizontalAlignment = HorizontalAlignment.Left };
            _homeTotal = new TextBlock { Text = "0:00", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(235, 198, 170)), HorizontalAlignment = HorizontalAlignment.Right };
            timeRow.Children.Add(_homeElapsed);
            timeRow.Children.Add(_homeTotal);
            info.Children.Add(timeRow);

            StackPanel transport = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            Button prevBtn = MakeMiniIconBtn("⏮", "Previous", delegate { if (_audio != null) _audio.Previous(); });
            prevBtn.FontSize = 15; prevBtn.Width = 34; prevBtn.Height = 28;
            _homePlayBtn = MakeMiniIconBtn("▶", "Play / Pause", delegate { if (_audio != null) _audio.TogglePlay(); });
            _homePlayBtn.FontSize = 16; _homePlayBtn.Width = 38; _homePlayBtn.Height = 30;
            Button nextBtn = MakeMiniIconBtn("⏭", "Next", delegate { if (_audio != null) _audio.Next(); });
            nextBtn.FontSize = 15; nextBtn.Width = 34; nextBtn.Height = 28;
            transport.Children.Add(prevBtn);
            transport.Children.Add(_homePlayBtn);
            transport.Children.Add(nextBtn);
            info.Children.Add(transport);

            Grid.SetColumn(info, 2);
            card.Children.Add(info);
            RefreshAudioState();
            return card;
        }

        private UIElement BuildCalendarSplitPanel()
        {
            StackPanel cal = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            // Top row: Month Year left + Week strip right (exact layout from screenshot)
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel monthStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _calMonthLabel = new TextBlock { Text = _selectedDate.ToString("MMM"), FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            _calYearLabel = new TextBlock { Text = _selectedDate.ToString("yyyy"), FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(145, 152, 168)) };
            monthStack.Children.Add(_calMonthLabel);
            monthStack.Children.Add(_calYearLabel);
            Grid.SetColumn(monthStack, 0);
            header.Children.Add(monthStack);

            _calDaysRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(_calDaysRow, 2);
            header.Children.Add(_calDaysRow);
            cal.Children.Add(header);

            _calEventsStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
            cal.Children.Add(_calEventsStack);

            // Compact add-event row
            Grid addRow = new Grid();
            addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _calInputBox = new TextBox
            {
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 10.5
            };
            _calInputBox.ToolTip = "Add calendar event for selected day & press Enter";
            _calInputBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) AddCalendarEventFromBox();
            };
            Button addBtn = MakeMiniIconBtn("+", "Add event", delegate { AddCalendarEventFromBox(); });
            addBtn.Width = 24; addBtn.Height = 22;
            addBtn.Background = new SolidColorBrush(Color.FromRgb(121, 11, 19));
            Grid.SetColumn(_calInputBox, 0);
            Grid.SetColumn(addBtn, 1);
            addRow.Children.Add(_calInputBox);
            addRow.Children.Add(addBtn);
            cal.Children.Add(addRow);

            RefreshCalendarUi();
            return cal;
        }

        private void RefreshCalendarUi()
        {
            if (_calDaysRow == null || _calEventsStack == null) return;
            _calMonthLabel.Text = _selectedDate.ToString("MMM");
            _calYearLabel.Text = _selectedDate.ToString("yyyy");
            _calDaysRow.Children.Clear();

            DateTime start = DateTime.Today.AddDays(-2);
            for (int d = 0; d < 6; d++)
            {
                DateTime day = start.AddDays(d);
                bool sel = day.Date == _selectedDate.Date;
                bool isToday = day.Date == DateTime.Today;
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(5, 3, 5, 3),
                    Margin = new Thickness(2, 0, 2, 0),
                    Background = sel ? new SolidColorBrush(Color.FromRgb(121, 11, 19)) : Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                StackPanel ds = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                ds.Children.Add(new TextBlock
                {
                    Text = day.ToString("ddd"),
                    FontSize = 9.5,
                    Foreground = sel ? new SolidColorBrush(Color.FromRgb(255, 240, 220)) : new SolidColorBrush(Color.FromRgb(185, 155, 145)),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                ds.Children.Add(new TextBlock
                {
                    Text = day.Day.ToString(),
                    FontSize = 12.5,
                    FontWeight = (sel || isToday) ? FontWeights.Bold : FontWeights.Medium,
                    Foreground = sel ? new SolidColorBrush(Color.FromRgb(255, 240, 220)) : (isToday ? new SolidColorBrush(Color.FromRgb(235, 110, 120)) : new SolidColorBrush(Color.FromRgb(225, 205, 190))),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                pill.Child = ds;
                DateTime captured = day;
                pill.MouseLeftButtonUp += delegate
                {
                    _selectedDate = captured;
                    RefreshCalendarUi();
                };
                _calDaysRow.Children.Add(pill);
            }

            _calEventsStack.Children.Clear();
            string key = _selectedDate.ToString("yyyy-MM-dd");
            List<NotchCalendarEvent> dayEv = new List<NotchCalendarEvent>();
            foreach (NotchCalendarEvent ev in _events)
            {
                if (ev.DateKey == key) dayEv.Add(ev);
            }

            if (dayEv.Count == 0)
            {
                _calEventsStack.Children.Add(new TextBlock { Text = "📅 No events today", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
                _calEventsStack.Children.Add(new TextBlock { Text = "Enjoy your free time!", FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(145, 152, 168)), HorizontalAlignment = HorizontalAlignment.Center });
            }
            else
            {
                int cap = Math.Min(3, dayEv.Count);
                for (int i = 0; i < cap; i++)
                {
                    NotchCalendarEvent ev = dayEv[i];
                    StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                    row.Children.Add(new TextBlock { Text = ev.Time + "  " + ev.Title, FontSize = 10.5, Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0) });
                    Button del = MakeMiniIconBtn("✕", "Delete event", delegate
                    {
                        _events.Remove(ev);
                        SavePersistedData();
                        RefreshCalendarUi();
                    });
                    del.Width = 16; del.Height = 16; del.FontSize = 9;
                    row.Children.Add(del);
                    _calEventsStack.Children.Add(row);
                }
            }
        }

        private void AddCalendarEventFromBox()
        {
            if (_calInputBox == null) return;
            string txt = (_calInputBox.Text ?? "").Trim();
            if (txt.Length == 0) return;
            _events.Add(new NotchCalendarEvent
            {
                Id = Guid.NewGuid().ToString("N"),
                DateKey = _selectedDate.ToString("yyyy-MM-dd"),
                Time = DateTime.Now.ToString("HH:mm"),
                Title = txt
            });
            _calInputBox.Text = "";
            SavePersistedData();
            RefreshCalendarUi();
        }

        // TAB 1: Shelf & AirDrop File Drop + Nearby Share
        private void RenderShelfTab()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border dropBanner = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8),
                Background = new SolidColorBrush(Color.FromArgb(42, 64, 160, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 80, 180, 255)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid bg = new Grid();
            bg.Children.Add(new TextBlock { Text = "📚 Shelf & AirDrop Dropzone — Drop files here to pin & share", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button nearbyBtn = MakePillBtn("📡 Nearby Share", delegate
            {
                try { Process.Start("ms-settings:nearbysharing"); } catch { }
                AddNotification("Nearby Share", "Opened Windows Nearby Share settings.", "📡");
            });
            Button clearBtn = MakePillBtn("Clear", delegate { _shelf.Clear(); SavePersistedData(); RenderActiveTab(); });
            clearBtn.Margin = new Thickness(6, 0, 0, 0);
            acts.Children.Add(nearbyBtn);
            acts.Children.Add(clearBtn);
            bg.Children.Add(acts);
            dropBanner.Child = bg;
            Grid.SetRow(dropBanner, 0);
            root.Children.Add(dropBanner);

            ScrollViewer sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            WrapPanel wrap = new WrapPanel();
            if (_shelf.Count == 0)
            {
                wrap.Children.Add(new TextBlock { Text = "Drag any audio, lyric, document, or image file onto the notch to stage it for quick open/share.", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(165, 175, 195)), Margin = new Thickness(4, 12, 4, 0) });
            }
            else
            {
                foreach (NotchShelfItem item in _shelf)
                {
                    NotchShelfItem captured = item;
                    Border chip = new Border
                    {
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 6, 6),
                        Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                        Cursor = Cursors.Hand
                    };
                    StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
                    row.Children.Add(new TextBlock { Text = "📄 " + captured.Name, FontSize = 11, Foreground = Brushes.White, MaxWidth = 170, TextTrimming = TextTrimming.CharacterEllipsis });
                    Button shareCopy = MakeMiniIconBtn("📋", "Copy File Path", delegate
                    {
                        try { Clipboard.SetText(captured.FullPath); AddNotification("Shelf Copied", captured.Name + " path copied.", "📋"); } catch { }
                    });
                    shareCopy.Margin = new Thickness(6, 0, 0, 0);
                    row.Children.Add(shareCopy);
                    chip.Child = row;
                    chip.MouseLeftButtonUp += delegate
                    {
                        try { if (File.Exists(captured.FullPath)) Process.Start(captured.FullPath); } catch { }
                    };
                    wrap.Children.Add(chip);
                }
            }
            sc.Content = wrap;
            Grid.SetRow(sc, 1);
            root.Children.Add(sc);
            _contentHost.Children.Add(root);
        }

        private void AddFilesToShelf(string[] files)
        {
            foreach (string f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                try
                {
                    FileInfo fi = new FileInfo(f);
                    _shelf.Insert(0, new NotchShelfItem { Name = fi.Name, FullPath = f, SizeBytes = fi.Exists ? fi.Length : 0 });
                }
                catch { }
            }
            while (_shelf.Count > 24) _shelf.RemoveAt(_shelf.Count - 1);
            SavePersistedData();
            AddNotification("Shelf Updated", files.Length + " file(s) staged on Notch Shelf.", "📚");
            if (_activeTab == 1) RenderActiveTab();
        }

        // TAB 2: Reminders Integration
        private void RenderRemindersTab()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid addBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            addBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBox box = new TextBox
            {
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5
            };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(box.Text))
                {
                    _reminders.Insert(0, new NotchReminderItem { Id = Guid.NewGuid().ToString("N"), Text = box.Text.Trim(), Done = false });
                    SavePersistedData();
                    RenderActiveTab();
                }
            };
            Button add = MakePillBtn("+ Add Reminder", delegate
            {
                if (!string.IsNullOrWhiteSpace(box.Text))
                {
                    _reminders.Insert(0, new NotchReminderItem { Id = Guid.NewGuid().ToString("N"), Text = box.Text.Trim(), Done = false });
                    SavePersistedData();
                    RenderActiveTab();
                }
            });
            add.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(box, 0); Grid.SetColumn(add, 1);
            addBar.Children.Add(box); addBar.Children.Add(add);
            Grid.SetRow(addBar, 0);
            root.Children.Add(addBar);

            ScrollViewer sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel list = new StackPanel();
            if (_reminders.Count == 0)
            {
                list.Children.Add(new TextBlock { Text = "☑️ No reminders yet. Type above and hit Enter.", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(165, 175, 195)), Margin = new Thickness(4, 10, 4, 0) });
            }
            foreach (NotchReminderItem r in _reminders)
            {
                NotchReminderItem item = r;
                Grid row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                CheckBox cb = new CheckBox
                {
                    Content = item.Text,
                    IsChecked = item.Done,
                    Foreground = item.Done ? new SolidColorBrush(Color.FromRgb(135, 145, 165)) : Brushes.White,
                    FontSize = 11.5
                };
                cb.Checked += delegate { item.Done = true; SavePersistedData(); RenderActiveTab(); };
                cb.Unchecked += delegate { item.Done = false; SavePersistedData(); RenderActiveTab(); };
                Button del = MakeMiniIconBtn("✕", "Remove", delegate { _reminders.Remove(item); SavePersistedData(); RenderActiveTab(); });
                del.HorizontalAlignment = HorizontalAlignment.Right;
                row.Children.Add(cb);
                row.Children.Add(del);
                list.Children.Add(row);
            }
            sc.Content = list;
            Grid.SetRow(sc, 1);
            root.Children.Add(sc);
            _contentHost.Children.Add(root);
        }

        // TAB 3: Camera Mirror (WPF WriteableBitmap backed — zero HwndHost glitch)
        private void RenderMirrorTab()
        {
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border camFrame = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromRgb(16, 18, 28)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };
            _mirrorImg = new Image
            {
                Stretch = Stretch.UniformToFill,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(_mirrorFlip ? -1 : 1, 1)
            };
            camFrame.Child = _mirrorImg;
            Grid.SetColumn(camFrame, 0);
            root.Children.Add(camFrame);

            StackPanel ctrl = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            ctrl.Children.Add(new TextBlock { Text = "📷 Notch Mirror", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            _mirrorStatus = new TextBlock
            {
                Text = _mirrorActive ? "Live Mirror Active" : "Click Start to preview camera",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(160, 178, 210)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 10)
            };
            ctrl.Children.Add(_mirrorStatus);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal };
            Button toggleCam = MakePillBtn(_mirrorActive ? "Stop Camera" : "Start Mirror", delegate
            {
                if (_mirrorActive) StopMirrorCamera();
                else StartMirrorCamera();
                RenderActiveTab();
            });
            Button flipBtn = MakePillBtn("⇄ Flip", delegate
            {
                _mirrorFlip = !_mirrorFlip;
                if (_mirrorImg != null) _mirrorImg.RenderTransform = new ScaleTransform(_mirrorFlip ? -1 : 1, 1);
            });
            flipBtn.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(toggleCam);
            btns.Children.Add(flipBtn);
            ctrl.Children.Add(btns);

            Grid.SetColumn(ctrl, 2);
            root.Children.Add(ctrl);
            _contentHost.Children.Add(root);
        }

        private void StartMirrorCamera()
        {
            if (_mirrorActive) return;
            try
            {
                _capHwnd = CapCreateCaptureWindow("SonoraMirrorCap", 0, 0, 0, 320, 240, IntPtr.Zero, 0);
                if (_capHwnd == IntPtr.Zero)
                {
                    if (_mirrorStatus != null) _mirrorStatus.Text = "No webcam driver detected.";
                    return;
                }
                IntPtr res = SendMessage(_capHwnd, WM_CAP_DRIVER_CONNECT, IntPtr.Zero, IntPtr.Zero);
                if (res == IntPtr.Zero)
                {
                    DestroyWindow(_capHwnd);
                    _capHwnd = IntPtr.Zero;
                    if (_mirrorStatus != null) _mirrorStatus.Text = "Webcam unavailable or in use by another app.";
                    return;
                }

                // Request 320x240 RGB24 format cleanly
                try
                {
                    int hdrSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                    IntPtr ptr = Marshal.AllocHGlobal(hdrSize);
                    try
                    {
                        BITMAPINFOHEADER bih = new BITMAPINFOHEADER
                        {
                            biSize = (uint)hdrSize,
                            biWidth = 320,
                            biHeight = 240,
                            biPlanes = 1,
                            biBitCount = 24,
                            biCompression = 0, // BI_RGB
                            biSizeImage = 320 * 240 * 3
                        };
                        Marshal.StructureToPtr(bih, ptr, false);
                        SendMessage(_capHwnd, WM_CAP_SET_VIDEOFORMAT, new IntPtr(hdrSize), ptr);
                        SendMessage(_capHwnd, WM_CAP_GET_VIDEOFORMAT, new IntPtr(hdrSize), ptr);
                        BITMAPINFOHEADER actual = (BITMAPINFOHEADER)Marshal.PtrToStructure(ptr, typeof(BITMAPINFOHEADER));
                        if (actual.biWidth > 0 && Math.Abs(actual.biHeight) > 0)
                        {
                            _camW = actual.biWidth;
                            _camH = Math.Abs(actual.biHeight);
                        }
                    }
                    finally { Marshal.FreeHGlobal(ptr); }
                }
                catch { }

                _capCallbackKeepAlive = OnCameraFrame;
                SendMessage(_capHwnd, WM_CAP_SET_CALLBACK_FRAME, IntPtr.Zero, _capCallbackKeepAlive);
                SendMessage(_capHwnd, WM_CAP_SET_PREVIEWRATE, new IntPtr(42), IntPtr.Zero);
                SendMessage(_capHwnd, WM_CAP_SET_PREVIEW, new IntPtr(1), IntPtr.Zero);
                _mirrorActive = true;
            }
            catch (Exception ex)
            {
                if (_mirrorStatus != null) _mirrorStatus.Text = "Mirror error: " + ex.Message;
                StopMirrorCamera();
            }
        }

        private IntPtr OnCameraFrame(IntPtr hWnd, IntPtr lpVHdr)
        {
            if (!_mirrorActive || lpVHdr == IntPtr.Zero) return IntPtr.Zero;
            try
            {
                VIDEOHDR hdr = (VIDEOHDR)Marshal.PtrToStructure(lpVHdr, typeof(VIDEOHDR));
                if (hdr.lpData == IntPtr.Zero || hdr.dwBytesUsed < 100) return IntPtr.Zero;
                int expected24 = _camW * _camH * 3;
                if ((int)hdr.dwBytesUsed >= expected24)
                {
                    byte[] raw = new byte[expected24];
                    Marshal.Copy(hdr.lpData, raw, 0, expected24);
                    // Flip vertically (DIB bottom-up -> top-down) off UI thread before WritePixels
                    int stride = _camW * 3;
                    byte[] topDown = new byte[expected24];
                    for (int row = 0; row < _camH; row++)
                    {
                        Buffer.BlockCopy(raw, (_camH - 1 - row) * stride, topDown, row * stride, stride);
                    }
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!_mirrorActive || _mirrorImg == null) return;
                        if (_mirrorBitmap == null || _mirrorBitmap.PixelWidth != _camW || _mirrorBitmap.PixelHeight != _camH)
                        {
                            _mirrorBitmap = new WriteableBitmap(_camW, _camH, 96, 96, PixelFormats.Bgr24, null);
                            _mirrorImg.Source = _mirrorBitmap;
                        }
                        _mirrorBitmap.WritePixels(new Int32Rect(0, 0, _camW, _camH), topDown, stride, 0);
                    }));
                }
            }
            catch { }
            return IntPtr.Zero;
        }

        private void StopMirrorCamera()
        {
            _mirrorActive = false;
            if (_capHwnd != IntPtr.Zero)
            {
                try
                {
                    SendMessage(_capHwnd, WM_CAP_SET_CALLBACK_FRAME, IntPtr.Zero, (FrameCallbackDelegate)null);
                    SendMessage(_capHwnd, WM_CAP_SET_PREVIEW, IntPtr.Zero, IntPtr.Zero);
                    SendMessage(_capHwnd, WM_CAP_DRIVER_DISCONNECT, IntPtr.Zero, IntPtr.Zero);
                    DestroyWindow(_capHwnd);
                }
                catch { }
                _capHwnd = IntPtr.Zero;
                _capCallbackKeepAlive = null;
            }
        }

        // TAB 4: Live Weather Integration (Open-Meteo + Auto Sync Lyrics Style)
        private void RenderWeatherTab()
        {
            StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = _weatherSummary, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            sp.Children.Add(new TextBlock { Text = _weatherDetail, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(170, 190, 220)), Margin = new Thickness(0, 4, 0, 10) });

            Grid cityBar = new Grid();
            cityBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cityBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cityBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox cityBox = new TextBox
            {
                Text = _settings.NotchWeatherCity ?? "New Delhi",
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5
            };
            Button fetchBtn = MakePillBtn("Refresh Weather", delegate
            {
                _settings.NotchWeatherCity = string.IsNullOrWhiteSpace(cityBox.Text) ? "New Delhi" : cityBox.Text.Trim();
                _settings.Save();
                Task.Run(delegate { RefreshWeatherAsync(); });
            });
            fetchBtn.Margin = new Thickness(8, 0, 0, 0);

            Button applyLyricsBtn = MakePillBtn("Sync Weather Lyrics", delegate
            {
                if (_suggestedWeatherStyle >= 0 && _onSelectWeatherLyricsStyle != null)
                {
                    _onSelectWeatherLyricsStyle(_suggestedWeatherStyle);
                    AddNotification("Weather Lyrics Synced", "Applied matching Ambient Weather stage.", "⛅");
                }
            });
            applyLyricsBtn.Margin = new Thickness(8, 0, 0, 0);

            Grid.SetColumn(cityBox, 0);
            Grid.SetColumn(fetchBtn, 1);
            Grid.SetColumn(applyLyricsBtn, 2);
            cityBar.Children.Add(cityBox);
            cityBar.Children.Add(fetchBtn);
            cityBar.Children.Add(applyLyricsBtn);
            sp.Children.Add(cityBar);

            _contentHost.Children.Add(sp);
        }

        private async Task RefreshWeatherAsync()
        {
            try
            {
                string city = string.IsNullOrEmpty(_settings.NotchWeatherCity) || string.Equals(_settings.NotchWeatherCity, "Auto", StringComparison.OrdinalIgnoreCase)
                    ? "New Delhi" : _settings.NotchWeatherCity;
                string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?count=1&format=json&name=" + Uri.EscapeDataString(city);
                string geoJson;
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    geoJson = await wc.DownloadStringTaskAsync(geoUrl);
                }
                JavaScriptSerializer js = new JavaScriptSerializer();
                Dictionary<string, object> gRoot = js.Deserialize<Dictionary<string, object>>(geoJson);
                System.Collections.ArrayList results = gRoot != null && gRoot.ContainsKey("results") ? gRoot["results"] as System.Collections.ArrayList : null;
                if (results == null || results.Count == 0) return;

                Dictionary<string, object> loc = results[0] as Dictionary<string, object>;
                double lat = Convert.ToDouble(loc["latitude"]);
                double lon = Convert.ToDouble(loc["longitude"]);
                string name = loc.ContainsKey("name") ? Convert.ToString(loc["name"]) : city;

                string wUrl = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,relative_humidity_2m,weather_code,wind_speed_10m", lat, lon);
                string wJson;
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    wJson = await wc.DownloadStringTaskAsync(wUrl);
                }
                Dictionary<string, object> wRoot = js.Deserialize<Dictionary<string, object>>(wJson);
                Dictionary<string, object> cur = wRoot != null && wRoot.ContainsKey("current") ? wRoot["current"] as Dictionary<string, object> : null;
                if (cur == null) return;

                double temp = Convert.ToDouble(cur["temperature_2m"]);
                int code = Convert.ToInt32(cur["weather_code"]);
                double wind = cur.ContainsKey("wind_speed_10m") ? Convert.ToDouble(cur["wind_speed_10m"]) : 0;
                int hum = cur.ContainsKey("relative_humidity_2m") ? Convert.ToInt32(cur["relative_humidity_2m"]) : 0;

                string icon = "☀️";
                string cond = "Clear";
                int weatherStyle = 12; // Golden Sunset
                if (code >= 95) { icon = "⛈️"; cond = "Thunderstorm"; weatherStyle = 11; }
                else if ((code >= 71 && code <= 77) || code == 85 || code == 86) { icon = "❄️"; cond = "Snow"; weatherStyle = 7; }
                else if (code >= 51) { icon = "🌧️"; cond = "Rain"; weatherStyle = 3; }
                else if (code >= 45) { icon = "🌫️"; cond = "Fog"; weatherStyle = 22; }
                else if (code >= 1 && code <= 3) { icon = "⛅"; cond = "Cloudy"; weatherStyle = 22; }

                string summary = icon + " " + Math.Round(temp) + "°C " + cond;
                string detail = name + " · Humidity " + hum + "% · Wind " + Math.Round(wind) + " km/h";

                await Dispatcher.BeginInvoke(new Action(delegate
                {
                    _weatherSummary = summary;
                    _weatherDetail = detail;
                    _suggestedWeatherStyle = weatherStyle;
                    _miniWeather.Text = icon + " " + Math.Round(temp) + "°";
                    if (_lockWidget != null) _lockWidget.SetWeatherSummary(_miniWeather.Text);
                    if (_settings.NotchExtAutoWeatherLyrics && _onSelectWeatherLyricsStyle != null)
                    {
                        _onSelectWeatherLyricsStyle(weatherStyle);
                    }
                    if (_isExpanded && _activeTab == 4) RenderActiveTab();
                }));
            }
            catch { }
        }

        // TAB 5: System HUD (Volume / WMI Brightness / Backlight Dim) + Bluetooth Live Activity
        private void RenderHudAndBluetoothTab()
        {
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: HUD Sliders (Volume, Brightness, Keyboard/Screen Backlight Dim)
            StackPanel huds = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            huds.Children.Add(new TextBlock { Text = "🎚️ System HUD Replacements", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 6) });

            huds.Children.Add(MakeHudSlider("🔊 Volume", 0, 100, _audio != null ? _audio.Volume * 100 : 80, delegate(double v)
            {
                if (_audio != null) _audio.SetVolume(v / 100.0);
            }));

            huds.Children.Add(MakeHudSlider("💡 Display Brightness", 10, 100, _wmiBrightness, delegate(double v)
            {
                _wmiBrightness = v;
                SetWmiBrightness((byte)Math.Round(v));
            }));

            huds.Children.Add(MakeHudSlider("⌨️ Backlight Dim", 15, 100, _softwareBacklight, delegate(double v)
            {
                _softwareBacklight = v;
                if (_dimOverlay == null && v < 99) _dimOverlay = new BacklightDimOverlayWindow();
                if (_dimOverlay != null) _dimOverlay.SetBacklightLevel(v);
            }));
            Grid.SetColumn(huds, 0);
            root.Children.Add(huds);

            // Right: Bluetooth Live Activity
            StackPanel btPanel = new StackPanel();
            Grid btHdr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            btHdr.Children.Add(new TextBlock { Text = "🎧 Bluetooth Activity", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            Button btSys = MakePillBtn("Manage", delegate { try { Process.Start("ms-settings:bluetooth"); } catch { } });
            btSys.HorizontalAlignment = HorizontalAlignment.Right;
            btHdr.Children.Add(btSys);
            btPanel.Children.Add(btHdr);

            ScrollViewer sc = new ScrollViewer { MaxHeight = 98, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel devList = new StackPanel();
            if (_btDevices.Count == 0)
            {
                devList.Children.Add(new TextBlock { Text = "Scanning Windows Bluetooth devices...", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(165, 178, 200)) });
                Task.Run(delegate { ScanBluetoothDevicesAsync(); });
            }
            else
            {
                foreach (NotchBluetoothDevice d in _btDevices)
                {
                    StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                    row.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(d.Connected ? Color.FromRgb(48, 209, 88) : Color.FromRgb(120, 130, 145)), Margin = new Thickness(0, 0, 6, 0) });
                    row.Children.Add(new TextBlock { Text = d.Name + " (" + d.Status + ")", FontSize = 10.5, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 190 });
                    devList.Children.Add(row);
                }
            }
            sc.Content = devList;
            btPanel.Children.Add(sc);
            Grid.SetColumn(btPanel, 2);
            root.Children.Add(btPanel);

            _contentHost.Children.Add(root);
        }

        private UIElement MakeHudSlider(string label, double min, double max, double val, Action<double> onChanged)
        {
            Grid row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock lbl = new TextBlock { Text = label, FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(220, 228, 245)), VerticalAlignment = VerticalAlignment.Center };
            Slider sl = new Slider { Minimum = min, Maximum = max, Value = val, VerticalAlignment = VerticalAlignment.Center };
            sl.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> e) { if (onChanged != null) onChanged(e.NewValue); };

            Grid.SetColumn(lbl, 0); Grid.SetColumn(sl, 1);
            row.Children.Add(lbl); row.Children.Add(sl);
            return row;
        }

        private static void SetWmiBrightness(byte target)
        {
            Task.Run(delegate
            {
                try
                {
                    ManagementScope scope = new ManagementScope(@"root\wmi");
                    SelectQuery query = new SelectQuery("WmiMonitorBrightnessMethods");
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                    {
                        foreach (ManagementObject obj in searcher.Get())
                        {
                            obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, target });
                        }
                    }
                }
                catch { }
            });
        }

        private async Task ScanBluetoothDevicesAsync()
        {
            List<NotchBluetoothDevice> found = new List<NotchBluetoothDevice>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, Status FROM Win32_PnPEntity WHERE PNPClass='Bluetooth'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = Convert.ToString(obj["Name"]);
                        string st = Convert.ToString(obj["Status"]) ?? "Ready";
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.IndexOf("Enumerator", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        found.Add(new NotchBluetoothDevice { Name = name, Status = st, Connected = string.Equals(st, "OK", StringComparison.OrdinalIgnoreCase) });
                        if (found.Count >= 10) break;
                    }
                }
            }
            catch { }

            if (found.Count == 0)
            {
                found.Add(new NotchBluetoothDevice { Name = "System Speakers / Headphones", Status = "Active", Connected = true });
            }

            await Dispatcher.BeginInvoke(new Action(delegate
            {
                _btDevices.Clear();
                _btDevices.AddRange(found);
                if (_isExpanded && _activeTab == 5) RenderActiveTab();
            }));
        }

        // TAB 6: Extensions System + Lock Screen Widget
        private void RenderExtensionsTab()
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "🧩 Notch Extensions & Lock Screen Widget", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });

            CheckBox extTicker = new CheckBox
            {
                Content = "♪ Live Synced Lyrics Ticker (Compact Pill & Home Panel)",
                IsChecked = _settings.NotchExtLyricsTicker,
                Foreground = Brushes.White, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 4)
            };
            extTicker.Checked += delegate { _settings.NotchExtLyricsTicker = true; _settings.Save(); RefreshAudioState(); };
            extTicker.Unchecked += delegate { _settings.NotchExtLyricsTicker = false; _settings.Save(); RefreshAudioState(); };
            sp.Children.Add(extTicker);

            CheckBox extWeather = new CheckBox
            {
                Content = "⛅ Auto-Sync Stage Weather Lyrics to Local Forecast",
                IsChecked = _settings.NotchExtAutoWeatherLyrics,
                Foreground = Brushes.White, FontSize = 11.5, Margin = new Thickness(0, 2, 0, 4)
            };
            extWeather.Checked += delegate { _settings.NotchExtAutoWeatherLyrics = true; _settings.Save(); };
            extWeather.Unchecked += delegate { _settings.NotchExtAutoWeatherLyrics = false; _settings.Save(); };
            sp.Children.Add(extWeather);

            CheckBox lockCb = new CheckBox
            {
                Content = "🔒 Enable Floating Lock Screen Companion Widget",
                IsChecked = _settings.LockWidgetEnabled,
                Foreground = new SolidColorBrush(Color.FromRgb(120, 200, 255)), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 8)
            };
            lockCb.Checked += delegate { _settings.LockWidgetEnabled = true; _settings.Save(); SyncLockWidgetVisibility(); };
            lockCb.Unchecked += delegate { _settings.LockWidgetEnabled = false; _settings.Save(); SyncLockWidgetVisibility(); };
            sp.Children.Add(lockCb);

            StackPanel pomRow = new StackPanel { Orientation = Orientation.Horizontal };
            Button pomToggle = MakePillBtn(_pomodoroRunning ? "⏸ Pause Pomodoro (" + (_pomodoroSec / 60) + "m)" : "🍅 Start 25m Focus Timer", delegate
            {
                _pomodoroRunning = !_pomodoroRunning;
                UpdatePomodoroBadge();
                RenderActiveTab();
            });
            Button pomReset = MakePillBtn("Reset", delegate
            {
                _pomodoroRunning = false;
                _pomodoroSec = 25 * 60;
                UpdatePomodoroBadge();
                RenderActiveTab();
            });
            pomReset.Margin = new Thickness(8, 0, 0, 0);
            pomRow.Children.Add(pomToggle);
            pomRow.Children.Add(pomReset);
            sp.Children.Add(pomRow);

            _contentHost.Children.Add(sp);
        }

        private void UpdatePomodoroBadge()
        {
            if (_pomodoroRunning || _pomodoroSec != 25 * 60)
            {
                _topPomodoroBadge.Text = "🍅 " + (_pomodoroSec / 60).ToString("00") + ":" + (_pomodoroSec % 60).ToString("00");
                _topPomodoroBadge.Visibility = Visibility.Visible;
            }
            else
            {
                _topPomodoroBadge.Visibility = Visibility.Collapsed;
            }
        }

        // TAB 7: Notifications Center
        private void RenderNotificationsTab()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            hdr.Children.Add(new TextBlock { Text = "🔔 Live Notifications", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            Button clr = MakePillBtn("Clear All", delegate { _notifications.Clear(); RenderActiveTab(); });
            clr.HorizontalAlignment = HorizontalAlignment.Right;
            hdr.Children.Add(clr);
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            ScrollViewer sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel list = new StackPanel();
            foreach (NotchNotificationItem n in _notifications)
            {
                Border row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 2, 0, 2), Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)) };
                Grid rg = new Grid();
                rg.Children.Add(new TextBlock { Text = n.Icon + " " + n.Title + " — " + n.Body, FontSize = 10.8, Foreground = Brushes.White, MaxWidth = 370, TextTrimming = TextTrimming.CharacterEllipsis });
                rg.Children.Add(new TextBlock { Text = n.TimeLabel, FontSize = 9.5, Foreground = new SolidColorBrush(Color.FromRgb(145, 155, 175)), HorizontalAlignment = HorizontalAlignment.Right });
                row.Child = rg;
                list.Children.Add(row);
            }
            sc.Content = list;
            Grid.SetRow(sc, 1);
            root.Children.Add(sc);
            _contentHost.Children.Add(root);
        }

        // TAB 8: Sizing, Display Selection, Layout & Gesture Customization
        private void RenderCustomizeTab()
        {
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel();
            left.Children.Add(new TextBlock { Text = "🖥️ Sizing & Multi-Display", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 4) });
            left.Children.Add(MakeHudSlider("Width", 420, 760, _settings.NotchWidth, delegate(double v) { _settings.NotchWidth = v; _settings.Save(); ApplyGeometrySettings(); }));
            left.Children.Add(MakeHudSlider("Height", 160, 320, _settings.NotchHeight, delegate(double v) { _settings.NotchHeight = v; _settings.Save(); ApplyGeometrySettings(); }));
            left.Children.Add(MakeHudSlider("Corner Radius", 10, 34, _settings.NotchCornerRadius, delegate(double v) { _settings.NotchCornerRadius = v; _settings.Save(); ApplyGeometrySettings(); }));
            left.Children.Add(MakeHudSlider("Top Offset", 0, 24, _settings.NotchTopOffset, delegate(double v) { _settings.NotchTopOffset = v; _settings.Save(); ApplyGeometrySettings(); }));

            int scrCount = WF.Screen.AllScreens != null ? WF.Screen.AllScreens.Length : 1;
            Button nextDisp = MakePillBtn("Display #" + (_settings.NotchDisplayIndex + 1) + " of " + scrCount + " (Switch)", delegate
            {
                _settings.NotchDisplayIndex = (_settings.NotchDisplayIndex + 1) % Math.Max(1, scrCount);
                _settings.Save();
                ApplyGeometrySettings();
                RenderActiveTab();
            });
            nextDisp.Margin = new Thickness(0, 4, 0, 0);
            left.Children.Add(nextDisp);
            Grid.SetColumn(left, 0);
            root.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Children.Add(new TextBlock { Text = "🛠️ Layout & 👆🏻 Gestures", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 6) });

            string layoutLabel = _settings.NotchLayoutMode == 1 ? "Media Focus" : "Split (Player + Calendar)";
            Button layoutBtn = MakePillBtn("Layout: " + layoutLabel, delegate
            {
                _settings.NotchLayoutMode = (_settings.NotchLayoutMode == 1) ? 0 : 1;
                _settings.Save();
                RenderActiveTab();
            });
            layoutBtn.Margin = new Thickness(0, 0, 0, 5);
            right.Children.Add(layoutBtn);

            string swipeLabel = _settings.NotchSwipeAction == 1 ? "Volume" : (_settings.NotchSwipeAction == 2 ? "Tabs" : "Track");
            Button swipeBtn = MakePillBtn("Swipe Gesture: " + swipeLabel, delegate
            {
                _settings.NotchSwipeAction = (_settings.NotchSwipeAction + 1) % 3;
                _settings.Save();
                RenderActiveTab();
            });
            swipeBtn.Margin = new Thickness(0, 0, 0, 5);
            right.Children.Add(swipeBtn);

            string clickLabel = _settings.NotchClickAction == 1 ? "Play/Pause" : (_settings.NotchClickAction == 2 ? "Shelf" : (_settings.NotchClickAction == 3 ? "Focus App" : "Expand"));
            Button clickBtn = MakePillBtn("Pill Click: " + clickLabel, delegate
            {
                _settings.NotchClickAction = (_settings.NotchClickAction + 1) % 4;
                _settings.Save();
                RenderActiveTab();
            });
            clickBtn.Margin = new Thickness(0, 0, 0, 5);
            right.Children.Add(clickBtn);

            CheckBox autoHide = new CheckBox { Content = "Auto-collapse when mouse leaves", IsChecked = _settings.NotchAutoHide, Foreground = Brushes.White, FontSize = 11 };
            autoHide.Checked += delegate { _settings.NotchAutoHide = true; _settings.Save(); };
            autoHide.Unchecked += delegate { _settings.NotchAutoHide = false; _settings.Save(); };
            right.Children.Add(autoHide);

            Grid.SetColumn(right, 2);
            root.Children.Add(right);
            _contentHost.Children.Add(root);
        }

        private Button MakePillBtn(string text, Action onClick)
        {
            Button b = new Button
            {
                Content = text,
                Padding = new Thickness(10, 4, 10, 4),
                FontSize = 10.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            b.Click += delegate { if (onClick != null) onClick(); };
            return b;
        }

        private static string GetDataDir()
        {
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SonoraMusic", "notch");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        private void LoadPersistedData()
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            string dir = GetDataDir();
            try
            {
                string ep = System.IO.Path.Combine(dir, "events.json");
                if (File.Exists(ep))
                {
                    List<NotchCalendarEvent> l = js.Deserialize<List<NotchCalendarEvent>>(File.ReadAllText(ep));
                    if (l != null) _events.AddRange(l);
                }
            }
            catch { }
            try
            {
                string rp = System.IO.Path.Combine(dir, "reminders.json");
                if (File.Exists(rp))
                {
                    List<NotchReminderItem> l = js.Deserialize<List<NotchReminderItem>>(File.ReadAllText(rp));
                    if (l != null) _reminders.AddRange(l);
                }
            }
            catch { }
            try
            {
                string sp = System.IO.Path.Combine(dir, "shelf.json");
                if (File.Exists(sp))
                {
                    List<NotchShelfItem> l = js.Deserialize<List<NotchShelfItem>>(File.ReadAllText(sp));
                    if (l != null) _shelf.AddRange(l);
                }
            }
            catch { }
        }

        private void SavePersistedData()
        {
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                string dir = GetDataDir();
                File.WriteAllText(System.IO.Path.Combine(dir, "events.json"), js.Serialize(_events));
                File.WriteAllText(System.IO.Path.Combine(dir, "reminders.json"), js.Serialize(_reminders));
                File.WriteAllText(System.IO.Path.Combine(dir, "shelf.json"), js.Serialize(_shelf));
            }
            catch { }
        }

        protected override void OnClosed(EventArgs e)
        {
            StopMirrorCamera();
            _statusTimer.Stop();
            _pomodoroTimer.Stop();
            _autoHideTimer.Stop();
            if (_dimOverlay != null) { try { _dimOverlay.Close(); } catch { } }
            if (_lockWidget != null) { try { _lockWidget.Close(); } catch { } }
            base.OnClosed(e);
        }
    }
}
