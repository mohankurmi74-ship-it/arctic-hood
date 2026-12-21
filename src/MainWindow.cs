using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Sonora
{
    public sealed class MainWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly List<TrackItem> _catalog;
        private readonly List<YtHomeSection> _homeSections;
        private readonly List<YtHomeSection> _chartSections;
        private readonly List<YtMoodCategory> _moodCategories;
        private readonly List<YtHomeSection> _moodResults;
        private readonly List<YtHomeSection> _searchSections;
        private readonly List<YtHomeSection> _personalizedHomeSections;
        private readonly List<TrackItem> _likedTracks;
        private readonly List<string> _searchSuggestions;
        private readonly List<LibraryEntry> _library;
        private readonly AudioEngine _audio;
        private readonly Stack<YtDetailPage> _detailBackStack;
        private readonly DispatcherTimer _searchDebounce;
        private readonly DispatcherTimer _suggestDebounce;
        private int _searchRequestSeq;
        private int _suggestRequestSeq;
        private int _personalizedRequestSeq;
        private int _homeRequestSeq;

        private ThemePalette _theme;
        private bool _isDarkMode;
        private RightPanelTab _rightTab;
        private FeedCategory _feedCategory;
        private YtSearchFilter _searchFilter;
        private LibraryFilter _libraryFilter;
        private YtMoodCategory _selectedMood;
        private YtDetailPage _activeDetail;
        private bool _sortAlphabetical;
        private bool _libraryExpanded;
        private bool _isLyricsCenterOpen;
        private bool _isLoadingFeed;
        private bool _isLoadingDetail;
        private bool _isSearchingRemote;
        private string _searchQuery;
        private string _toastText;
        private AmbientController _ambientController;
        private LyricsOverlay _lyricsOverlay;
        private string _extractedAlbumTrackId;
        private Color _extractedAlbumPrimary = Color.FromRgb(120, 42, 74);
        private Color _extractedAlbumDeep = Color.FromRgb(22, 12, 18);
        private Border _centerOverlayPill;
        private Border _centerAmbientPill;
        private Border _centerFontPill;
        private Border _centerHeroFrame;
        private Grid _centerWeatherBackdropLayer;
        private string _lastCenterWeatherKey;
        private Grid _centerVerciHeroHost;
        private Grid _originalCoverSlot;
        private StackPanel _centerVerciStylePills;
        private ScrollViewer _styleStrip;
        private Border _lyricFill;
        private TextBlock _lyricClock;
        private TextBlock _lyricEnd;
        private object _displayedLyrics;
        private readonly PlainLyricTiming _centerTiming = new PlainLyricTiming();
        private TextBlock _centerOffsetLabel;
        private string _feedFindQuery = string.Empty;
        private Border _feedFindPill;
        private TextBlock _feedFindHintText;
        private TextBlock _feedFindIconText;
        private TextBox _feedFindBox;
        private Border _progressAbRange;
        private Button _ftSoundBtn;
        private Button _ftDownloadBtn;
        private Button _ftNotchBtn;
        private NotchWindow _notchWindow;
        private Button _ftMiniPlayerBtn;
        private MiniPlayerWindow _miniPlayerWindow;
        private readonly Dictionary<string, TrackItem> _downloadedMap = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _downloadingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<TrackItem> _offlineDownloads = new List<TrackItem>();

        // Smooth O(1) incremental lyrics rendering cache
        private string _cachedLyricsKey;
        private int _cachedHeroLineIdx = -1;
        private int _cachedHeroWordIdx = -2;
        private int _cachedActiveRowIdx = -1;
        private int _cachedActiveRowWordIdx = -2;
        private readonly List<TextBlock> _cachedLyricsRows = new List<TextBlock>();
        private TrackItem _lastStateTrack;
        private int _songRequest;
        private TrackItem _prefetchTarget;
        private bool _lastAudioIsPlaying;
        private TrackItem _lastDiscordTrack;
        private bool _lastDiscordPlaying;
        private string _lastExtrasTrackKey;

        // Top-level layout elements
        private Border _rootShell;
        private Grid _workspaceGrid;
        private ColumnDefinition _leftCol;
        private ColumnDefinition _centerCol;
        private ColumnDefinition _rightCol;

        private Border _headerBar;
        private Border _leftPane;
        private Border _centerPane;
        private Border _feedTopGlow;
        private Grid _centerFeedHost;
        private Border _centerLyricsHost;
        private ScrollViewer _centerLyricsScroll;
        private StackPanel _centerLyricsLinesHost;
        private Image _centerLyricsCover;
        private TextBlock _centerLyricsTitle;
        private TextBlock _centerLyricsArtist;
        private TextBlock _centerLyricsBadge;
        private Border _rightPane;
        private Border _footerBar;
        private Border _toastBanner;
        private TextBlock _toastLabel;
        private Border _settingsModalOverlay;
        private Border _suggestPopupOverlay;
        private StackPanel _suggestItemsHost;

        // Top bar controls
        private Button _backBtn;
        private Button _forwardBtn;
        private Button _homeBtn;
        private Border _searchBorder;
        private Border _searchIconHost;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Button _searchClearBtn;
        private Button _themeToggleBtn;
        private Button _apiConfigBtn;
        private Border _ytmSettingsPill;
        private TextBlock _ytmSettingsText;
        private Button _maxRestoreBtn;

        // Left pane controls
        private Border _libCreatePill;
        private StackPanel _libFilterPanel;
        private TextBlock _libSortLabel;
        private StackPanel _libListPanel;

        // Center pane controls
        private StackPanel _categoryPillsPanel;
        private StackPanel _feedContentPanel;

        // Right pane controls
        private Grid _rpTabSwitch;
        private StackPanel _rpNowPlayingPanel;
        private StackPanel _rpQueuePanel;

        private TextBlock _rpAlbumText;
        private Border _rpQualityBadge;
        private TextBlock _rpQualityText;
        private Image _rpCoverImg;
        private TextBlock _rpTitleText;
        private TextBlock _rpArtistText;
        private Button _rpLikeBtn;
        private TextBlock _rpAboutText;
        private TextBlock _rpListenersText;
        private TextBlock _rpEngineerText;
        private TextBlock _rpOutputPathText;
        private StackPanel _rpNextQueueHost;
        private StackPanel _rpQueueItemsHost;

        // Footer transport controls
        private Image _npCoverImg;
        private TextBlock _npTitleText;
        private TextBlock _npArtistText;
        private Button _npLikeBtn;
        private Button _npShuffleBtn;
        private Border _npShuffleDot;
        private Button _npPrevBtn;
        private Button _npPlayBtn;
        private Button _npNextBtn;
        private Button _npRepeatBtn;
        private Border _npRepeatDot;
        private TextBlock _npElapsedText;
        private TextBlock _npDurationText;
        private Grid _progressTrackGrid;
        private Border _progressBg;
        private Border _progressFill;
        private Button _ftNowPlayingBtn;
        private Button _ftLyricsBtn;
        private Button _ftQueueBtn;
        private Button _ftAmbientBtn;
        private Button _volumeMuteBtn;
        private Grid _volumeTrackGrid;
        private Border _volumeBg;
        private Border _volumeFill;

        // Settings Modal controls
        private ComboBox _regionCombo;
        private TextBlock _ytmTestResultText;

        private bool _isDraggingProgress;
        private bool _isHoveringProgress;
        private bool _isDraggingVolume;
        private bool _isHoveringVolume;

        public MainWindow(string[] startupArgs)
        {
            _settings = AppSettings.Load();
            _catalog = new List<TrackItem>();
            _catalog.AddRange(StudioCatalog.Load());
            _homeSections = new List<YtHomeSection>();
            _chartSections = new List<YtHomeSection>();
            _moodCategories = new List<YtMoodCategory>();
            _moodResults = new List<YtHomeSection>();
            _searchSections = new List<YtHomeSection>();
            _personalizedHomeSections = new List<YtHomeSection>();
            _likedTracks = AppSettings.LoadLikedTracks();
            _searchSuggestions = new List<string>();
            _library = new List<LibraryEntry>();
            SyncLikedFlags(_catalog);
            _audio = new AudioEngine(_catalog);
            _detailBackStack = new Stack<YtDetailPage>();
            _ambientController = new AmbientController(_audio, _settings);
            _ambientController.StateChanged += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    RefreshTransportBar();
                    UpdateCenterLyricsControlPills();
                }));
            };

            _isDarkMode = _settings.DarkMode;
            _theme = YtmThemeCatalog.BuildPalette(_settings.ActiveThemeId, _settings.CustomAccentHex, _isDarkMode);
            _audio.SponsorBlockEnabled = _settings.SponsorBlockEnabled;
            _audio.KeepScreenOn = _settings.KeepScreenOn;
            _audio.ApplySoundSettings(_settings.PlaybackSpeed, _settings.PreservePitch, _settings.EqBands, _settings.VolumeNormalize);
            _rightTab = RightPanelTab.NowPlaying;
            _feedCategory = FeedCategory.Home;
            _searchFilter = YtSearchFilter.All;
            _libraryFilter = LibraryFilter.All;
            _sortAlphabetical = false;
            _libraryExpanded = false;
            _isLyricsCenterOpen = false;
            _searchQuery = string.Empty;

            _searchDebounce = new DispatcherTimer();
            _searchDebounce.Interval = TimeSpan.FromMilliseconds(420);
            _searchDebounce.Tick += OnSearchDebounceTick;

            _suggestDebounce = new DispatcherTimer();
            _suggestDebounce.Interval = TimeSpan.FromMilliseconds(220);
            _suggestDebounce.Tick += OnSuggestDebounceTick;

            Title = "Arctic hood - Music";
            Icon = Brand.Logo();
            Width = 1380;
            Height = 860;
            MinWidth = 1060;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            AllowDrop = true;

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 60;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            InstallSpotifyScrollBarStyle();
            BuildShell();
            LoadStartupFiles(startupArgs);

            _audio.StateChanged += OnAudioStateChanged;
            if (_audio.CurrentTrack != null) OnAudioStateChanged();
            _audio.ProgressChanged += OnAudioProgressChanged;
            _audio.AutoplayNeeded += OnAudioAutoplayNeeded;
            _audio.StatusMessage += delegate(string msg)
            {
                Dispatcher.BeginInvoke(new Action(delegate { ShowToast(msg); }));
            };

            StateChanged += OnWindowStateChanged;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            Drop += OnFilesDropped;
            Loaded += delegate
            {
                _audio.InitializeWebPlayer();
                InitNotchWindow();
            };
            Closed += delegate
            {
                if (_miniPlayerWindow != null)
                {
                    try { _miniPlayerWindow.Close(); } catch { }
                    _miniPlayerWindow = null;
                }
                if (_notchWindow != null)
                {
                    try { _notchWindow.Close(); } catch { }
                    _notchWindow = null;
                }
                if (_lyricsOverlay != null)
                {
                    try { _lyricsOverlay.Close(); } catch { }
                    _lyricsOverlay = null;
                }
                if (_ambientController != null) _ambientController.Dispose();
                _settings.Save();
                _audio.Dispose();
            };

            RebuildLibraryEntries();
            ApplyThemeAndRefreshAll();
            LoadYouTubeMusicHomeAsync();
            LoadPersonalizedHomeAsync(null);
        }

        private void InstallSpotifyScrollBarStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
                "  <Setter Property='Width' Value='10'/>" +
                "  <Setter Property='MinWidth' Value='10'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='ScrollBar'>" +
                "        <Grid Background='Transparent'>" +
                "          <Track Name='PART_Track' IsDirectionReversed='True'>" +
                "            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                "            <Track.Thumb>" +
                "              <Thumb>" +
                "                <Thumb.Template>" +
                "                  <ControlTemplate TargetType='Thumb'>" +
                "                    <Border Name='ThumbRect' CornerRadius='4' Margin='2,2,2,2' Background='#55FFFFFF'/>" +
                "                    <ControlTemplate.Triggers>" +
                "                      <Trigger Property='IsMouseOver' Value='True'>" +
                "                        <Setter TargetName='ThumbRect' Property='Background' Value='#99FFFFFF'/>" +
                "                      </Trigger>" +
                "                    </ControlTemplate.Triggers>" +
                "                  </ControlTemplate>" +
                "                </Thumb.Template>" +
                "              </Thumb>" +
                "            </Track.Thumb>" +
                "            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                "          </Track>" +
                "        </Grid>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";

            Style sbStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
            Resources[typeof(ScrollBar)] = sbStyle;
        }

        private void LoadStartupFiles(string[] args)
        {
            if (args == null || args.Length == 0) return;
            List<string> valid = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (File.Exists(args[i]) && IsSupportedAudio(args[i]))
                {
                    valid.Add(args[i]);
                }
            }
            if (valid.Count > 0)
            {
                ImportAudioFiles(valid.ToArray(), true);
            }
        }

        private void BuildShell()
        {
            _rootShell = new Border { UseLayoutRounding = true, SnapsToDevicePixels = true };

            Grid outerGrid = new Grid();
            outerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
            outerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(82) });

            // 1. Global Top Bar
            _headerBar = BuildHeaderBar();
            Grid.SetRow(_headerBar, 0);
            outerGrid.Children.Add(_headerBar);

            // 2. 3-Pane Spotify Workspace
            _workspaceGrid = new Grid { UseLayoutRounding = true, SnapsToDevicePixels = true };
            _workspaceGrid.Margin = new Thickness(10, 2, 10, 4);
            _leftCol = new ColumnDefinition { Width = new GridLength(2.35, GridUnitType.Star), MinWidth = 250 };
            ColumnDefinition gap1 = new ColumnDefinition { Width = new GridLength(10) };
            _centerCol = new ColumnDefinition { Width = new GridLength(6.9, GridUnitType.Star), MinWidth = 490 };
            ColumnDefinition gap2 = new ColumnDefinition { Width = new GridLength(10) };
            _rightCol = new ColumnDefinition { Width = new GridLength(2.75, GridUnitType.Star), MinWidth = 270 };

            _workspaceGrid.ColumnDefinitions.Add(_leftCol);
            _workspaceGrid.ColumnDefinitions.Add(gap1);
            _workspaceGrid.ColumnDefinitions.Add(_centerCol);
            _workspaceGrid.ColumnDefinitions.Add(gap2);
            _workspaceGrid.ColumnDefinitions.Add(_rightCol);

            _leftPane = BuildLeftPane();
            Grid.SetColumn(_leftPane, 0);
            _workspaceGrid.Children.Add(_leftPane);

            _centerPane = BuildCenterPane();
            Grid.SetColumn(_centerPane, 2);
            _workspaceGrid.Children.Add(_centerPane);

            _rightPane = BuildRightPane();
            Grid.SetColumn(_rightPane, 4);
            _workspaceGrid.Children.Add(_rightPane);

            Grid.SetRow(_workspaceGrid, 1);
            outerGrid.Children.Add(_workspaceGrid);

            // Search Suggestions Dropdown (overlays top of workspace)
            _suggestPopupOverlay = new Border
            {
                Width = 456,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(56, 2, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _suggestItemsHost = new StackPanel();
            _suggestPopupOverlay.Child = _suggestItemsHost;
            Grid.SetRow(_suggestPopupOverlay, 1);
            outerGrid.Children.Add(_suggestPopupOverlay);

            // Toast notification
            _toastBanner = new Border();
            _toastBanner.CornerRadius = new CornerRadius(999);
            _toastBanner.Padding = new Thickness(16, 8, 16, 8);
            _toastBanner.HorizontalAlignment = HorizontalAlignment.Center;
            _toastBanner.VerticalAlignment = VerticalAlignment.Bottom;
            _toastBanner.Margin = new Thickness(0, 0, 0, 14);
            _toastBanner.Visibility = Visibility.Collapsed;
            _toastLabel = new TextBlock();
            _toastLabel.FontFamily = ThemePalette.BodyFont;
            _toastLabel.FontSize = 12;
            _toastLabel.FontWeight = FontWeights.SemiBold;
            _toastBanner.Child = _toastLabel;
            Grid.SetRow(_toastBanner, 1);
            outerGrid.Children.Add(_toastBanner);

            // 3. Bottom Transport Bar
            _footerBar = BuildFooterBar();
            Grid.SetRow(_footerBar, 2);
            outerGrid.Children.Add(_footerBar);

            // 4. YouTube Music Settings Modal
            _settingsModalOverlay = BuildSettingsModalOverlay();
            Grid.SetRowSpan(_settingsModalOverlay, 3);
            outerGrid.Children.Add(_settingsModalOverlay);

            // 5. Embedded WebView2 Streaming Host (1x1 inside root visual tree)
            outerGrid.Children.Add(_audio.WebPlayerHost);

            _rootShell.Child = outerGrid;
            Content = _rootShell;
        }

        private Border BuildHeaderBar()
        {
            Border bar = new Border();
            bar.Padding = new Thickness(16, 8, 12, 8);

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Brand + Back / Forward
            StackPanel leftGroup = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            Border brandCircle = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 16, 0), Cursor = Cursors.Hand };
            brandCircle.Tag = "brand-circle";
            brandCircle.ToolTip = "Arctic hood";
            brandCircle.MouseLeftButtonUp += delegate { NavigateHome(); };
            WindowChrome.SetIsHitTestVisibleInChrome(brandCircle, true);
            leftGroup.Children.Add(brandCircle);

            _backBtn = CreateCircleIconButton(32, "Go back");
            _backBtn.Margin = new Thickness(0, 0, 6, 0);
            _backBtn.Click += delegate { NavigateBack(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_backBtn, true);
            leftGroup.Children.Add(_backBtn);

            _forwardBtn = CreateCircleIconButton(32, "Forward");
            _forwardBtn.IsEnabled = false;
            WindowChrome.SetIsHitTestVisibleInChrome(_forwardBtn, true);
            leftGroup.Children.Add(_forwardBtn);

            Grid.SetColumn(leftGroup, 0);
            grid.Children.Add(leftGroup);

            // Center: Home Circle + Search Pill
            StackPanel centerGroup = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _homeBtn = CreateCircleIconButton(48, "Home");
            _homeBtn.Margin = new Thickness(0, 0, 8, 0);
            _homeBtn.Click += delegate { NavigateHome(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_homeBtn, true);
            centerGroup.Children.Add(_homeBtn);

            _searchBorder = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(2),
                Width = 456,
                Height = 48
            };
            WindowChrome.SetIsHitTestVisibleInChrome(_searchBorder, true);

            Grid searchInner = new Grid();
            searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });

            _searchIconHost = new Border { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
            Grid.SetColumn(_searchIconHost, 0);
            searchInner.Children.Add(_searchIconHost);

            Grid textOverlay = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _searchPlaceholder = new TextBlock
            {
                Text = "What do you want to play?",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };

            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = ThemePalette.BodyFont,
                FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0),
                Template = CreateCleanTextBoxTemplate()
            };
            _searchBox.GotKeyboardFocus += delegate
            {
                UpdateSearchBarVisualState();
                if (string.IsNullOrEmpty(_searchQuery)) ShowRecentSearchMemorySuggestions();
            };
            _searchBox.LostKeyboardFocus += delegate
            {
                UpdateSearchBarVisualState();
                DispatcherTimer hideT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
                hideT.Tick += delegate
                {
                    hideT.Stop();
                    if (!_searchBox.IsKeyboardFocusWithin) _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                };
                hideT.Start();
            };
            _searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && !string.IsNullOrEmpty(_searchQuery))
                {
                    _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                    _searchDebounce.Stop();
                    ExecuteSearchNow(_searchQuery);
                    e.Handled = true;
                }
            };
            _searchBox.TextChanged += delegate
            {
                _searchQuery = _searchBox.Text != null ? _searchBox.Text.Trim() : string.Empty;
                bool hasText = !string.IsNullOrEmpty(_searchQuery);
                _searchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
                _searchClearBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
                if (hasText && _isLyricsCenterOpen) ExitLyricsCenter();

                _searchDebounce.Stop();
                _suggestDebounce.Stop();
                if (!hasText)
                {
                    _searchSections.Clear();
                    _searchSuggestions.Clear();
                    _isSearchingRemote = false;
                    RenderCenterFeed();
                    if (_searchBox.IsKeyboardFocusWithin) ShowRecentSearchMemorySuggestions();
                    else _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                }
                else
                {
                    _activeDetail = null;
                    _suggestDebounce.Start();
                    _searchDebounce.Start();
                }
            };

            textOverlay.Children.Add(_searchPlaceholder);
            textOverlay.Children.Add(_searchBox);
            Grid.SetColumn(textOverlay, 1);
            searchInner.Children.Add(textOverlay);

            _searchClearBtn = CreateCircleIconButton(28, "Clear search");
            _searchClearBtn.Visibility = Visibility.Collapsed;
            _searchClearBtn.Margin = new Thickness(4, 0, 4, 0);
            _searchClearBtn.Click += delegate
            {
                _searchBox.Text = string.Empty;
                _searchBox.Focus();
            };
            Grid.SetColumn(_searchClearBtn, 2);
            searchInner.Children.Add(_searchClearBtn);

            Border searchSep = new Border { Width = 1, Height = 24, VerticalAlignment = VerticalAlignment.Center };
            searchSep.Tag = "search-sep";
            Grid.SetColumn(searchSep, 3);
            searchInner.Children.Add(searchSep);

            Button browseBtn = new Button
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ToolTip = "Browse local audio files (Ctrl+O)"
            };
            browseBtn.Tag = "browse-btn";
            browseBtn.Template = CreateRoundedButtonTemplate(22);
            browseBtn.Click += delegate { OpenLocalFilesDialog(); };
            Grid.SetColumn(browseBtn, 4);
            searchInner.Children.Add(browseBtn);

            _searchBorder.Child = searchInner;
            _searchBorder.MouseEnter += delegate { UpdateSearchBarVisualState(true); };
            _searchBorder.MouseLeave += delegate { UpdateSearchBarVisualState(false); };
            centerGroup.Children.Add(_searchBorder);

            Grid.SetColumn(centerGroup, 1);
            grid.Children.Add(centerGroup);

            // Right: YTM Settings pill + Theme + Avatar + Window Controls
            StackPanel rightGroup = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            _ytmSettingsPill = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand };
            _ytmSettingsPill.ToolTip = "YouTube Music Region & ytmusicapi Diagnostics";
            _ytmSettingsPill.MouseLeftButtonUp += delegate { OpenSettingsModal(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_ytmSettingsPill, true);
            _ytmSettingsText = new TextBlock { Text = "YT Music", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            _ytmSettingsPill.Child = _ytmSettingsText;
            rightGroup.Children.Add(_ytmSettingsPill);

            _apiConfigBtn = CreateCircleIconButton(32, "ytmusicapi Settings & Region");
            _apiConfigBtn.Margin = new Thickness(0, 0, 4, 0);
            _apiConfigBtn.Click += delegate { OpenSettingsModal(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_apiConfigBtn, true);
            rightGroup.Children.Add(_apiConfigBtn);

            _themeToggleBtn = CreateCircleIconButton(32, "Switch Dark / Light Theme");
            _themeToggleBtn.Margin = new Thickness(0, 0, 8, 0);
            _themeToggleBtn.Click += delegate
            {
                _isDarkMode = !_isDarkMode;
                _settings.DarkMode = _isDarkMode;
                _settings.Save();
                _theme = YtmThemeCatalog.BuildPalette(_settings.ActiveThemeId, _settings.CustomAccentHex, _isDarkMode);
                ApplyThemeAndRefreshAll();
                ShowToast(_isDarkMode ? "Dark appearance active" : "Light appearance active");
            };
            WindowChrome.SetIsHitTestVisibleInChrome(_themeToggleBtn, true);
            rightGroup.Children.Add(_themeToggleBtn);

            Border profileOuter = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(4), Cursor = Cursors.Hand };
            profileOuter.Tag = "profile-outer";
            profileOuter.ToolTip = "Arctic hood - Music";
            profileOuter.MouseLeftButtonUp += delegate { ShowToast("Powered by sigma67/ytmusicapi (" + _settings.RegionCode + ")"); };
            WindowChrome.SetIsHitTestVisibleInChrome(profileOuter, true);
            Border profileInner = new Border { CornerRadius = new CornerRadius(13) };
            profileInner.Tag = "profile-badge";
            TextBlock akText = new TextBlock { Text = "Y", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            akText.Tag = "profile-text";
            profileInner.Child = akText;
            profileOuter.Child = profileInner;
            rightGroup.Children.Add(profileOuter);

            Button minBtn = CreateCaptionButton("Minimize");
            minBtn.Tag = "cap-min";
            minBtn.Click += delegate { WindowState = WindowState.Minimized; };
            WindowChrome.SetIsHitTestVisibleInChrome(minBtn, true);
            rightGroup.Children.Add(minBtn);

            _maxRestoreBtn = CreateCaptionButton("Maximize");
            _maxRestoreBtn.Tag = "cap-max";
            _maxRestoreBtn.Click += delegate
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            };
            WindowChrome.SetIsHitTestVisibleInChrome(_maxRestoreBtn, true);
            rightGroup.Children.Add(_maxRestoreBtn);

            Button closeBtn = CreateCaptionButton("Close");
            closeBtn.Tag = "cap-close";
            closeBtn.Click += delegate { Close(); };
            WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);
            rightGroup.Children.Add(closeBtn);

            Grid.SetColumn(rightGroup, 2);
            grid.Children.Add(rightGroup);

            bar.Child = grid;
            return bar;
        }

        private void UpdateSearchBarVisualState()
        {
            UpdateSearchBarVisualState(false);
        }

        private void UpdateSearchBarVisualState(bool isHover)
        {
            if (_searchBorder == null || _theme == null) return;
            bool focused = _searchBox != null && _searchBox.IsKeyboardFocusWithin;
            _searchBorder.Background = (focused || isHover) ? _theme.HoverBg : _theme.ElevatedBg;
            _searchBorder.BorderBrush = focused ? _theme.OnSurface : (isHover ? _theme.FocusBorder : _theme.ElevatedBg);
            _searchIconHost.Child = Icons.Create("search", (focused || isHover) ? _theme.OnSurface : _theme.OnSurfaceVariant, 20);
        }

        private Border BuildLeftPane()
        {
            Border pane = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12, 14, 8, 12) };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid topRow = new Grid { Margin = new Thickness(4, 0, 8, 12) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border libIconHost = new Border { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            libIconHost.Tag = "lib-icon";
            TextBlock libTitle = new TextBlock { Text = "Your Library", FontFamily = ThemePalette.BodyFont, FontSize = 15, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            libTitle.Tag = "lib-title";
            titleStack.Children.Add(libIconHost);
            titleStack.Children.Add(libTitle);
            Grid.SetColumn(titleStack, 0);
            topRow.Children.Add(titleStack);

            StackPanel actionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _libCreatePill = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(10, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, ToolTip = "Add local audio files (Ctrl+O)" };
            _libCreatePill.MouseLeftButtonUp += delegate { OpenLocalFilesDialog(); };
            StackPanel createStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border addIconHost = new Border { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            addIconHost.Tag = "lib-add-ico";
            TextBlock createTxt = new TextBlock { Text = "Add", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            createTxt.Tag = "lib-add-txt";
            createStack.Children.Add(addIconHost);
            createStack.Children.Add(createTxt);
            _libCreatePill.Child = createStack;

            Button expandBtn = CreateCircleIconButton(28, "Expand / collapse library");
            expandBtn.Tag = "lib-expand";
            expandBtn.Click += delegate
            {
                _libraryExpanded = !_libraryExpanded;
                _leftCol.Width = new GridLength(_libraryExpanded ? 3.8 : 2.4, GridUnitType.Star);
                _centerCol.Width = new GridLength(_libraryExpanded ? 5.4 : 6.8, GridUnitType.Star);
            };
            actionBtns.Children.Add(_libCreatePill);
            actionBtns.Children.Add(expandBtn);
            Grid.SetColumn(actionBtns, 1);
            topRow.Children.Add(actionBtns);

            Grid.SetRow(topRow, 0);
            grid.Children.Add(topRow);

            _libFilterPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 4, 10) };
            Grid.SetRow(_libFilterPanel, 1);
            grid.Children.Add(_libFilterPanel);

            Grid sortRow = new Grid { Margin = new Thickness(6, 0, 10, 8), Cursor = Cursors.Hand };
            sortRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sortRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _libSortLabel = new TextBlock { Text = "Recents", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            Border sortIconHost = new Border { VerticalAlignment = VerticalAlignment.Center };
            sortIconHost.Tag = "lib-sort-icon";
            Grid.SetColumn(_libSortLabel, 0);
            Grid.SetColumn(sortIconHost, 1);
            sortRow.Children.Add(_libSortLabel);
            sortRow.Children.Add(sortIconHost);
            sortRow.MouseLeftButtonUp += delegate
            {
                _sortAlphabetical = !_sortAlphabetical;
                _libSortLabel.Text = _sortAlphabetical ? "Alphabetical" : "Recents";
                RenderLibraryList();
            };
            Grid.SetRow(sortRow, 2);
            grid.Children.Add(sortRow);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _libListPanel = new StackPanel();
            sv.Content = _libListPanel;
            Grid.SetRow(sv, 3);
            grid.Children.Add(sv);

            pane.Child = grid;
            return pane;
        }

        private Border BuildCenterPane()
        {
            Border pane = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), ClipToBounds = true };

            Grid wrapper = new Grid();

            _centerFeedHost = new Grid();
            _centerFeedHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _centerFeedHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _feedTopGlow = new Border { Height = 230, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRowSpan(_feedTopGlow, 2);
            _centerFeedHost.Children.Add(_feedTopGlow);

            Grid feedHeaderRow = new Grid { Margin = new Thickness(20, 16, 20, 12) };
            feedHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            feedHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _categoryPillsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_categoryPillsPanel, 0);
            feedHeaderRow.Children.Add(_categoryPillsPanel);

            _feedFindPill = new Border
            {
                CornerRadius = new CornerRadius(999),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 4, 10, 4),
                Width = 186,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid findGrid = new Grid();
            findGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            findGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _feedFindIconText = new TextBlock { Text = "⌕", FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            findGrid.Children.Add(_feedFindIconText);
            _feedFindBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Filter tracks or playlists in this list (ytm-rs Find)"
            };
            _feedFindHintText = new TextBlock
            {
                Text = "Find in list...",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            Grid findTextWrap = new Grid();
            findTextWrap.Children.Add(_feedFindHintText);
            findTextWrap.Children.Add(_feedFindBox);
            _feedFindBox.TextChanged += delegate
            {
                _feedFindQuery = _feedFindBox.Text != null ? _feedFindBox.Text.Trim() : "";
                _feedFindHintText.Visibility = string.IsNullOrEmpty(_feedFindQuery) ? Visibility.Visible : Visibility.Collapsed;
                RenderCenterFeed();
            };
            Grid.SetColumn(findTextWrap, 1);
            findGrid.Children.Add(findTextWrap);
            _feedFindPill.Child = findGrid;
            Grid.SetColumn(_feedFindPill, 1);
            feedHeaderRow.Children.Add(_feedFindPill);

            Grid.SetRow(feedHeaderRow, 0);
            _centerFeedHost.Children.Add(feedHeaderRow);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 4, 16, 20) };
            _feedContentPanel = new StackPanel();
            sv.Content = _feedContentPanel;
            Grid.SetRow(sv, 1);
            _centerFeedHost.Children.Add(sv);

            wrapper.Children.Add(_centerFeedHost);

            // Spotify + Verci Full-Center Lyrics Canvas (Smooth Zero-Lag Old Style)
            _centerLyricsHost = new Border { Visibility = Visibility.Collapsed };
            Grid lyricsGrid = new Grid();
            lyricsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lyricsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lyricsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid lyricsTop = new Grid { Margin = new Thickness(28, 18, 24, 10) };
            lyricsTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            lyricsTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lyricsTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border cCoverWrap = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(4), ClipToBounds = true, Margin = new Thickness(0, 0, 12, 0) };
            _centerLyricsCover = new Image { Stretch = Stretch.UniformToFill };
            cCoverWrap.Child = _centerLyricsCover;
            Grid.SetColumn(cCoverWrap, 0);
            lyricsTop.Children.Add(cCoverWrap);

            StackPanel cMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _centerLyricsTitle = new TextBlock { FontFamily = ThemePalette.HeadlineFont, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis };
            var cSub = new DockPanel { Margin = new Thickness(0, 2, 6, 0), HorizontalAlignment = HorizontalAlignment.Left };
            _centerLyricsArtist = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 13, Foreground = new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)), Margin = new Thickness(0, 0, 10, 0) };
            _centerLyricsBadge = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(185, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center };
            _centerLyricsArtist.TextTrimming = TextTrimming.CharacterEllipsis;
            _centerLyricsBadge.TextTrimming = TextTrimming.CharacterEllipsis;
            _centerLyricsBadge.MaxWidth = 155;
            DockPanel.SetDock(_centerLyricsBadge, Dock.Right);
            cSub.Children.Add(_centerLyricsBadge);
            cSub.Children.Add(_centerLyricsArtist);
            cMeta.Children.Add(_centerLyricsTitle);
            cMeta.Children.Add(cSub);
            Grid.SetColumn(cMeta, 1);
            lyricsTop.Children.Add(cMeta);

            StackPanel cActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border minusOffsetPill = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)), Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = "Shift lyrics -0.25s" };
            minusOffsetPill.Child = new TextBlock { Text = "-0.25s", FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = Brushes.White };
            minusOffsetPill.MouseLeftButtonUp += delegate
            {
                _settings.LyricsOffsetMs -= 250;
                _cachedLyricsKey = null;
                UpdateCenterLyricsControlPills();
                RenderCenterLyricsCanvas();
            };

            _centerOffsetLabel = new TextBlock { Text = "+0.00s", FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };

            Border plusOffsetPill = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)), Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(4, 0, 8, 0), Cursor = Cursors.Hand, ToolTip = "Shift lyrics +0.25s" };
            plusOffsetPill.Child = new TextBlock { Text = "+0.25s", FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = Brushes.White };
            plusOffsetPill.MouseLeftButtonUp += delegate
            {
                _settings.LyricsOffsetMs += 250;
                _cachedLyricsKey = null;
                UpdateCenterLyricsControlPills();
                RenderCenterLyricsCanvas();
            };

            _centerOverlayPill = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)), Padding = new Thickness(11, 5, 11, 5), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, ToolTip = "Toggle Verci Click-Through Desktop Overlay" };
            _centerOverlayPill.Child = new TextBlock { Text = "Overlay", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            _centerOverlayPill.MouseLeftButtonUp += delegate { ToggleLyricsOverlay(); };

            _centerAmbientPill = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)), Padding = new Thickness(11, 5, 11, 5), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, ToolTip = "Toggle Lumn Ambient Edge Glow (Right-click to customize)" };
            _centerAmbientPill.Child = new TextBlock { Text = "Ambient", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            _centerAmbientPill.MouseLeftButtonUp += delegate
            {
                _ambientController.Toggle();
                ShowToast(_ambientController.IsActive ? "Lumn Ambient Glow active" : "Lumn Ambient Glow paused");
            };
            _centerAmbientPill.MouseRightButtonUp += delegate { OpenAmbientCustomizer(); };

            _centerFontPill = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)), Padding = new Thickness(11, 5, 11, 5), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, ToolTip = "Cycle lyrics font (Normal & Display fonts)" };
            _centerFontPill.Child = new TextBlock { Text = "Font: " + GetVerciFontLabel(), FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            _centerFontPill.MouseLeftButtonUp += delegate
            {
                _settings.LyricsFont = (_settings.LyricsFont + 1) % VerciFontFamilies.Length;
                _cachedLyricsKey = null;
                _cachedHeroLineIdx = -1;
                _cachedHeroWordIdx = -2;
                UpdateCenterLyricsControlPills();
                RenderCenterLyricsCanvas();
            };

            Border stagePill = new Border
            {
                CornerRadius = new CornerRadius(999),
                Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0)),
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Open Verci Style Customizer & Fullscreen Stage"
            };
            stagePill.Child = new TextBlock { Text = "Stage view", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            stagePill.MouseLeftButtonUp += delegate
            {
                var lw = new LyricsWindow(_audio, _settings);
                lw.Closed += delegate
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _cachedHeroLineIdx = -1;
                        _cachedHeroWordIdx = -2;
                        UpdateCenterLyricsControlPills();
                        if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
                    }));
                };
                lw.Show();
            };

            Button closeLyricsBtn = CreateCircleIconButton(32, "Close lyrics view");
            closeLyricsBtn.Background = new SolidColorBrush(Color.FromArgb(65, 0, 0, 0));
            closeLyricsBtn.Content = Icons.Create("close", Brushes.White, 15);
            closeLyricsBtn.Click += delegate { ExitLyricsCenter(); };

            cActions.Children.Add(minusOffsetPill);
            cActions.Children.Add(_centerOffsetLabel);
            cActions.Children.Add(plusOffsetPill);
            cActions.Children.Add(_centerFontPill);
            cActions.Children.Add(_centerOverlayPill);
            cActions.Children.Add(_centerAmbientPill);
            cActions.Children.Add(stagePill);
            cActions.Children.Add(closeLyricsBtn);
            lyricsTop.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lyricsTop.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumnSpan(cMeta, 2);
            var compactActions = new Viewbox { Child = cActions, StretchDirection = StretchDirection.DownOnly, 
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,10,0,0) };
            Grid.SetRow(compactActions,1);
            Grid.SetColumnSpan(compactActions,3);
            lyricsTop.Children.Add(compactActions);
            lyricsTop.SizeChanged += delegate
            {
                bool compact = lyricsTop.ActualWidth < 795;
                Grid.SetColumnSpan(cMeta,compact ? 2 : 1);
                Grid.SetRow(compactActions,compact ? 1 : 0);
                Grid.SetColumn(compactActions,compact ? 0 : 2);
                Grid.SetColumnSpan(compactActions,compact ? 3 : 1);
                compactActions.Margin = new Thickness(0,compact ? 10 : 0,0,0);
            };

            Grid.SetRow(lyricsTop, 0);
            lyricsGrid.Children.Add(lyricsTop);

            StackPanel verciBand = new StackPanel { Margin = new Thickness(24, 0, 24, 6) };
            var picker = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            _centerVerciStylePills = new StackPanel { Orientation = Orientation.Horizontal };
            _styleStrip = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _centerVerciStylePills };
            _styleStrip.PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                _styleStrip.ScrollToHorizontalOffset(_styleStrip.HorizontalOffset - e.Delta);
                e.Handled = true;
            };
            foreach (int direction in new[] {-1, 1})
            {
                var arrow = CreateCircleIconButton(30, direction < 0 ? "Earlier styles" : "More styles");
                arrow.Background = new SolidColorBrush(Color.FromArgb(76,0,0,0));
                arrow.Content = Icons.Create(direction < 0 ? "chevron_left" : "chevron_right", Brushes.White, 16);
                arrow.Click += delegate { _styleStrip.ScrollToHorizontalOffset(_styleStrip.HorizontalOffset + direction * _styleStrip.ViewportWidth * .8); };
                DockPanel.SetDock(arrow, direction < 0 ? Dock.Left : Dock.Right);
                picker.Children.Add(arrow);
            }
            _styleStrip.Margin = new Thickness(6,0,6,0);
            picker.Children.Add(_styleStrip);
            verciBand.Children.Add(picker);

            Border heroFrame = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(Color.FromArgb(88, 6, 8, 14)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                MinHeight = 220,
                MaxHeight = 290,
                ClipToBounds = true,
                Padding = new Thickness(20, 14, 20, 14)
            };
            _centerHeroFrame = heroFrame;
            _centerVerciHeroHost = new Grid { MinHeight = 190 };
            heroFrame.Child = _centerVerciHeroHost;
            var heroRow = new DockPanel();
            _originalCoverSlot = new Grid { Width = 205, Height = 205, Margin = new Thickness(0,0,18,0),
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            heroRow.Children.Add(_originalCoverSlot);
            heroRow.Children.Add(heroFrame);
            verciBand.Children.Add(heroRow);

            var timeline = new DockPanel { Margin = new Thickness(3,10,3,2) };
            _lyricClock = new TextBlock { Text="0:00", FontFamily=ThemePalette.MonoFont, FontSize=11, Foreground=Brushes.White };
            _lyricEnd = new TextBlock { Text="0:00", FontFamily=ThemePalette.MonoFont, FontSize=11, Foreground=Brushes.White, Opacity=.78 };
            DockPanel.SetDock(_lyricClock,Dock.Left);
            DockPanel.SetDock(_lyricEnd,Dock.Right);
            timeline.Children.Add(_lyricClock);
            timeline.Children.Add(_lyricEnd);
            var rail = new Grid { Background=Brushes.Transparent, Cursor=Cursors.Hand, Margin=new Thickness(12,0,12,0), Height=16, ToolTip="Seek" };
            rail.Children.Add(new Border { Height=3, CornerRadius=new CornerRadius(2), Background=new SolidColorBrush(Color.FromArgb(55,255,255,255)) });
            _lyricFill = new Border { Height=3, CornerRadius=new CornerRadius(2), Background=Brushes.White, RenderTransform=new ScaleTransform(0,1) };
            rail.Children.Add(_lyricFill);
            rail.MouseLeftButtonUp += delegate(object sender,MouseButtonEventArgs e)
            {
                double fraction = Math.Max(0,Math.Min(1,e.GetPosition(rail).X/Math.Max(1,rail.ActualWidth)));
                _audio.Seek(TimeSpan.FromSeconds(_audio.CurrentDuration.TotalSeconds*fraction));
            };
            timeline.Children.Add(rail);
            verciBand.Children.Add(timeline);
            UpdateCenterLyricsControlPills();

            Grid.SetRow(verciBand, 1);
            lyricsGrid.Children.Add(verciBand);

            _centerLyricsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(34, 8, 34, 12)
            };
            _centerLyricsLinesHost = new StackPanel { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Stretch };
            _centerLyricsScroll.Content = _centerLyricsLinesHost;
            Grid.SetRow(_centerLyricsScroll, 2);
            lyricsGrid.Children.Add(_centerLyricsScroll);

            Grid centerStageWrap = new Grid { ClipToBounds = true };
            _centerWeatherBackdropLayer = new Grid { IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            centerStageWrap.Children.Add(_centerWeatherBackdropLayer);
            centerStageWrap.Children.Add(lyricsGrid);
            _centerLyricsHost.Child = centerStageWrap;
            _centerLyricsHost.SizeChanged += delegate
            {
                _cachedHeroWordIdx = -2;
                if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
            };
            wrapper.Children.Add(_centerLyricsHost);

            pane.Child = wrapper;
            return pane;
        }

        private Border BuildRightPane()
        {
            Border pane = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(14, 14, 10, 14) };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border tabShell = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(3), Margin = new Thickness(0, 0, 4, 14) };
            tabShell.Tag = "rp-tab-shell";
            _rpTabSwitch = new Grid();
            _rpTabSwitch.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _rpTabSwitch.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabShell.Child = _rpTabSwitch;
            Grid.SetRow(tabShell, 0);
            grid.Children.Add(tabShell);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 4, 0) };
            StackPanel contentHost = new StackPanel();

            // Tab 1: Now Playing View
            _rpNowPlayingPanel = new StackPanel();

            Grid albumRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            albumRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            albumRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _rpAlbumText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 14, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            _rpQualityBadge = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 3, 7, 3) };
            _rpQualityText = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = 10, FontWeight = FontWeights.SemiBold };
            _rpQualityBadge.Child = _rpQualityText;
            Grid.SetColumn(_rpAlbumText, 0);
            Grid.SetColumn(_rpQualityBadge, 1);
            albumRow.Children.Add(_rpAlbumText);
            albumRow.Children.Add(_rpQualityBadge);
            _rpNowPlayingPanel.Children.Add(albumRow);

            Border coverFrame = new Border { CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 14), ClipToBounds = true };
            coverFrame.Tag = "rp-cover-frame";
            _rpCoverImg = new Image { Stretch = Stretch.UniformToFill, Height = 240 };
            coverFrame.Child = _rpCoverImg;
            _rpNowPlayingPanel.Children.Add(coverFrame);

            Grid titleRow = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel titleMeta = new StackPanel();
            _rpTitleText = new TextBlock { FontFamily = ThemePalette.HeadlineFont, FontSize = 22, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            _rpArtistText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            titleMeta.Children.Add(_rpTitleText);
            titleMeta.Children.Add(_rpArtistText);
            _rpLikeBtn = CreateCircleIconButton(32, "Save to Liked Songs");
            _rpLikeBtn.Click += delegate { ToggleTrackLike(_audio.CurrentTrack); };
            Grid.SetColumn(titleMeta, 0);
            Grid.SetColumn(_rpLikeBtn, 1);
            titleRow.Children.Add(titleMeta);
            titleRow.Children.Add(_rpLikeBtn);
            _rpNowPlayingPanel.Children.Add(titleRow);

            Border aboutCard = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12) };
            aboutCard.Tag = "rp-card";
            StackPanel aboutStack = new StackPanel();
            TextBlock aboutHdr = new TextBlock { Text = "About", FontFamily = ThemePalette.BodyFont, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };
            aboutHdr.Tag = "rp-card-hdr";
            _rpAboutText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            _rpListenersText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold };
            aboutStack.Children.Add(aboutHdr);
            aboutStack.Children.Add(_rpAboutText);
            aboutStack.Children.Add(_rpListenersText);
            aboutCard.Child = aboutStack;
            _rpNowPlayingPanel.Children.Add(aboutCard);

            Border creditsCard = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12) };
            creditsCard.Tag = "rp-card";
            StackPanel credStack = new StackPanel();
            TextBlock credHdr = new TextBlock { Text = "Track Info", FontFamily = ThemePalette.BodyFont, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
            credHdr.Tag = "rp-card-hdr";
            credStack.Children.Add(credHdr);

            Grid engRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            engRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            engRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock engLbl = new TextBlock { Text = "Engine", FontFamily = ThemePalette.BodyFont, FontSize = 12 };
            engLbl.Tag = "rp-sub-lbl";
            _rpEngineerText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 145 };
            Grid.SetColumn(engLbl, 0);
            Grid.SetColumn(_rpEngineerText, 1);
            engRow.Children.Add(engLbl);
            engRow.Children.Add(_rpEngineerText);
            credStack.Children.Add(engRow);

            Grid outRow = new Grid();
            outRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock outLbl = new TextBlock { Text = "Audio Output", FontFamily = ThemePalette.BodyFont, FontSize = 12 };
            outLbl.Tag = "rp-sub-lbl";
            _rpOutputPathText = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = 11 };
            Grid.SetColumn(outLbl, 0);
            Grid.SetColumn(_rpOutputPathText, 1);
            outRow.Children.Add(outLbl);
            outRow.Children.Add(_rpOutputPathText);
            credStack.Children.Add(outRow);

            creditsCard.Child = credStack;
            _rpNowPlayingPanel.Children.Add(creditsCard);

            Border nextCard = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14) };
            nextCard.Tag = "rp-card";
            StackPanel nextStack = new StackPanel();
            Grid nextHdrRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            nextHdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nextHdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock nextHdr = new TextBlock { Text = "Next in queue", FontFamily = ThemePalette.BodyFont, FontSize = 14, FontWeight = FontWeights.Bold };
            nextHdr.Tag = "rp-card-hdr";
            TextBlock openQLink = new TextBlock { Text = "Open queue", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.Bold, Cursor = Cursors.Hand };
            openQLink.Tag = "rp-open-q";
            openQLink.MouseLeftButtonUp += delegate { SwitchRightTab(RightPanelTab.Queue); };
            Grid.SetColumn(nextHdr, 0);
            Grid.SetColumn(openQLink, 1);
            nextHdrRow.Children.Add(nextHdr);
            nextHdrRow.Children.Add(openQLink);
            nextStack.Children.Add(nextHdrRow);

            _rpNextQueueHost = new StackPanel();
            nextStack.Children.Add(_rpNextQueueHost);
            nextCard.Child = nextStack;
            _rpNowPlayingPanel.Children.Add(nextCard);

            // Tab 2: Queue
            _rpQueuePanel = new StackPanel { Visibility = Visibility.Collapsed };
            _rpQueueItemsHost = new StackPanel();
            _rpQueuePanel.Children.Add(_rpQueueItemsHost);

            contentHost.Children.Add(_rpNowPlayingPanel);
            contentHost.Children.Add(_rpQueuePanel);
            sv.Content = contentHost;

            Grid.SetRow(sv, 1);
            grid.Children.Add(sv);

            pane.Child = grid;
            return pane;
        }

        private Border BuildFooterBar()
        {
            Border bar = new Border { Padding = new Thickness(16, 10, 16, 10), BorderThickness = new Thickness(0, 1, 0, 0) };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });

            // Left: Cover + Title + Artist + Like
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border coverWrap = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(4), ClipToBounds = true, Margin = new Thickness(0, 0, 12, 0), Cursor = Cursors.Hand };
            coverWrap.MouseLeftButtonUp += delegate { SwitchRightTab(RightPanelTab.NowPlaying); };
            _npCoverImg = new Image { Stretch = Stretch.UniformToFill };
            coverWrap.Child = _npCoverImg;
            left.Children.Add(coverWrap);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 200, Margin = new Thickness(0, 0, 10, 0) };
            _npTitleText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            _npArtistText = new TextBlock { FontFamily = ThemePalette.BodyFont, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) };
            meta.Children.Add(_npTitleText);
            meta.Children.Add(_npArtistText);
            left.Children.Add(meta);

            _npLikeBtn = CreateCircleIconButton(28, "Save to Liked Songs");
            _npLikeBtn.Click += delegate { ToggleTrackLike(_audio.CurrentTrack); };
            left.Children.Add(_npLikeBtn);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // Center: Transport + Progress
            StackPanel center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };

            StackPanel shuffleWrap = new StackPanel { Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            _npShuffleBtn = CreateCircleIconButton(28, "Shuffle");
            _npShuffleBtn.Click += delegate { _audio.ToggleShuffle(); };
            _npShuffleDot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 0), Visibility = Visibility.Hidden };
            shuffleWrap.Children.Add(_npShuffleBtn);
            shuffleWrap.Children.Add(_npShuffleDot);

            _npPrevBtn = CreateCircleIconButton(32, "Previous");
            _npPrevBtn.Margin = new Thickness(0, 0, 14, 4);
            _npPrevBtn.Click += delegate { _audio.Previous(); };

            _npPlayBtn = CreateCircleIconButton(34, "Play / Pause");
            _npPlayBtn.Margin = new Thickness(0, 0, 14, 4);
            _npPlayBtn.Click += delegate { _audio.TogglePlay(); };

            _npNextBtn = CreateCircleIconButton(32, "Next");
            _npNextBtn.Margin = new Thickness(0, 0, 14, 4);
            _npNextBtn.Click += delegate { _audio.Next(); };

            StackPanel repeatWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _npRepeatBtn = CreateCircleIconButton(28, "Repeat");
            _npRepeatBtn.Click += delegate { _audio.CycleRepeat(); };
            _npRepeatDot = new Border { Width = 4, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 0), Visibility = Visibility.Hidden };
            repeatWrap.Children.Add(_npRepeatBtn);
            repeatWrap.Children.Add(_npRepeatDot);

            btns.Children.Add(shuffleWrap);
            btns.Children.Add(_npPrevBtn);
            btns.Children.Add(_npPlayBtn);
            btns.Children.Add(_npNextBtn);
            btns.Children.Add(repeatWrap);
            center.Children.Add(btns);

            Grid progressRow = new Grid { Width = 470 };
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _npElapsedText = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _npDurationText = new TextBlock { FontFamily = ThemePalette.MonoFont, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };

            _progressTrackGrid = new Grid { Height = 14, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
            _progressTrackGrid.ToolTip = "Click to seek · Right-click for A-B Repeat Loop";
            _progressBg = new Border { Height = 4, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center };
            _progressAbRange = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 0,
                Visibility = Visibility.Collapsed,
                Background = new SolidColorBrush(Color.FromRgb(96, 205, 255))
            };
            _progressFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Width = 0 };
            _progressTrackGrid.Children.Add(_progressBg);
            _progressTrackGrid.Children.Add(_progressAbRange);
            _progressTrackGrid.Children.Add(_progressFill);
            _progressTrackGrid.MouseEnter += delegate { _isHoveringProgress = true; _progressFill.Background = _theme.SpotifyGreen; };
            _progressTrackGrid.MouseLeave += delegate { _isHoveringProgress = false; if (!_isDraggingProgress) _progressFill.Background = _theme.TrackFill; };
            _progressTrackGrid.MouseLeftButtonDown += OnProgressMouseDown;
            _progressTrackGrid.MouseMove += OnProgressMouseMove;
            _progressTrackGrid.MouseLeftButtonUp += OnProgressMouseUp;

            ContextMenu abMenu = new ContextMenu();
            MenuItem miSetA = new MenuItem { Header = "Set Loop Start (A) at current time" };
            miSetA.Click += delegate { _audio.SetLoopA(); };
            MenuItem miSetB = new MenuItem { Header = "Set Loop End (B) at current time" };
            miSetB.Click += delegate { _audio.SetLoopB(); };
            MenuItem miClearAb = new MenuItem { Header = "Clear A-B Repeat Loop" };
            miClearAb.Click += delegate { _audio.ClearAbLoop(); };
            abMenu.Items.Add(miSetA);
            abMenu.Items.Add(miSetB);
            abMenu.Items.Add(new Separator());
            abMenu.Items.Add(miClearAb);
            _progressTrackGrid.ContextMenu = abMenu;

            Grid.SetColumn(_npElapsedText, 0);
            Grid.SetColumn(_progressTrackGrid, 1);
            Grid.SetColumn(_npDurationText, 2);
            progressRow.Children.Add(_npElapsedText);
            progressRow.Children.Add(_progressTrackGrid);
            progressRow.Children.Add(_npDurationText);
            center.Children.Add(progressRow);

            Grid.SetColumn(center, 1);
            grid.Children.Add(center);

            // Right: View Toggles + Volume
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };

            _ftNowPlayingBtn = CreateCircleIconButton(30, "Now Playing View");
            _ftNowPlayingBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftNowPlayingBtn.Click += delegate { SwitchRightTab(RightPanelTab.NowPlaying); };

            _ftLyricsBtn = CreateCircleIconButton(30, "Lyrics (YouTube Music)");
            _ftLyricsBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftLyricsBtn.Click += delegate { ToggleLyricsCenter(); };

            _ftQueueBtn = CreateCircleIconButton(30, "Queue");
            _ftQueueBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftQueueBtn.Click += delegate { SwitchRightTab(RightPanelTab.Queue); };

            _ftSoundBtn = CreateCircleIconButton(30, "10-Band EQ, Speed, SponsorBlock & Services");
            _ftSoundBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftSoundBtn.Click += delegate { OpenSoundEqWindow(); };

            _ftDownloadBtn = CreateCircleIconButton(30, "Save Track Offline (.m4a + Synced Lyrics)");
            _ftDownloadBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftDownloadBtn.Click += delegate { if (_audio.CurrentTrack != null) DownloadTrackForOffline(_audio.CurrentTrack); };

            _ftNotchBtn = CreateCircleIconButton(30, "Toggle Dynamic Notch Island (Right-click to expand)");
            _ftNotchBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftNotchBtn.Click += delegate { ToggleNotchEnabled(); };
            _ftNotchBtn.MouseRightButtonUp += delegate
            {
                if (!_settings.NotchEnabled) ToggleNotchEnabled();
                if (_notchWindow != null) _notchWindow.ToggleExpand();
            };

            _ftMiniPlayerBtn = CreateCircleIconButton(30, "Open Floating Mini Player (Ctrl+M)");
            _ftMiniPlayerBtn.Margin = new Thickness(0, 0, 4, 0);
            _ftMiniPlayerBtn.Click += delegate { ToggleMiniPlayer(); };

            _ftAmbientBtn = CreateCircleIconButton(30, "Toggle Lumn Ambient Edge Lighting (Right-click to customize)");
            _ftAmbientBtn.Margin = new Thickness(0, 0, 10, 0);
            _ftAmbientBtn.Click += delegate
            {
                _ambientController.Toggle();
                ShowToast(_ambientController.IsActive
                    ? "Lumn Ambient Glow active (Right-click for customizer)"
                    : "Lumn Ambient Glow off");
            };
            _ftAmbientBtn.MouseRightButtonUp += delegate
            {
                OpenAmbientCustomizer();
            };

            _volumeMuteBtn = CreateCircleIconButton(28, "Mute");
            _volumeMuteBtn.Margin = new Thickness(0, 0, 6, 0);
            _volumeMuteBtn.Click += delegate { _audio.ToggleMute(); };

            _volumeTrackGrid = new Grid { Width = 94, Height = 14, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
            _volumeBg = new Border { Height = 4, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center };
            _volumeFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Width = 70 };
            _volumeTrackGrid.Children.Add(_volumeBg);
            _volumeTrackGrid.Children.Add(_volumeFill);
            _volumeTrackGrid.MouseEnter += delegate { _isHoveringVolume = true; _volumeFill.Background = _theme.SpotifyGreen; };
            _volumeTrackGrid.MouseLeave += delegate { _isHoveringVolume = false; if (!_isDraggingVolume) _volumeFill.Background = _theme.TrackFill; };
            _volumeTrackGrid.MouseLeftButtonDown += OnVolumeMouseDown;
            _volumeTrackGrid.MouseMove += OnVolumeMouseMove;
            _volumeTrackGrid.MouseLeftButtonUp += OnVolumeMouseUp;

            right.Children.Add(_ftNowPlayingBtn);
            right.Children.Add(_ftLyricsBtn);
            right.Children.Add(_ftQueueBtn);
            right.Children.Add(_ftSoundBtn);
            right.Children.Add(_ftDownloadBtn);
            right.Children.Add(_ftNotchBtn);
            right.Children.Add(_ftMiniPlayerBtn);
            right.Children.Add(_ftAmbientBtn);
            right.Children.Add(_volumeMuteBtn);
            right.Children.Add(_volumeTrackGrid);

            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            bar.Child = grid;
            return bar;
        }

        private Border BuildSettingsModalOverlay()
        {
            Border overlay = new Border { Visibility = Visibility.Collapsed };
            overlay.Tag = "modal-scrim";
            overlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == overlay) overlay.Visibility = Visibility.Collapsed;
            };

            Border card = new Border
            {
                Width = 500,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            card.Tag = "modal-card";

            StackPanel stack = new StackPanel();

            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock title = new TextBlock
            {
                Text = "YouTube Music (ytmusicapi)",
                FontFamily = ThemePalette.HeadlineFont,
                FontSize = 22,
                FontWeight = FontWeights.Bold
            };
            title.Tag = "modal-title";
            Button closeModal = CreateCircleIconButton(30, "Close");
            closeModal.Tag = "modal-close";
            closeModal.Click += delegate { overlay.Visibility = Visibility.Collapsed; };
            Grid.SetColumn(title, 0);
            Grid.SetColumn(closeModal, 1);
            hdr.Children.Add(title);
            hdr.Children.Add(closeModal);
            stack.Children.Add(hdr);

            TextBlock desc = new TextBlock
            {
                Text = "Powered directly by the sigma67/ytmusicapi YouTube Music Innertube protocol (Home, Charts, Moods, Search, Watch Radio, Synced Lyrics, Albums, Artists, and audio/mp4 streaming).",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            };
            desc.Tag = "modal-sub";
            stack.Children.Add(desc);

            TextBlock regLbl = new TextBlock
            {
                Text = "Charts & Home Region (gl)",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            regLbl.Tag = "modal-title";
            stack.Children.Add(regLbl);

            _regionCombo = new ComboBox { Margin = new Thickness(0, 0, 0, 14), Padding = new Thickness(8, 6, 8, 6) };
            string[] regions = new string[] { "ZZ (Global)", "US (United States)", "IN (India)", "GB (United Kingdom)", "JP (Japan)", "KR (South Korea)", "DE (Germany)", "BR (Brazil)", "CA (Canada)", "AU (Australia)", "FR (France)", "ES (Spain)" };
            for (int i = 0; i < regions.Length; i++) _regionCombo.Items.Add(regions[i]);
            stack.Children.Add(_regionCombo);

            TextBlock repoLink = new TextBlock
            {
                Text = "Repository: https://github.com/sigma67/ytmusicapi",
                FontFamily = ThemePalette.MonoFont,
                FontSize = 11,
                TextDecorations = TextDecorations.Underline,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 14)
            };
            repoLink.Tag = "modal-link";
            repoLink.MouseLeftButtonUp += delegate
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/sigma67/ytmusicapi") { UseShellExecute = true }); }
                catch { }
            };
            stack.Children.Add(repoLink);

            _ytmTestResultText = new TextBlock
            {
                Text = "Click 'Test ytmusicapi' to verify Innertube endpoints & stream playback.",
                FontFamily = ThemePalette.MonoFont,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            };
            _ytmTestResultText.Tag = "modal-sub";
            stack.Children.Add(_ytmTestResultText);

            StackPanel btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button testBtn = new Button
            {
                Padding = new Thickness(14, 7, 14, 7),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                FontWeight = FontWeights.SemiBold,
                Content = "Test ytmusicapi"
            };
            testBtn.Tag = "modal-sec-btn";
            testBtn.Template = CreateRoundedButtonTemplate(999);
            testBtn.Click += delegate { RunYtmTest(); };

            Button saveBtn = new Button
            {
                Padding = new Thickness(18, 7, 18, 7),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FontWeight = FontWeights.Bold,
                Content = "Apply & Refresh"
            };
            saveBtn.Tag = "modal-pri-btn";
            saveBtn.Template = CreateRoundedButtonTemplate(999);
            saveBtn.Click += delegate
            {
                string sel = _regionCombo.SelectedItem as string;
                if (!string.IsNullOrEmpty(sel) && sel.Length >= 2)
                {
                    _settings.RegionCode = sel.Substring(0, 2);
                }
                _settings.Save();
                overlay.Visibility = Visibility.Collapsed;
                LoadYouTubeMusicHomeAsync();
                if (_feedCategory == FeedCategory.Charts) LoadChartsAsync();
                ShowToast("Region set to " + _settings.RegionCode + " — refreshing YouTube Music");
            };

            btnRow.Children.Add(testBtn);
            btnRow.Children.Add(saveBtn);
            stack.Children.Add(btnRow);

            card.Child = stack;
            overlay.Child = card;
            return overlay;
        }

        private void OpenSettingsModal()
        {
            for (int i = 0; i < _regionCombo.Items.Count; i++)
            {
                string item = _regionCombo.Items[i] as string;
                if (item != null && item.StartsWith(_settings.RegionCode))
                {
                    _regionCombo.SelectedIndex = i;
                    break;
                }
            }
            if (_regionCombo.SelectedIndex < 0) _regionCombo.SelectedIndex = 0;
            _settingsModalOverlay.Visibility = Visibility.Visible;
            RefreshModalTheme();
        }

        private void RunYtmTest()
        {
            _ytmTestResultText.Text = "Testing YouTube Music Innertube (visitor ID, home, search, audio/mp4)...";
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string summary = YtMusicClient.TestConnectivity(region, lang);
                Dispatcher.BeginInvoke(new Action(delegate { _ytmTestResultText.Text = summary; }));
            });
        }

        // -----------------------------------------------------------------
        // YOUTUBE MUSIC DATA LOADING & NAVIGATION
        // -----------------------------------------------------------------
        private void NavigateHome()
        {
            ExitLyricsCenter();
            _activeDetail = null;
            _detailBackStack.Clear();
            _searchBox.Text = string.Empty;
            _suggestPopupOverlay.Visibility = Visibility.Collapsed;
            _feedCategory = FeedCategory.Home;
            RefreshHeaderTheme();
            RenderCategoryPills();
            RenderCenterFeed();
            LoadYouTubeMusicHomeAsync();
            LoadPersonalizedHomeAsync(null);
        }

        private void NavigateBack()
        {
            if (_isLyricsCenterOpen)
            {
                ExitLyricsCenter();
                return;
            }
            if (_detailBackStack.Count > 0)
            {
                _activeDetail = _detailBackStack.Pop();
                RefreshHeaderTheme();
                RenderCenterFeed();
            }
            else if (_activeDetail != null)
            {
                _activeDetail = null;
                RefreshHeaderTheme();
                RenderCenterFeed();
            }
            else if (!string.IsNullOrEmpty(_searchQuery))
            {
                _searchBox.Text = string.Empty;
            }
        }

        private void LoadYouTubeMusicHomeAsync()
        {
            int request = ++_homeRequestSeq;
            _isLoadingFeed = true;
            RenderCenterFeed();

            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtHomeSection> sections = YtMusicClient.GetHome(region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (request != _homeRequestSeq) return;
                    _isLoadingFeed = false;
                    SyncLikedFlags(sections);
                    _homeSections.Clear();
                    _homeSections.AddRange(sections);

                    List<TrackItem> playable = CollectPlayableTracks(sections);
                    if (playable.Count > 0)
                    {
                        List<TrackItem> combined = new List<TrackItem>();
                        combined.AddRange(playable);
                        combined.AddRange(_catalog);
                        if (_audio.CurrentTrack == null)
                        {
                            _audio.ReplaceQueue(combined);
                        }
                        else if (_audio.Queue.Count <= _catalog.Count)
                        {
                            _audio.ReplaceQueue(combined);
                        }
                    }

                    RebuildLibraryEntries();
                    RenderLibraryList();
                    RenderCenterFeed();
                    RenderRightPanel();
                    RefreshHeaderTheme();
                }));
            });
        }

        private void LoadChartsAsync()
        {
            _isLoadingFeed = true;
            RenderCenterFeed();
            string region = "ZZ"; // YouTube Music global chart selector.
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtHomeSection> sections = YtMusicClient.GetCharts(region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingFeed = false;
                    _chartSections.Clear();
                    for (int i = 0; i < sections.Count; i++)
                    {
                        YtHomeSection section = sections[i];
                        string title = section == null || section.Title == null ? "" : section.Title.ToLowerInvariant();
                        if (title.Contains("song") && !IsSongMixSection(section))
                            _chartSections.Add(section);
                    }
                    if (_chartSections.Count == 0) _chartSections.AddRange(sections);
                    RenderCenterFeed();
                }));
            });
        }

        private void LoadMoodsAsync()
        {
            if (_moodCategories.Count > 0)
            {
                RenderCenterFeed();
                return;
            }
            _isLoadingFeed = true;
            RenderCenterFeed();
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtMoodCategory> cats = YtMusicClient.GetMoodCategories(region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingFeed = false;
                    _moodCategories.Clear();
                    _moodCategories.AddRange(cats);
                    RenderCenterFeed();
                }));
            });
        }

        private void LoadMoodPlaylistsAsync(YtMoodCategory mood)
        {
            _selectedMood = mood;
            _isLoadingFeed = true;
            RenderCenterFeed();
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtHomeSection> sections = YtMusicClient.GetMoodPlaylists(mood.Params, region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingFeed = false;
                    _moodResults.Clear();
                    _moodResults.AddRange(sections);
                    RenderCenterFeed();
                }));
            });
        }

        private void OpenDetailPage(TrackItem item)
        {
            if (item == null) return;
            if (!string.IsNullOrEmpty(item.VideoId) && item.ResultType != "album" && item.ResultType != "playlist" && item.ResultType != "artist")
            {
                PlayTrackAndLoadWatchLyrics(item);
                return;
            }

            if (string.IsNullOrEmpty(item.BrowseId) && string.IsNullOrEmpty(item.PlaylistId))
            {
                return;
            }

            if (_activeDetail != null) _detailBackStack.Push(_activeDetail);
            _isLoadingDetail = true;
            _activeDetail = new YtDetailPage
            {
                Title = item.Title,
                Subtitle = item.Artist,
                ArtworkUrl = item.ArtworkUrl,
                Tracks = new List<TrackItem>(),
                Sections = new List<YtHomeSection>()
            };
            RefreshHeaderTheme();
            RenderCenterFeed();

            string browseId = item.BrowseId;
            string playlistId = item.PlaylistId;
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                YtDetailPage page = YtMusicClient.GetDetailPage(browseId, playlistId, region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingDetail = false;
                    if (page != null)
                    {
                        SyncLikedFlags(page.Tracks);
                        SyncLikedFlags(page.Sections);
                        _activeDetail = page;
                    }
                    RenderCenterFeed();
                }));
            });
        }

        private static string TrackIdentityKey(TrackItem t)
        {
            if (t == null) return string.Empty;
            if (!string.IsNullOrEmpty(t.VideoId)) return "yt:" + t.VideoId;
            if (!string.IsNullOrEmpty(t.Id)) return "id:" + t.Id;
            return "txt:" + (t.Title ?? "").Trim().ToLowerInvariant() + "|" + (t.Artist ?? "").Trim().ToLowerInvariant();
        }

        private bool IsTrackLiked(TrackItem t)
        {
            string k = TrackIdentityKey(t);
            if (string.IsNullOrEmpty(k)) return false;
            for (int i = 0; i < _likedTracks.Count; i++)
            {
                if (TrackIdentityKey(_likedTracks[i]) == k) return true;
            }
            return false;
        }

        private void SyncLikedFlags(IEnumerable<TrackItem> list)
        {
            if (list == null) return;
            foreach (TrackItem t in list)
            {
                if (t == null) continue;
                t.IsLiked = IsTrackLiked(t);
            }
        }

        private void SyncLikedFlags(List<YtHomeSection> sections)
        {
            if (sections == null) return;
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i] != null) SyncLikedFlags(sections[i].Items);
            }
        }

        private void ToggleTrackLike(TrackItem track)
        {
            if (track == null) return;
            string key = TrackIdentityKey(track);
            int foundIdx = -1;
            for (int i = 0; i < _likedTracks.Count; i++)
            {
                if (TrackIdentityKey(_likedTracks[i]) == key)
                {
                    foundIdx = i;
                    break;
                }
            }

            bool nowLiked;
            if (foundIdx >= 0)
            {
                _likedTracks.RemoveAt(foundIdx);
                nowLiked = false;
            }
            else
            {
                track.IsLiked = true;
                _likedTracks.Insert(0, track);
                nowLiked = true;
            }

            track.IsLiked = nowLiked;
            if (_audio.CurrentTrack != null && TrackIdentityKey(_audio.CurrentTrack) == key)
            {
                _audio.CurrentTrack.IsLiked = nowLiked;
            }
            SyncLikedFlags(_audio.Queue);
            SyncLikedFlags(_catalog);
            SyncLikedFlags(_homeSections);
            SyncLikedFlags(_searchSections);
            SyncLikedFlags(_personalizedHomeSections);
            if (_activeDetail != null) SyncLikedFlags(_activeDetail.Tracks);

            AppSettings.SaveLikedTracks(_likedTracks);

            if (_activeDetail != null && _activeDetail.BrowseId == "SONORA_LIKED")
            {
                _activeDetail.Subtitle = string.Format("Saved Favorites · {0} songs", _likedTracks.Count);
                _activeDetail.Tracks = new List<TrackItem>(_likedTracks);
            }

            RebuildLibraryEntries();
            RenderLibraryList();
            RenderRightPanel();
            RefreshTransportBar();
            if (!_isLyricsCenterOpen && (_activeDetail != null || !string.IsNullOrEmpty(_searchQuery)))
            {
                RenderCenterFeed();
            }

            ShowToast(nowLiked
                ? string.Format("Saved to Liked Songs ({0})", _likedTracks.Count)
                : "Removed from Liked Songs");
            LoadPersonalizedHomeAsync(null);
        }

        private void OpenLikedSongsPage()
        {
            ExitLyricsCenter();
            _searchQuery = string.Empty;
            if (_searchBox != null && _searchBox.Text.Length > 0) _searchBox.Text = string.Empty;
            if (_activeDetail != null && _activeDetail.BrowseId != "SONORA_LIKED")
            {
                _detailBackStack.Push(_activeDetail);
            }

            SyncLikedFlags(_likedTracks);
            // Keep automatic next/previous playback scoped to this playlist.
            _audio.ReplaceQueue(new List<TrackItem>(_likedTracks));
            _activeDetail = new YtDetailPage
            {
                BrowseId = "SONORA_LIKED",
                Kind = "playlist",
                Title = "Liked Songs",
                Subtitle = _likedTracks.Count > 0
                    ? string.Format("Saved Favorites · {0} songs", _likedTracks.Count)
                    : "Click the heart icon on any song to save it here",
                ArtworkUrl = _likedTracks.Count > 0 ? _likedTracks[0].ArtworkUrl : null,
                Tracks = new List<TrackItem>(_likedTracks),
                Sections = new List<YtHomeSection>()
            };
            RefreshHeaderTheme();
            RenderCenterFeed();
        }

        private void ShowRecentSearchMemorySuggestions()
        {
            _suggestItemsHost.Children.Clear();
            List<string> hist = _settings.SearchHistory;
            if (hist == null || hist.Count == 0)
            {
                _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                return;
            }

            _suggestPopupOverlay.Background = _theme.ElevatedBg;
            _suggestPopupOverlay.BorderBrush = _theme.FocusBorder;

            _suggestItemsHost.Children.Add(new TextBlock
            {
                Text = "Recent Searches (Memory)",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurfaceVariant,
                Margin = new Thickness(10, 4, 10, 4)
            });

            for (int i = 0; i < hist.Count && i < 6; i++)
            {
                string remembered = hist[i];
                Border row = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 7, 10, 7),
                    Cursor = Cursors.Hand
                };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                Border ico = new Border { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                ico.Child = Icons.Create("history", _theme.SpotifyGreen, 15);
                TextBlock txt = new TextBlock
                {
                    Text = remembered,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    Foreground = _theme.OnSurface,
                    VerticalAlignment = VerticalAlignment.Center
                };
                sp.Children.Add(ico);
                sp.Children.Add(txt);
                row.Child = sp;

                row.MouseEnter += delegate { row.Background = _theme.HoverBg; };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
                row.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                    _searchBox.Text = remembered;
                    _searchDebounce.Stop();
                    ExecuteSearchNow(remembered);
                };
                _suggestItemsHost.Children.Add(row);
            }
            _suggestPopupOverlay.Visibility = Visibility.Visible;
        }

        private void LoadPersonalizedHomeAsync(string overrideSeed)
        {
            string seed = overrideSeed;
            if (string.IsNullOrEmpty(seed) && _settings.SearchHistory != null && _settings.SearchHistory.Count > 0)
            {
                seed = _settings.SearchHistory[0];
            }
            if (string.IsNullOrEmpty(seed) && _likedTracks.Count > 0)
            {
                seed = !string.IsNullOrEmpty(_likedTracks[0].Artist) ? _likedTracks[0].Artist : _likedTracks[0].Title;
            }
            if (string.IsNullOrEmpty(seed)) return;

            int seq = ++_personalizedRequestSeq;
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtHomeSection> songRes = YtMusicClient.Search(seed, YtSearchFilter.Songs, region, lang);
                List<YtHomeSection> artistRes = YtMusicClient.Search(seed, YtSearchFilter.Artists, region, lang);
                List<YtHomeSection> albumRes = YtMusicClient.Search(seed, YtSearchFilter.Albums, region, lang);
                List<YtHomeSection> playlistRes = YtMusicClient.Search(seed, YtSearchFilter.Playlists, region, lang);

                List<YtHomeSection> built = new List<YtHomeSection>();
                List<TrackItem> recSongs = CollectFirstItems(songRes, 8);
                if (recSongs.Count > 0)
                {
                    built.Add(new YtHomeSection { Title = string.Format("Suggested Songs Based on \"{0}\"", seed), Items = recSongs });
                }
                List<TrackItem> recArtists = CollectFirstItems(artistRes, 8);
                if (recArtists.Count > 0)
                {
                    built.Add(new YtHomeSection { Title = "Suggested Artists For You", Items = recArtists });
                }
                List<TrackItem> recAlbums = CollectFirstItems(albumRes, 8);
                if (recAlbums.Count > 0)
                {
                    built.Add(new YtHomeSection { Title = "Suggested Albums For You", Items = recAlbums });
                }
                List<TrackItem> recPlaylists = CollectFirstItems(playlistRes, 8);
                if (recPlaylists.Count > 0)
                {
                    built.Add(new YtHomeSection { Title = "Recommended Playlists", Items = recPlaylists });
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (seq != _personalizedRequestSeq) return;
                    SyncLikedFlags(built);
                    _personalizedHomeSections.Clear();
                    _personalizedHomeSections.AddRange(built);
                    if (!_isLyricsCenterOpen && string.IsNullOrEmpty(_searchQuery) && _activeDetail == null && _feedCategory == FeedCategory.Home)
                    {
                        RenderCenterFeed();
                    }
                }));
            });
        }

        private static List<TrackItem> CollectFirstItems(List<YtHomeSection> sections, int limit)
        {
            List<TrackItem> result = new List<TrackItem>();
            HashSet<string> seen = new HashSet<string>();
            if (sections == null) return result;
            for (int s = 0; s < sections.Count && result.Count < limit; s++)
            {
                List<TrackItem> items = sections[s].Items;
                if (items == null) continue;
                for (int i = 0; i < items.Count && result.Count < limit; i++)
                {
                    TrackItem t = items[i];
                    if (t == null) continue;
                    string key = TrackIdentityKey(t);
                    if (!string.IsNullOrEmpty(key) && seen.Contains(key)) continue;
                    if (!string.IsNullOrEmpty(key)) seen.Add(key);
                    result.Add(t);
                }
            }
            return result;
        }

        private void OnSuggestDebounceTick(object sender, EventArgs e)
        {
            _suggestDebounce.Stop();
            string q = _searchQuery;
            if (string.IsNullOrEmpty(q) || !_searchBox.IsKeyboardFocusWithin) return;

            int seq = ++_suggestRequestSeq;
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> suggestions = YtMusicClient.GetSearchSuggestions(q, region, lang);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (seq != _suggestRequestSeq || !_searchBox.IsKeyboardFocusWithin) return;
                    _searchSuggestions.Clear();
                    _searchSuggestions.AddRange(suggestions);
                    RenderSearchSuggestions();
                }));
            });
        }

        private void RenderSearchSuggestions()
        {
            _suggestItemsHost.Children.Clear();
            string qLower = _searchQuery != null ? _searchQuery.ToLowerInvariant() : "";

            List<string> combined = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<bool> isFromMemory = new List<bool>();

            if (_settings.SearchHistory != null)
            {
                for (int i = 0; i < _settings.SearchHistory.Count && combined.Count < 3; i++)
                {
                    string h = _settings.SearchHistory[i];
                    if (string.IsNullOrEmpty(qLower) || h.ToLowerInvariant().Contains(qLower))
                    {
                        if (seen.Add(h))
                        {
                            combined.Add(h);
                            isFromMemory.Add(true);
                        }
                    }
                }
            }

            for (int i = 0; i < _searchSuggestions.Count && combined.Count < 7; i++)
            {
                string s = _searchSuggestions[i];
                if (seen.Add(s))
                {
                    combined.Add(s);
                    isFromMemory.Add(false);
                }
            }

            if (combined.Count == 0)
            {
                _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                return;
            }

            _suggestPopupOverlay.Background = _theme.ElevatedBg;
            _suggestPopupOverlay.BorderBrush = _theme.FocusBorder;

            for (int i = 0; i < combined.Count; i++)
            {
                string suggestion = combined[i];
                bool mem = isFromMemory[i];
                Border row = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 7, 10, 7),
                    Cursor = Cursors.Hand
                };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                Border ico = new Border { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                ico.Child = Icons.Create(mem ? "history" : "search", mem ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 15);
                TextBlock txt = new TextBlock
                {
                    Text = suggestion,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    Foreground = _theme.OnSurface,
                    VerticalAlignment = VerticalAlignment.Center
                };
                sp.Children.Add(ico);
                sp.Children.Add(txt);
                row.Child = sp;

                row.MouseEnter += delegate { row.Background = _theme.HoverBg; };
                row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
                row.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                    _searchBox.Text = suggestion;
                    _searchDebounce.Stop();
                    ExecuteSearchNow(suggestion);
                };
                _suggestItemsHost.Children.Add(row);
            }
            _suggestPopupOverlay.Visibility = Visibility.Visible;
        }

        private void OnSearchDebounceTick(object sender, EventArgs e)
        {
            _searchDebounce.Stop();
            ExecuteSearchNow(_searchQuery);
        }

        private void ExecuteSearchNow(string q)
        {
            if (string.IsNullOrEmpty(q)) return;

            _settings.RecordSearch(q);
            int seq = ++_searchRequestSeq;
            _isSearchingRemote = true;
            _activeDetail = null;
            RenderCenterFeed();

            YtSearchFilter filter = _searchFilter;
            string region = _settings.RegionCode;
            string lang = _settings.LanguageCode;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<YtHomeSection> results = new List<YtHomeSection>();
                if (filter == YtSearchFilter.All)
                {
                    List<YtHomeSection> allSec = null;
                    List<YtHomeSection> songsSec = null;
                    List<YtHomeSection> artistsSec = null;
                    List<YtHomeSection> albumsSec = null;
                    List<YtHomeSection> playlistsSec = null;

                    int remaining = 5;
                    ManualResetEvent done = new ManualResetEvent(false);

                    ThreadPool.QueueUserWorkItem(delegate { try { allSec = YtMusicClient.Search(q, YtSearchFilter.All, region, lang); } catch { } finally { if (Interlocked.Decrement(ref remaining) == 0) done.Set(); } });
                    ThreadPool.QueueUserWorkItem(delegate { try { songsSec = YtMusicClient.Search(q, YtSearchFilter.Songs, region, lang); } catch { } finally { if (Interlocked.Decrement(ref remaining) == 0) done.Set(); } });
                    ThreadPool.QueueUserWorkItem(delegate { try { artistsSec = YtMusicClient.Search(q, YtSearchFilter.Artists, region, lang); } catch { } finally { if (Interlocked.Decrement(ref remaining) == 0) done.Set(); } });
                    ThreadPool.QueueUserWorkItem(delegate { try { albumsSec = YtMusicClient.Search(q, YtSearchFilter.Albums, region, lang); } catch { } finally { if (Interlocked.Decrement(ref remaining) == 0) done.Set(); } });
                    ThreadPool.QueueUserWorkItem(delegate { try { playlistsSec = YtMusicClient.Search(q, YtSearchFilter.Playlists, region, lang); } catch { } finally { if (Interlocked.Decrement(ref remaining) == 0) done.Set(); } });

                    done.WaitOne(5500);

                    HashSet<string> seenSongs = new HashSet<string>();
                    List<TrackItem> primarySongs = new List<TrackItem>();
                    if (allSec != null)
                    {
                        for (int i = 0; i < allSec.Count; i++)
                        {
                            List<TrackItem> list = allSec[i].Items;
                            if (list == null) continue;
                            for (int j = 0; j < list.Count; j++)
                            {
                                TrackItem t = list[j];
                                if (!string.IsNullOrEmpty(t.VideoId) && seenSongs.Add(t.VideoId)) primarySongs.Add(t);
                            }
                        }
                    }
                    if (songsSec != null)
                    {
                        List<TrackItem> extraSongs = CollectFirstItems(songsSec, 14);
                        for (int j = 0; j < extraSongs.Count; j++)
                        {
                            TrackItem t = extraSongs[j];
                            if (!string.IsNullOrEmpty(t.VideoId) && seenSongs.Add(t.VideoId)) primarySongs.Add(t);
                        }
                    }

                    // Also fetch similar / radio tracks from the top search hit so more related songs appear!
                    List<TrackItem> similarSongs = new List<TrackItem>();
                    if (primarySongs.Count > 0 && !string.IsNullOrEmpty(primarySongs[0].VideoId))
                    {
                        try
                        {
                            WatchPlaylistResult radio = YtMusicClient.GetWatchPlaylist(primarySongs[0].VideoId, primarySongs[0].PlaylistId, region, lang);
                            if (radio != null && radio.Tracks != null)
                            {
                                for (int r = 0; r < radio.Tracks.Count && similarSongs.Count < 10; r++)
                                {
                                    TrackItem rt = radio.Tracks[r];
                                    if (rt != null && !string.IsNullOrEmpty(rt.VideoId) && seenSongs.Add(rt.VideoId))
                                    {
                                        similarSongs.Add(rt);
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    if (primarySongs.Count > 0) results.Add(new YtHomeSection { Title = string.Format("Songs Matching \"{0}\"", q), Items = primarySongs });
                    if (similarSongs.Count > 0) results.Add(new YtHomeSection { Title = string.Format("More Songs Related to \"{0}\"", q), Items = similarSongs });

                    List<TrackItem> artists = CollectFirstItems(artistsSec, 8);
                    if (artists.Count > 0) results.Add(new YtHomeSection { Title = string.Format("Suggested Artists for \"{0}\"", q), Items = artists });

                    List<TrackItem> albums = CollectFirstItems(albumsSec, 8);
                    if (albums.Count > 0) results.Add(new YtHomeSection { Title = string.Format("Suggested Albums for \"{0}\"", q), Items = albums });

                    List<TrackItem> playlists = CollectFirstItems(playlistsSec, 8);
                    if (playlists.Count > 0) results.Add(new YtHomeSection { Title = string.Format("Suggested Playlists for \"{0}\"", q), Items = playlists });
                }
                else
                {
                    results = YtMusicClient.Search(q, filter, region, lang);
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (seq != _searchRequestSeq) return;
                    _isSearchingRemote = false;
                    SyncLikedFlags(results);
                    _searchSections.Clear();
                    _searchSections.AddRange(results);
                    RenderCenterFeed();
                    LoadPersonalizedHomeAsync(q);
                }));
            });
        }

        private void PlayTrackAndLoadWatchLyrics(TrackItem track)
        {
            if (track == null) return;
            TrackItem offlineMatch;
            if (!string.IsNullOrEmpty(track.VideoId) && _downloadedMap.TryGetValue(track.VideoId, out offlineMatch))
            {
                if (!string.IsNullOrEmpty(offlineMatch.FilePath) && File.Exists(offlineMatch.FilePath))
                {
                    track.FilePath = offlineMatch.FilePath;
                    track.StreamUrl = offlineMatch.FilePath;
                    track.IsDownloaded = true;
                    track.OutputPath = offlineMatch.OutputPath ?? "Offline Audio";
                    if (!string.IsNullOrEmpty(offlineMatch.ArtworkUrl) && File.Exists(offlineMatch.ArtworkUrl))
                    {
                        track.ArtworkUrl = offlineMatch.ArtworkUrl;
                    }
                    if (offlineMatch.SyncedLyrics != null && offlineMatch.SyncedLyrics.Count > 0)
                    {
                        track.SyncedLyrics = new List<SyncedLyricLine>(offlineMatch.SyncedLyrics);
                        track.LyricsLines = offlineMatch.LyricsLines;
                        track.LyricsLoaded = true;
                        track.LyricsSource = offlineMatch.LyricsSource ?? "Offline LRC";
                        track.ActiveLyricsProviderKey = offlineMatch.ActiveLyricsProviderKey ?? "offline_lrc";
                    }
                }
            }
            _audio.AddTrackToQueue(track, true);
        }

        private bool IsCurrentSong(TrackItem track, int request)
        {
            return request == _songRequest && ReferenceEquals(track, _audio.CurrentTrack);
        }

        private void PublishLyrics(TrackItem track, int request, List<LyricSourceData> sources)
        {
            if (!IsCurrentSong(track, request) || track.LyricsSource == "Local LRC" || track.IsDownloaded && track.SyncedLyrics != null) return;
            var before = track.SyncedLyrics;
            var plain = track.LyricsLines;
            track.LyricsSources = BetterLyricsService.MergeSources(track.LyricsSources, sources);
            BetterLyricsService.ApplyPreferredSource(track, _settings);
            if (before == track.SyncedLyrics && plain == track.LyricsLines) return;
            _cachedLyricsKey = null;
            if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
            TriggerTranslationsForCurrentTrack();
        }

        private async Task LoadWatchAsync(TrackItem track, int request)
        {
            string region = _settings.RegionCode, lang = _settings.LanguageCode;
            var watch = await Task.Run(() => YtMusicClient.GetWatchPlaylist(track.VideoId, track.PlaylistId, region, lang));
            if (!IsCurrentSong(track, request)) return;
            if (!string.IsNullOrEmpty(watch.LyricsBrowseId)) track.LyricsBrowseId = watch.LyricsBrowseId;
            if (!string.IsNullOrEmpty(watch.RelatedBrowseId)) track.RelatedBrowseId = watch.RelatedBrowseId;
            if (watch.Tracks != null)
            {
                var related = new List<TrackItem>();
                for (int i = 0; i < watch.Tracks.Count && i < 15; i++)
                {
                    var item = watch.Tracks[i];
                    if (item.VideoId != track.VideoId) related.Add(item);
                    else if (track.Duration <= TimeSpan.Zero && item.Duration > TimeSpan.Zero) track.Duration = item.Duration;
                }
                _audio.AppendRelated(related);
                ScheduleNextLyrics();
            }
            if (string.IsNullOrEmpty(track.LyricsBrowseId) || track.LyricsSource == "Local LRC" ||
                track.LyricsSources != null && track.LyricsSources.Exists(s => s.ProviderKey == "yt-lyrics")) return;
            // The legacy YTM parser mutates its input. Keep it away from the playing track.
            var result = new TrackItem { VideoId = track.VideoId, LyricsBrowseId = track.LyricsBrowseId };
            await Task.Run(() => YtMusicClient.FetchLyricsFromYtm(result, region, lang));
            var src = BetterLyricsService.YouTubeSource(result);
            if (src != null) PublishLyrics(track, request, new List<LyricSourceData> { src });
        }

        private async void LoadWatchAndLyricsAsync(TrackItem track)
        {
            int request = ++_songRequest;
            _prefetchTarget = null;
            _cachedLyricsKey = null;
            if (track == null || string.IsNullOrEmpty(track.VideoId)) return;
            ScheduleNextLyrics();
            BetterLyricsService.UpdateDiscordPresenceAsync(track, _audio.IsPlaying, _audio.CurrentPosition, _audio.CurrentDuration, _settings.DiscordRpcEnabled);
            if (_settings.SponsorBlockEnabled) LoadSponsorAsync(track, request);
            bool skipLyrics = track.LyricsSource == "Local LRC" || (track.IsDownloaded && track.SyncedLyrics != null);
            Task watchTask = LoadWatchAsync(track, request);
            try
            {
                if (skipLyrics)
                {
                    await watchTask;
                }
                else
                {
                    var network = BetterLyricsService.FetchSourcesAsync(track, _settings.NetEaseLyricsEnabled, sources =>
                    {
                        Dispatcher.BeginInvoke(new Action(() => PublishLyrics(track, request, sources)));
                    });
                    await Task.WhenAll(network, watchTask);
                }
            }
            catch (Exception ex) { Debug.WriteLine("Song loading: " + ex.Message); }
            if (!IsCurrentSong(track, request)) return;
            track.LyricsLoaded = true;
            track.LyricsMultiSourceLoaded = true;
            if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
            RenderRightPanel();
        }

        private async void LoadSponsorAsync(TrackItem track, int request)
        {
            try
            {
                var segments = await Task.Run(() => BetterLyricsService.FetchSponsorSegments(track.VideoId));
                if (IsCurrentSong(track, request)) _audio.SetSponsorSegments(track.VideoId, segments);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private async void ScheduleNextLyrics()
        {
            TrackItem next = _audio.NextInOrder;
            if (next == null || next == _prefetchTarget || next == _audio.CurrentTrack || next.LyricsLoaded ||
                string.IsNullOrEmpty(next.VideoId) || next.IsDownloaded || next.SyncedLyrics != null) return;
            _prefetchTarget = next;
            int request = _songRequest;
            await Task.Delay(750);
            if (request != _songRequest) return;
            if (next != _audio.NextInOrder || next.LyricsLoaded)
            {
                if (_prefetchTarget == next) _prefetchTarget = null;
                return;
            }
            try
            {
                await BetterLyricsService.FetchSourcesAsync(next, _settings.NetEaseLyricsEnabled, sources =>
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (request != _songRequest || next != _audio.NextInOrder || next == _audio.CurrentTrack ||
                            next.LyricsSource == "Local LRC") return;
                        next.LyricsSources = BetterLyricsService.MergeSources(next.LyricsSources, sources);
                        BetterLyricsService.ApplyPreferredSource(next, _settings);
                    }));
                });
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private void TriggerTranslationsForCurrentTrack()
        {
            TrackItem current = _audio.CurrentTrack;
            if (current == null || current.SyncedLyrics == null || current.SyncedLyrics.Count == 0) return;
            if (!_settings.LyricsRomanize && !_settings.LyricsTranslate) return;

            string key = current.Id + "|" + (current.ActiveLyricsProviderKey ?? "") + "|" + (_settings.LyricsRomanize ? "1" : "0") + "|" + (_settings.LyricsTranslate ? _settings.LyricsTranslateLang : "0");
            if (key == _lastExtrasTrackKey) return;
            _lastExtrasTrackKey = key;

            BetterLyricsService.PopulateExtrasAsync(
                current,
                _settings.LyricsRomanize,
                _settings.LyricsTranslate,
                _settings.LyricsTranslateLang,
                delegate
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
                    }));
                });
        }

        private static List<TrackItem> CollectPlayableTracks(List<YtHomeSection> sections)
        {
            List<TrackItem> tracks = new List<TrackItem>();
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < sections.Count; i++)
            {
                if (IsSongMixSection(sections[i])) continue;
                List<TrackItem> items = sections[i].Items;
                if (items == null) continue;
                for (int j = 0; j < items.Count; j++)
                {
                    TrackItem t = items[j];
                    if (!string.IsNullOrEmpty(t.VideoId) && !seen.Contains(t.VideoId))
                    {
                        seen.Add(t.VideoId);
                        tracks.Add(t);
                    }
                }
            }
            return tracks;
        }

        private static bool IsSongMixSection(YtHomeSection section)
        {
            if (section == null || string.IsNullOrWhiteSpace(section.Title)) return false;
            string title = section.Title.Trim().ToLowerInvariant();
            return title.Contains("mix");
        }

        private void RebuildLibraryEntries()
        {
            _library.Clear();

            TrackItem likedTarget = _likedTracks.Count > 0 ? _likedTracks[0] : (_audio.CurrentTrack ?? (_catalog.Count > 0 ? _catalog[0] : null));
            _library.Add(new LibraryEntry
            {
                Title = "Liked Songs",
                Subtitle = string.Format("Playlist · {0} songs", _likedTracks.Count),
                Kind = LibraryFilter.Playlist,
                ArtKey = "liked",
                ArtworkUrl = _likedTracks.Count > 0 ? _likedTracks[0].ArtworkUrl : null,
                IsLikedBucket = true,
                TargetTrack = likedTarget
            });

            for (int i = 0; i < _catalog.Count; i++)
            {
                TrackItem t = _catalog[i];
                _library.Add(new LibraryEntry
                {
                    Title = t.Title,
                    Subtitle = (t.SourceName ?? "Local") + " · " + t.Artist,
                    Kind = LibraryFilter.Album,
                    ArtKey = t.ArtKey,
                    ArtworkUrl = t.ArtworkUrl,
                    TargetTrack = t
                });
            }

            HashSet<string> addedIds = new HashSet<string>();
            for (int s = 0; s < _homeSections.Count && _library.Count < 16; s++)
            {
                if (IsSongMixSection(_homeSections[s])) continue;
                List<TrackItem> items = _homeSections[s].Items;
                if (items == null) continue;
                for (int j = 0; j < items.Count && _library.Count < 16; j++)
                {
                    TrackItem t = items[j];
                    if (addedIds.Contains(t.Id)) continue;
                    addedIds.Add(t.Id);

                    LibraryFilter kind = LibraryFilter.Album;
                    if (t.ResultType == "artist") kind = LibraryFilter.Artist;
                    else if (t.ResultType == "playlist") kind = LibraryFilter.Playlist;

                    _library.Add(new LibraryEntry
                    {
                        Title = t.Title,
                        Subtitle = t.Artist,
                        Kind = kind,
                        ArtKey = t.ArtKey,
                        ArtworkUrl = t.ArtworkUrl,
                        IsCircleArt = t.ResultType == "artist",
                        TargetTrack = t
                    });
                }
            }

            List<TrackItem> offline = BetterLyricsService.LoadDownloadedTracks(_settings);
            _offlineDownloads = offline;
            _downloadedMap.Clear();
            foreach (TrackItem dl in offline)
            {
                if (!string.IsNullOrEmpty(dl.VideoId) && !_downloadedMap.ContainsKey(dl.VideoId))
                {
                    _downloadedMap[dl.VideoId] = dl;
                }
                _library.Add(new LibraryEntry
                {
                    Title = dl.Title,
                    Subtitle = "Offline · " + dl.Artist,
                    Kind = LibraryFilter.Downloads,
                    ArtKey = dl.ArtKey,
                    ArtworkUrl = dl.ArtworkUrl,
                    TargetTrack = dl
                });
            }

            for (int h = _audio.History.Count - 1; h >= 0 && h >= _audio.History.Count - 20; h--)
            {
                TrackItem ht = _audio.History[h];
                _library.Add(new LibraryEntry
                {
                    Title = ht.Title,
                    Subtitle = "Played · " + ht.Artist,
                    Kind = LibraryFilter.History,
                    ArtKey = ht.ArtKey,
                    ArtworkUrl = ht.ArtworkUrl,
                    TargetTrack = ht
                });
            }
        }

        // -----------------------------------------------------------------
        // THEME & RENDERING
        // -----------------------------------------------------------------
        private void ApplyThemeAndRefreshAll()
        {
            _rootShell.Background = _theme.ShellBg;
            _headerBar.Background = _theme.ShellBg;

            _leftPane.Background = _theme.PaneBg;
            _leftPane.BorderBrush = _theme.Divider;
            _centerPane.Background = _theme.PaneBg;
            _centerPane.BorderBrush = _theme.Divider;
            _feedTopGlow.Background = _theme.FeedTopGradient;
            _rightPane.Background = _theme.PaneBg;
            _rightPane.BorderBrush = _theme.Divider;
            _footerBar.Background = _theme.ShellBg;
            _footerBar.BorderBrush = _theme.Divider;

            if (_feedFindPill != null)
            {
                _feedFindPill.Background = _theme.ElevatedBg;
                _feedFindPill.BorderBrush = _theme.Divider;
                _feedFindBox.Foreground = _theme.OnSurface;
                _feedFindBox.CaretBrush = _theme.OnSurface;
                _feedFindHintText.Foreground = _theme.OnSurfaceVariant;
                _feedFindIconText.Foreground = _theme.OnSurfaceVariant;
            }

            _toastBanner.Background = _theme.ActivePill;
            _toastLabel.Foreground = _theme.OnActivePill;

            RefreshHeaderTheme();
            RefreshLeftPaneChrome();
            RefreshModalTheme();
            RenderLibraryFilterPills();
            RenderLibraryList();
            RenderCategoryPills();
            RenderCenterFeed();
            RenderRightPanel();
            if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
            RefreshTransportBar();
        }

        private void RefreshModalTheme()
        {
            if (_settingsModalOverlay == null) return;
            _settingsModalOverlay.Background = _theme.Scrim;

            ApplyTagActions(_settingsModalOverlay, delegate(FrameworkElement el, string tag)
            {
                if (tag == "modal-card")
                {
                    Border c = (Border)el;
                    c.Background = _theme.ElevatedBg;
                    c.BorderBrush = _theme.Divider;
                }
                else if (tag == "modal-title") ((TextBlock)el).Foreground = _theme.OnSurface;
                else if (tag == "modal-sub") ((TextBlock)el).Foreground = _theme.OnSurfaceVariant;
                else if (tag == "modal-link") ((TextBlock)el).Foreground = _theme.SpotifyGreen;
                else if (tag == "modal-close") ((Button)el).Content = Icons.Create("close", _theme.OnSurfaceVariant, 15);
                else if (tag == "modal-sec-btn")
                {
                    Button btn = (Button)el;
                    btn.Background = _theme.HoverBg;
                    btn.BorderBrush = _theme.FocusBorder;
                    btn.Foreground = _theme.OnSurface;
                }
                else if (tag == "modal-pri-btn")
                {
                    Button btn = (Button)el;
                    btn.Background = _theme.SpotifyGreen;
                    btn.Foreground = _theme.OnSpotifyGreen;
                }
            });
        }

        private void RefreshHeaderTheme()
        {
            ApplyTagActions(_headerBar, delegate(FrameworkElement el, string tag)
            {
                if (tag == "brand-circle")
                {
                    Border b = (Border)el;
                      b.Background = Brushes.Black;
                      b.Child = new Image { Source = Brand.Logo(), Stretch = Stretch.Uniform };
                }
                else if (tag == "search-sep") ((Border)el).Background = _theme.FocusBorder;
                else if (tag == "browse-btn") ((Button)el).Content = Icons.Create("library_music", _theme.OnSurfaceVariant, 18);
                else if (tag == "profile-outer") ((Border)el).Background = _theme.ElevatedBg;
                else if (tag == "profile-badge") ((Border)el).Background = _theme.SpotifyGreen;
                else if (tag == "profile-text") ((TextBlock)el).Foreground = _theme.OnSpotifyGreen;
                else if (tag == "cap-min") ((Button)el).Content = Icons.Create("remove", _theme.OnSurfaceVariant, 13);
                else if (tag == "cap-max") ((Button)el).Content = Icons.Create("crop_square", _theme.OnSurfaceVariant, 12);
                else if (tag == "cap-close") ((Button)el).Content = Icons.Create("close", _theme.OnSurfaceVariant, 13);
            });

            _homeBtn.Background = _theme.ElevatedBg;
            _homeBtn.Content = Icons.Create("home", _theme.OnSurface, 22);

            _searchBox.Foreground = _theme.OnSurface;
            _searchBox.CaretBrush = _theme.OnSurface;
            _searchPlaceholder.Foreground = _theme.OnSurfaceVariant;
            _searchClearBtn.Content = Icons.Create("close", _theme.OnSurfaceVariant, 14);
            UpdateSearchBarVisualState();

            _ytmSettingsPill.Background = _theme.ActivePill;
            _ytmSettingsText.Foreground = _theme.OnActivePill;

            _apiConfigBtn.Content = Icons.Create("tune", _theme.OnSurfaceVariant, 16);
            _themeToggleBtn.Content = Icons.Create(_isDarkMode ? "light_mode" : "dark_mode", _theme.OnSurfaceVariant, 16);

            bool canBack = _isLyricsCenterOpen || _activeDetail != null || _detailBackStack.Count > 0 || !string.IsNullOrEmpty(_searchQuery);
            _backBtn.Background = _theme.PaneBg;
            _backBtn.Opacity = canBack ? 1.0 : 0.45;
            _backBtn.Content = Icons.Create("chevron_left", _theme.OnSurface, 16);

            _forwardBtn.Background = _theme.PaneBg;
            _forwardBtn.Opacity = 0.4;
            _forwardBtn.Content = Icons.Create("chevron_right", _theme.OnSurface, 16);
        }

        private void RefreshLeftPaneChrome()
        {
            ApplyTagActions(_leftPane, delegate(FrameworkElement el, string tag)
            {
                if (tag == "lib-icon") ((Border)el).Child = Icons.Create("bookmarks", _theme.OnSurfaceVariant, 18);
                else if (tag == "lib-title") ((TextBlock)el).Foreground = _theme.OnSurfaceVariant;
                else if (tag == "lib-add-ico") ((Border)el).Child = Icons.Create("add", _theme.OnSurface, 14);
                else if (tag == "lib-add-txt") ((TextBlock)el).Foreground = _theme.OnSurface;
                else if (tag == "lib-expand") ((Button)el).Content = Icons.Create("arrow_forward", _theme.OnSurfaceVariant, 16);
                else if (tag == "lib-sort-icon") ((Border)el).Child = Icons.Create("sort", _theme.OnSurfaceVariant, 14);
            });
            _libCreatePill.Background = _theme.ElevatedBg;
            _libSortLabel.Foreground = _theme.OnSurfaceVariant;
        }

        private void RenderLibraryFilterPills()
        {
            _libFilterPanel.Children.Clear();
            AddLibPill("All", LibraryFilter.All);
            AddLibPill("Playlists", LibraryFilter.Playlist);
            AddLibPill("Artists", LibraryFilter.Artist);
            AddLibPill("Albums", LibraryFilter.Album);
            AddLibPill("Downloads", LibraryFilter.Downloads);
            AddLibPill("History", LibraryFilter.History);
        }

        private void AddLibPill(string text, LibraryFilter kind)
        {
            bool active = _libraryFilter == kind;
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 6, 0),
                Background = active ? _theme.ActivePill : _theme.ElevatedBg,
                Cursor = Cursors.Hand
            };
            pill.Child = new TextBlock
            {
                Text = text,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? _theme.OnActivePill : _theme.OnSurface
            };
            pill.MouseLeftButtonUp += delegate
            {
                _libraryFilter = kind;
                RenderLibraryFilterPills();
                RenderLibraryList();
            };
            _libFilterPanel.Children.Add(pill);
        }

        private void RenderLibraryList()
        {
            _libListPanel.Children.Clear();
            List<LibraryEntry> filtered = new List<LibraryEntry>();
            for (int i = 0; i < _library.Count; i++)
            {
                LibraryEntry item = _library[i];
                if (_libraryFilter == LibraryFilter.All || item.Kind == _libraryFilter)
                {
                    filtered.Add(item);
                }
            }

            if (_sortAlphabetical)
            {
                filtered.Sort(delegate(LibraryEntry a, LibraryEntry b)
                {
                    return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
                });
            }

            TrackItem current = _audio.CurrentTrack;
            for (int i = 0; i < filtered.Count; i++)
            {
                LibraryEntry entry = filtered[i];
                bool isCurrent = current != null && entry.TargetTrack != null && entry.TargetTrack.Id == current.Id;

                Border row = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6),
                    Margin = new Thickness(0, 0, 4, 2),
                    Background = isCurrent ? _theme.ElevatedBg : Brushes.Transparent,
                    Cursor = Cursors.Hand
                };

                Grid rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                if (entry.IsLikedBucket)
                {
                    Border heartBox = new Border
                    {
                        Width = 48,
                        Height = 48,
                        CornerRadius = new CornerRadius(4),
                        Background = _theme.LikedGradient,
                        Margin = new Thickness(0, 0, 10, 0)
                    };
                    heartBox.Child = Icons.Create("favorite", Brushes.White, 18);
                    Grid.SetColumn(heartBox, 0);
                    rowGrid.Children.Add(heartBox);
                }
                else
                {
                    Border artBox = new Border
                    {
                        Width = 48,
                        Height = 48,
                        CornerRadius = new CornerRadius(entry.IsCircleArt ? 24 : 4),
                        ClipToBounds = true,
                        Margin = new Thickness(0, 0, 10, 0)
                    };
                    Image img = new Image { Stretch = Stretch.UniformToFill };
                    AlbumArtFactory.BindArt(img, entry.ArtKey, entry.ArtworkUrl);
                    artBox.Child = img;
                    Grid.SetColumn(artBox, 0);
                    rowGrid.Children.Add(artBox);
                }

                StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textStack.Children.Add(new TextBlock
                {
                    Text = entry.Title,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isCurrent ? _theme.SpotifyGreen : _theme.OnSurface,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = entry.Subtitle,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 12,
                    Foreground = _theme.OnSurfaceVariant,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(textStack, 1);
                rowGrid.Children.Add(textStack);

                row.Child = rowGrid;
                row.MouseEnter += delegate { if (!isCurrent) row.Background = _theme.CardBg; };
                row.MouseLeave += delegate { if (!isCurrent) row.Background = Brushes.Transparent; };
                row.MouseLeftButtonUp += delegate
                {
                    if (entry.IsLikedBucket)
                    {
                        OpenLikedSongsPage();
                    }
                    else if (entry.TargetTrack != null)
                    {
                        if (entry.Kind == LibraryFilter.Downloads || entry.Kind == LibraryFilter.History)
                            PlayTrackAndLoadWatchLyrics(entry.TargetTrack);
                        else
                            OpenDetailPage(entry.TargetTrack);
                    }
                };

                _libListPanel.Children.Add(row);
            }
        }

        private void RenderCategoryPills()
        {
            _categoryPillsPanel.Children.Clear();
            AddCategoryPill("Home", FeedCategory.Home);
            AddCategoryPill("Trending Worldwide", FeedCategory.Charts);
            AddCategoryPill("Moods & Genres", FeedCategory.Moods);
            AddCategoryPill("Downloads", FeedCategory.Downloads);
            AddCategoryPill("Lyrics", FeedCategory.Lyrics);
        }

        private void AddCategoryPill(string label, FeedCategory cat)
        {
            bool active = _feedCategory == cat && string.IsNullOrEmpty(_searchQuery) && _activeDetail == null;
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Background = active ? _theme.ActivePill : _theme.QuickTileBg,
                Cursor = Cursors.Hand
            };
            pill.Child = new TextBlock
            {
                Text = label,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? _theme.OnActivePill : _theme.OnSurface
            };
            pill.MouseLeftButtonUp += delegate
            {
                if (cat == FeedCategory.Lyrics)
                {
                    if (!_isLyricsCenterOpen) ToggleLyricsCenter();
                    return;
                }
                ExitLyricsCenter();
                _activeDetail = null;
                _searchBox.Text = string.Empty;
                _feedCategory = cat;
                RenderCategoryPills();
                if (cat == FeedCategory.Home)
                {
                    LoadYouTubeMusicHomeAsync();
                    LoadPersonalizedHomeAsync(null);
                }
                else if (cat == FeedCategory.Charts)
                {
                    if (_chartSections.Count == 0) LoadChartsAsync();
                    else RenderCenterFeed();
                }
                else if (cat == FeedCategory.Moods)
                {
                    LoadMoodsAsync();
                }
                else if (cat == FeedCategory.Downloads)
                {
                    RenderCenterFeed();
                }
            };
            _categoryPillsPanel.Children.Add(pill);
        }

        private void RenderCenterFeed()
        {
            _feedContentPanel.Children.Clear();

            if (!string.IsNullOrEmpty(_searchQuery))
            {
                RenderSearchResultsView();
                return;
            }

            if (_activeDetail != null)
            {
                RenderDetailPageView(_activeDetail);
                return;
            }

            if (_feedCategory == FeedCategory.Charts)
            {
                RenderSectionsList(_chartSections, "Loading worldwide trending songs...");
                return;
            }

            if (_feedCategory == FeedCategory.Moods)
            {
                RenderMoodsView();
                return;
            }

            if (_feedCategory == FeedCategory.Downloads)
            {
                RenderDownloadsView();
                return;
            }

            // Home Feed
            Grid homeHeader = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            homeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            homeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            homeHeader.Children.Add(new TextBlock { Text = "Home", FontFamily = ThemePalette.HeadlineFont,
                FontSize = 21, FontWeight = FontWeights.Bold, Foreground = _theme.OnSurface,
                VerticalAlignment = VerticalAlignment.Center });
            TextBlock refreshHome = new TextBlock { Text = "Refresh", FontFamily = ThemePalette.BodyFont,
                FontSize = 12, FontWeight = FontWeights.Bold, Foreground = _theme.OnSurfaceVariant,
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand };
            refreshHome.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _personalizedHomeSections.Clear();
                LoadYouTubeMusicHomeAsync();
                LoadPersonalizedHomeAsync(null);
            };
            Grid.SetColumn(refreshHome, 1);
            homeHeader.Children.Add(refreshHome);
            _feedContentPanel.Children.Add(homeHeader);

            List<TrackItem> quickTracks = CollectPlayableTracks(_homeSections);
            if (quickTracks.Count == 0) quickTracks.AddRange(_catalog);
            if (quickTracks.Count > 0)
            {
                _feedContentPanel.Children.Add(BuildQuickPickGrid(quickTracks));
            }

            // Remembered Recent Search Memory bar on Homepage
            if (_settings.SearchHistory != null && _settings.SearchHistory.Count > 0)
            {
                StackPanel memBox = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
                Grid memHdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                memHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                memHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                memHdr.Children.Add(new TextBlock
                {
                    Text = "Recent Searches & Memory",
                    FontFamily = ThemePalette.HeadlineFont,
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = _theme.OnSurface
                });
                TextBlock clearMem = new TextBlock
                {
                    Text = "Clear",
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _theme.OnSurfaceVariant,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                clearMem.MouseLeftButtonUp += delegate
                {
                    _settings.SearchHistory.Clear();
                    _settings.Save();
                    _personalizedHomeSections.Clear();
                    RenderCenterFeed();
                };
                Grid.SetColumn(clearMem, 1);
                memHdr.Children.Add(clearMem);
                memBox.Children.Add(memHdr);

                WrapPanel memPills = new WrapPanel();
                for (int m = 0; m < _settings.SearchHistory.Count && m < 8; m++)
                {
                    string remembered = _settings.SearchHistory[m];
                    Border pill = new Border
                    {
                        CornerRadius = new CornerRadius(999),
                        Background = _theme.QuickTileBg,
                        BorderBrush = _theme.Divider,
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(12, 5, 12, 5),
                        Margin = new Thickness(0, 0, 8, 6),
                        Cursor = Cursors.Hand
                    };
                    pill.Child = new TextBlock
                    {
                        Text = "🕒 " + remembered,
                        FontFamily = ThemePalette.BodyFont,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = _theme.OnSurface
                    };
                    pill.MouseEnter += delegate { pill.Background = _theme.QuickTileHoverBg; };
                    pill.MouseLeave += delegate { pill.Background = _theme.QuickTileBg; };
                    pill.MouseLeftButtonUp += delegate
                    {
                        _searchBox.Text = remembered;
                        _searchDebounce.Stop();
                        ExecuteSearchNow(remembered);
                    };
                    memPills.Children.Add(pill);
                }
                memBox.Children.Add(memPills);
                _feedContentPanel.Children.Add(memBox);
            }

            // Personalized Suggestions (Songs, Artists, Albums, Playlists from Search Memory / Likes)
            for (int p = 0; p < _personalizedHomeSections.Count; p++)
            {
                YtHomeSection ps = _personalizedHomeSections[p];
                if (ps.Items == null || ps.Items.Count == 0) continue;
                bool hasPlayable = false;
                for (int k = 0; k < ps.Items.Count; k++)
                {
                    if (!string.IsNullOrEmpty(ps.Items[k].VideoId)) { hasPlayable = true; break; }
                }
                if (hasPlayable)
                    _feedContentPanel.Children.Add(BuildSpotifyTrackTable(ps.Items, ps.Title));
                else
                    _feedContentPanel.Children.Add(BuildSpotifyCardShelf(ps.Title, ps.Items));
            }

            if (_isLoadingFeed && _homeSections.Count == 0)
            {
                _feedContentPanel.Children.Add(new TextBlock
                {
                    Text = "Connecting to YouTube Music (ytmusicapi)...",
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.SpotifyGreen,
                    Margin = new Thickness(0, 0, 0, 16)
                });
            }

            for (int i = 0; i < _homeSections.Count; i++)
            {
                YtHomeSection sec = _homeSections[i];
                if (IsSongMixSection(sec)) continue;
                if (sec.Items == null || sec.Items.Count == 0) continue;

                bool allSongs = true;
                for (int j = 0; j < sec.Items.Count; j++)
                {
                    if (string.IsNullOrEmpty(sec.Items[j].VideoId))
                    {
                        allSongs = false;
                        break;
                    }
                }

                if (allSongs && i == 0)
                {
                    _feedContentPanel.Children.Add(BuildSpotifyTrackTable(sec.Items, sec.Title));
                }
                else
                {
                    _feedContentPanel.Children.Add(BuildSpotifyCardShelf(sec.Title, sec.Items));
                }
            }

            if (_catalog.Count > 0)
            {
                _feedContentPanel.Children.Add(BuildSpotifyTrackTable(_catalog, "Local & Studio Tracks"));
            }
        }

        private void RenderSectionsList(List<YtHomeSection> sections, string loadingText)
        {
            if (_isLoadingFeed && sections.Count == 0)
            {
                _feedContentPanel.Children.Add(new TextBlock
                {
                    Text = loadingText,
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.SpotifyGreen,
                    Margin = new Thickness(0, 0, 0, 16)
                });
                return;
            }

            for (int i = 0; i < sections.Count; i++)
            {
                YtHomeSection sec = sections[i];
                if (sec.Items == null || sec.Items.Count == 0) continue;
                _feedContentPanel.Children.Add(BuildSpotifyCardShelf(sec.Title, sec.Items));
            }
        }

        private void RenderMoodsView()
        {
            _feedContentPanel.Children.Add(new TextBlock
            {
                Text = "Moods & Genres",
                FontFamily = ThemePalette.HeadlineFont,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                Margin = new Thickness(0, 0, 0, 12)
            });

            if (_isLoadingFeed && _moodCategories.Count == 0)
            {
                _feedContentPanel.Children.Add(new TextBlock
                {
                    Text = "Loading YouTube Music moods & genres...",
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.SpotifyGreen
                });
                return;
            }

            WrapPanel wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 20) };
            for (int i = 0; i < _moodCategories.Count && i < 24; i++)
            {
                YtMoodCategory cat = _moodCategories[i];
                bool selected = _selectedMood != null && _selectedMood.Params == cat.Params;
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(14, 8, 14, 8),
                    Margin = new Thickness(0, 0, 8, 8),
                    Background = selected ? _theme.SpotifyGreen : _theme.CardBg,
                    Cursor = Cursors.Hand
                };
                pill.Child = new TextBlock
                {
                    Text = cat.Title,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = selected ? _theme.OnSpotifyGreen : _theme.OnSurface
                };
                pill.MouseLeftButtonUp += delegate { LoadMoodPlaylistsAsync(cat); };
                wrap.Children.Add(pill);
            }
            _feedContentPanel.Children.Add(wrap);

            if (_moodResults.Count > 0)
            {
                RenderSectionsList(_moodResults, "Loading playlists...");
            }
        }

        private void RenderDetailPageView(YtDetailPage page)
        {
            Border hdrCard = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = _theme.QuickTileBg,
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid hdr = new Grid();
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border artWrap = new Border { Width = 148, Height = 148, CornerRadius = new CornerRadius(page.Kind == "artist" ? 74 : 8), ClipToBounds = true, Margin = new Thickness(0, 0, 18, 0) };
            Image artImg = new Image { Stretch = Stretch.UniformToFill };
            AlbumArtFactory.BindArt(artImg, "glass_harbor", page.ArtworkUrl);
            artWrap.Child = artImg;
            Grid.SetColumn(artWrap, 0);
            hdr.Children.Add(artWrap);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            meta.Children.Add(new TextBlock
            {
                Text = (page.Kind ?? "Collection").ToUpperInvariant(),
                FontFamily = ThemePalette.BodyFont,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurfaceVariant,
                Margin = new Thickness(0, 0, 0, 4)
            });
            meta.Children.Add(new TextBlock
            {
                Text = page.Title ?? "YouTube Music",
                FontFamily = ThemePalette.HeadlineFont,
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });
            if (!string.IsNullOrEmpty(page.Subtitle))
            {
                meta.Children.Add(new TextBlock
                {
                    Text = page.Subtitle,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    Foreground = _theme.OnSurfaceVariant,
                    Margin = new Thickness(0, 0, 0, 12)
                });
            }

            StackPanel actionRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (page.Tracks != null && page.Tracks.Count > 0)
            {
                Border playAll = new Border { CornerRadius = new CornerRadius(999), Background = _theme.SpotifyGreen, Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(0, 0, 10, 0), Cursor = Cursors.Hand };
                playAll.Child = new TextBlock { Text = "Play All", FontFamily = ThemePalette.BodyFont, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = _theme.OnSpotifyGreen };
                playAll.MouseLeftButtonUp += delegate
                {
                    _audio.ReplaceQueue(page.Tracks);
                    PlayTrackAndLoadWatchLyrics(page.Tracks[0]);
                };
                actionRow.Children.Add(playAll);
            }

            Border backBtn = new Border { CornerRadius = new CornerRadius(999), Background = _theme.ElevatedBg, Padding = new Thickness(14, 8, 14, 8), Cursor = Cursors.Hand };
            backBtn.Child = new TextBlock { Text = "Back", FontFamily = ThemePalette.BodyFont, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = _theme.OnSurface };
            backBtn.MouseLeftButtonUp += delegate { NavigateBack(); };
            actionRow.Children.Add(backBtn);

            meta.Children.Add(actionRow);
            Grid.SetColumn(meta, 1);
            hdr.Children.Add(meta);
            hdrCard.Child = hdr;
            _feedContentPanel.Children.Add(hdrCard);

            if (_isLoadingDetail)
            {
                _feedContentPanel.Children.Add(new TextBlock
                {
                    Text = "Loading tracks from YouTube Music...",
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.SpotifyGreen,
                    Margin = new Thickness(0, 0, 0, 14)
                });
            }

            if (page.Tracks != null && page.Tracks.Count > 0)
            {
                _feedContentPanel.Children.Add(BuildSpotifyTrackTable(page.Tracks, "Tracks"));
            }
            else if (page.BrowseId == "SONORA_LIKED" && !_isLoadingDetail)
            {
                Border emptyLiked = new Border { CornerRadius = new CornerRadius(8), Background = _theme.CardBg, Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 16) };
                emptyLiked.Child = new TextBlock
                {
                    Text = "No liked songs saved yet. Click the ♥ heart icon on any song while playing or searching to save it here!",
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    Foreground = _theme.OnSurfaceVariant,
                    TextWrapping = TextWrapping.Wrap
                };
                _feedContentPanel.Children.Add(emptyLiked);
            }

            if (page.Sections != null)
            {
                for (int i = 0; i < page.Sections.Count; i++)
                {
                    YtHomeSection s = page.Sections[i];
                    if (s.Items != null && s.Items.Count > 0)
                    {
                        _feedContentPanel.Children.Add(BuildSpotifyCardShelf(s.Title, s.Items));
                    }
                }
            }
        }

        private void RenderSearchResultsView()
        {
            // Search Filter Chips
            StackPanel filterRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            AddSearchFilterPill(filterRow, "All", YtSearchFilter.All);
            AddSearchFilterPill(filterRow, "Songs", YtSearchFilter.Songs);
            AddSearchFilterPill(filterRow, "Videos", YtSearchFilter.Videos);
            AddSearchFilterPill(filterRow, "Albums", YtSearchFilter.Albums);
            AddSearchFilterPill(filterRow, "Artists", YtSearchFilter.Artists);
            AddSearchFilterPill(filterRow, "Playlists", YtSearchFilter.Playlists);
            _feedContentPanel.Children.Add(filterRow);

            if (_isSearchingRemote)
            {
                _feedContentPanel.Children.Add(new TextBlock
                {
                    Text = "Searching YouTube Music...",
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.SpotifyGreen,
                    Margin = new Thickness(0, 0, 0, 14)
                });
            }

            for (int i = 0; i < _searchSections.Count; i++)
            {
                YtHomeSection sec = _searchSections[i];
                if (sec.Items == null || sec.Items.Count == 0) continue;

                bool hasPlayable = false;
                for (int k = 0; k < sec.Items.Count; k++)
                {
                    if (!string.IsNullOrEmpty(sec.Items[k].VideoId))
                    {
                        hasPlayable = true;
                        break;
                    }
                }

                if (hasPlayable)
                {
                    _feedContentPanel.Children.Add(BuildSpotifyTrackTable(sec.Items, sec.Title));
                }
                else
                {
                    _feedContentPanel.Children.Add(BuildSpotifyCardShelf(sec.Title, sec.Items));
                }
            }

            if (!_isSearchingRemote && _searchSections.Count == 0)
            {
                Border emptyBox = new Border { CornerRadius = new CornerRadius(8), Background = _theme.CardBg, Padding = new Thickness(24) };
                emptyBox.Child = new TextBlock
                {
                    Text = string.Format("No YouTube Music results for \"{0}\". Try another query or press Enter.", _searchQuery),
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    Foreground = _theme.OnSurfaceVariant,
                    TextWrapping = TextWrapping.Wrap
                };
                _feedContentPanel.Children.Add(emptyBox);
            }
        }

        private void AddSearchFilterPill(StackPanel host, string label, YtSearchFilter filter)
        {
            bool active = _searchFilter == filter;
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Background = active ? _theme.ActivePill : _theme.ElevatedBg,
                Cursor = Cursors.Hand
            };
            pill.Child = new TextBlock
            {
                Text = label,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? _theme.OnActivePill : _theme.OnSurface
            };
            pill.MouseLeftButtonUp += delegate
            {
                _searchFilter = filter;
                ExecuteSearchNow(_searchQuery);
            };
            host.Children.Add(pill);
        }

        private UIElement BuildQuickPickGrid(List<TrackItem> tracks)
        {
            StackPanel section = new StackPanel { Margin = new Thickness(0, 0, 0, 26) };

            Grid grid = new Grid();
            for (int c = 0; c < 4; c++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < 3) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            }
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddSpotifyQuickTile(grid, 0, 0, "Liked Songs", tracks[0], true);
            for (int i = 1; i < 8; i++)
            {
                TrackItem item = tracks[(i - 1) % tracks.Count];
                int row = i < 4 ? 0 : 2;
                int col = (i % 4) * 2;
                AddSpotifyQuickTile(grid, row, col, item.Title, item, false);
            }

            section.Children.Add(grid);
            return section;
        }

        private void AddSpotifyQuickTile(Grid parent, int row, int col, string label, TrackItem track, bool isLikedTile)
        {
            Border tile = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = _theme.QuickTileBg,
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Height = 52
            };

            Grid inner = new Grid();
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (isLikedTile)
            {
                Border heart = new Border { Width = 52, Height = 52, Background = _theme.LikedGradient };
                heart.Child = Icons.Create("favorite", Brushes.White, 19);
                Grid.SetColumn(heart, 0);
                inner.Children.Add(heart);
            }
            else
            {
                Image img = new Image { Width = 52, Height = 52, Stretch = Stretch.UniformToFill };
                AlbumArtFactory.BindArt(img, track.ArtKey, track.ArtworkUrl);
                Grid.SetColumn(img, 0);
                inner.Children.Add(img);
            }

            TextBlock title = new TextBlock
            {
                Text = label,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 6, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(title, 1);
            inner.Children.Add(title);

            Border playCircle = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Background = _theme.SpotifyGreen,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.0
            };
            playCircle.Child = Icons.Create("play_arrow", _theme.OnSpotifyGreen, 16);
            Grid.SetColumn(playCircle, 2);
            inner.Children.Add(playCircle);

            tile.Child = inner;
            tile.MouseEnter += delegate { tile.Background = _theme.QuickTileHoverBg; playCircle.Opacity = 1.0; };
            tile.MouseLeave += delegate { tile.Background = _theme.QuickTileBg; playCircle.Opacity = 0.0; };
            tile.MouseLeftButtonUp += delegate
            {
                if (isLikedTile) OpenLikedSongsPage();
                else OpenDetailPage(track);
            };

            Grid.SetRow(tile, row);
            Grid.SetColumn(tile, col);
            parent.Children.Add(tile);
        }

        private UIElement BuildSpotifyCardShelf(string heading, List<TrackItem> items)
        {
            StackPanel section = new StackPanel { Margin = new Thickness(0, 0, 0, 26) };

            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.Children.Add(new TextBlock { Text = heading, FontFamily = ThemePalette.HeadlineFont, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = _theme.OnSurface });
            TextBlock showAll = new TextBlock { Text = "Refresh", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = _theme.OnSurfaceVariant, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.Hand };
            showAll.MouseLeftButtonUp += delegate
            {
                _personalizedHomeSections.Clear();
                LoadYouTubeMusicHomeAsync();
                LoadPersonalizedHomeAsync(null);
            };
            Grid.SetColumn(showAll, 1);
            hdr.Children.Add(showAll);
            section.Children.Add(hdr);

            Grid grid = new Grid();
            for (int c = 0; c < 4; c++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < 3) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            }

            for (int i = 0; i < items.Count && i < 4; i++)
            {
                TrackItem item = items[i];
                bool isCircle = item.ResultType == "artist";
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Background = _theme.CardBg,
                    Padding = new Thickness(12),
                    Cursor = Cursors.Hand
                };

                StackPanel stack = new StackPanel();
                Grid artGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };

                Border artFrame = new Border
                {
                    CornerRadius = new CornerRadius(isCircle ? 999 : 6),
                    ClipToBounds = true,
                    Height = 142
                };
                Image artImg = new Image { Stretch = Stretch.UniformToFill };
                AlbumArtFactory.BindArt(artImg, item.ArtKey, item.ArtworkUrl);
                artFrame.Child = artImg;
                artGrid.Children.Add(artFrame);

                Border playBadge = new Border
                {
                    Width = 42,
                    Height = 42,
                    CornerRadius = new CornerRadius(21),
                    Background = _theme.SpotifyGreen,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 6, 6),
                    Opacity = 0.0
                };
                playBadge.Child = Icons.Create("play_arrow", _theme.OnSpotifyGreen, 20);
                artGrid.Children.Add(playBadge);

                stack.Children.Add(artGrid);
                stack.Children.Add(new TextBlock
                {
                    Text = item.Title,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = _theme.OnSurface,
                    Margin = new Thickness(0, 0, 0, 4),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                stack.Children.Add(new TextBlock
                {
                    Text = item.Artist,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 12,
                    Foreground = _theme.OnSurfaceVariant,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 34
                });

                card.Child = stack;
                card.MouseEnter += delegate { card.Background = _theme.HoverBg; playBadge.Opacity = 1.0; };
                card.MouseLeave += delegate { card.Background = _theme.CardBg; playBadge.Opacity = 0.0; };
                card.MouseLeftButtonUp += delegate { OpenDetailPage(item); };

                Grid.SetColumn(card, i * 2);
                grid.Children.Add(card);
            }

            section.Children.Add(grid);
            return section;
        }

        private UIElement BuildSpotifyTrackTable(List<TrackItem> tracks, string heading)
        {
            StackPanel section = new StackPanel { Margin = new Thickness(0, 0, 0, 22) };

            section.Children.Add(new TextBlock
            {
                Text = heading,
                FontFamily = ThemePalette.HeadlineFont,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                Margin = new Thickness(0, 0, 0, 12)
            });

            Border hdrBorder = new Border
            {
                BorderBrush = _theme.Divider,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 0, 12, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };
            Grid hdrGrid = new Grid();
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });

            hdrGrid.Children.Add(CreateColHeader("#", HorizontalAlignment.Left, 0));
            hdrGrid.Children.Add(CreateColHeader("Title", HorizontalAlignment.Left, 1));
            hdrGrid.Children.Add(CreateColHeader("", HorizontalAlignment.Center, 2));
            hdrGrid.Children.Add(CreateColHeader("Save", HorizontalAlignment.Center, 3));
            hdrGrid.Children.Add(CreateColHeader("Source", HorizontalAlignment.Left, 4));
            hdrGrid.Children.Add(CreateColHeader("Time", HorizontalAlignment.Right, 5));
            hdrBorder.Child = hdrGrid;
            section.Children.Add(hdrBorder);

            StackPanel rows = new StackPanel();
            TrackItem current = _audio.CurrentTrack;
            string findQ = _feedFindQuery != null ? _feedFindQuery.ToLowerInvariant() : "";
            int rowIndex = 0;

            for (int i = 0; i < tracks.Count; i++)
            {
                TrackItem t = tracks[i];
                if (_settings.HideExplicit && t.IsExplicit) continue;
                if (!string.IsNullOrEmpty(findQ))
                {
                    string hay = ((t.Title ?? "") + " " + (t.Artist ?? "") + " " + (t.Album ?? "")).ToLowerInvariant();
                    if (!hay.Contains(findQ)) continue;
                }
                rowIndex++;
                if (string.IsNullOrEmpty(findQ) && rowIndex > 45) break;
                bool isCurrent = current != null && current.Id == t.Id;

                Border row = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(12, 7, 12, 7),
                    Background = isCurrent ? _theme.ElevatedBg : Brushes.Transparent,
                    Cursor = Cursors.Hand
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });

                TextBlock num = new TextBlock
                {
                    Text = isCurrent && _audio.IsPlaying ? "▶" : rowIndex.ToString(),
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    FontWeight = isCurrent ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isCurrent ? _theme.SpotifyGreen : _theme.OnSurfaceVariant,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(num, 0);
                g.Children.Add(num);

                StackPanel titleCell = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Border art = new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 12, 0)
                };
                Image artImg = new Image { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(artImg, BitmapScalingMode.LowQuality);
                AlbumArtFactory.BindArt(artImg, t.ArtKey, t.ArtworkUrl);
                art.Child = artImg;
                titleCell.Children.Add(art);

                StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                meta.Children.Add(new TextBlock
                {
                    Text = t.Title,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isCurrent ? _theme.SpotifyGreen : _theme.OnSurface,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                meta.Children.Add(new TextBlock
                {
                    Text = t.Artist,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 12,
                    Foreground = _theme.OnSurfaceVariant,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                titleCell.Children.Add(meta);
                Grid.SetColumn(titleCell, 1);
                g.Children.Add(titleCell);

                Border likeBtn = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = t.IsLiked ? "Remove from Liked Songs" : "Save to Liked Songs",
                    Cursor = Cursors.Hand
                };
                likeBtn.Child = Icons.Create(t.IsLiked ? "favorite" : "favorite_outline",
                    t.IsLiked ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 15);
                likeBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    ToggleTrackLike(t);
                };
                Grid.SetColumn(likeBtn, 2);
                g.Children.Add(likeBtn);

                bool isDl = !string.IsNullOrEmpty(t.VideoId) && _downloadedMap.ContainsKey(t.VideoId);
                bool isBusyDl = !string.IsNullOrEmpty(t.VideoId) && _downloadingIds.Contains(t.VideoId);
                Border dlBtn = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = isDl ? "Saved Offline (Play Offline Anytime)" : (isBusyDl ? "Downloading..." : "Download Offline (.m4a + Lyrics)"),
                    Cursor = Cursors.Hand
                };
                dlBtn.Child = Icons.Create(isDl ? "download_done" : "download",
                    isDl ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 15);
                dlBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    DownloadTrackForOffline(t);
                };
                Grid.SetColumn(dlBtn, 3);
                g.Children.Add(dlBtn);

                TextBlock fmt = new TextBlock
                {
                    Text = isDl ? "OFFLINE" : (t.ShortRate ?? "YTM"),
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 11,
                    Foreground = isDl ? _theme.SpotifyGreen : _theme.OnSurfaceVariant,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(fmt, 4);
                g.Children.Add(fmt);

                TextBlock dur = new TextBlock
                {
                    Text = t.DurationText,
                    FontFamily = ThemePalette.MonoFont,
                    FontSize = 12,
                    Foreground = _theme.OnSurfaceVariant,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(dur, 5);
                g.Children.Add(dur);

                row.Child = g;
                row.MouseEnter += delegate { row.Background = _theme.HoverBg; };
                row.MouseLeave += delegate { row.Background = isCurrent ? _theme.ElevatedBg : Brushes.Transparent; };
                row.MouseLeftButtonUp += delegate { OpenDetailPage(t); };

                rows.Children.Add(row);
            }

            section.Children.Add(rows);
            return section;
        }

        private TextBlock CreateColHeader(string text, HorizontalAlignment align, int col)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = _theme.OnSurfaceVariant,
                HorizontalAlignment = align
            };
            Grid.SetColumn(tb, col);
            return tb;
        }

        private void ToggleLyricsCenter()
        {
            _isLyricsCenterOpen = !_isLyricsCenterOpen;
            UpdateCenterLyricsVisibility();
            RefreshHeaderTheme();
            RefreshTransportBar();
        }

        private void ExitLyricsCenter()
        {
            if (!_isLyricsCenterOpen) return;
            _isLyricsCenterOpen = false;
            UpdateCenterLyricsVisibility();
            RefreshHeaderTheme();
            RefreshTransportBar();
        }

        private void UpdateCenterLyricsVisibility()
        {
            _centerFeedHost.Visibility = _isLyricsCenterOpen ? Visibility.Collapsed : Visibility.Visible;
            _centerLyricsHost.Visibility = _isLyricsCenterOpen ? Visibility.Visible : Visibility.Collapsed;
            if (_isLyricsCenterOpen)
            {
                RenderCenterLyricsCanvas();
            }
        }

        private void SwitchRightTab(RightPanelTab tab)
        {
            _rightTab = tab;
            RenderRightPanel();
            RefreshTransportBar();
        }

        private void RenderRightPanel()
        {
            Border tabShell = (Border)_rpTabSwitch.Parent;
            tabShell.Background = _theme.ElevatedBg;

            _rpTabSwitch.Children.Clear();
            AddRightTabButton(0, "Now Playing", RightPanelTab.NowPlaying);
            AddRightTabButton(1, "Queue", RightPanelTab.Queue);

            _rpNowPlayingPanel.Visibility = _rightTab == RightPanelTab.NowPlaying ? Visibility.Visible : Visibility.Collapsed;
            _rpQueuePanel.Visibility = _rightTab == RightPanelTab.Queue ? Visibility.Visible : Visibility.Collapsed;

            ApplyTagActions(_rightPane, delegate(FrameworkElement el, string tag)
            {
                if (tag == "rp-card") ((Border)el).Background = _theme.ElevatedBg;
                else if (tag == "rp-card-hdr") ((TextBlock)el).Foreground = _theme.OnSurface;
                else if (tag == "rp-sub-lbl") ((TextBlock)el).Foreground = _theme.OnSurfaceVariant;
                else if (tag == "rp-open-q") ((TextBlock)el).Foreground = _theme.OnSurfaceVariant;
            });

            TrackItem current = _audio.CurrentTrack;
            if (current != null)
            {
                _rpAlbumText.Text = current.Album ?? current.Title;
                _rpAlbumText.Foreground = _theme.OnSurface;
                _rpQualityBadge.Background = _theme.SecondaryContainer;
                _rpQualityText.Text = current.Quality ?? "YTM AAC";
                _rpQualityText.Foreground = _theme.SpotifyGreen;
                AlbumArtFactory.BindArt(_rpCoverImg, current.ArtKey, current.ArtworkUrl);

                _rpTitleText.Text = current.Title;
                _rpTitleText.Foreground = _theme.OnSurface;
                _rpArtistText.Text = current.Artist;
                _rpArtistText.Foreground = _theme.OnSurfaceVariant;

                _rpLikeBtn.Content = Icons.Create(current.IsLiked ? "favorite" : "favorite_outline",
                    current.IsLiked ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 18);

                _rpAboutText.Text = current.AboutArtist ?? "Streaming via YouTube Music (ytmusicapi)";
                _rpAboutText.Foreground = _theme.OnSurfaceVariant;
                _rpListenersText.Text = current.MonthlyListeners ?? "YouTube Music";
                _rpListenersText.Foreground = _theme.OnSurface;

                _rpEngineerText.Text = current.MasterEngineer ?? "ytmusicapi";
                _rpEngineerText.Foreground = _theme.OnSurface;
                _rpOutputPathText.Text = current.OutputPath ?? "YouTube Audio";
                _rpOutputPathText.Foreground = _theme.SpotifyGreen;
            }

            RenderNextInQueuePreview();
            RenderQueuePanel();
        }

        private void AddRightTabButton(int col, string text, RightPanelTab tab)
        {
            bool active = _rightTab == tab;
            Border btn = new Border
            {
                CornerRadius = new CornerRadius(999),
                Background = active ? _theme.HoverBg : Brushes.Transparent,
                Padding = new Thickness(6, 5, 6, 5),
                Cursor = Cursors.Hand
            };
            btn.Child = new TextBlock
            {
                Text = text,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 11,
                FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
                Foreground = active ? _theme.OnSurface : _theme.OnSurfaceVariant,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            btn.MouseLeftButtonUp += delegate { SwitchRightTab(tab); };
            Grid.SetColumn(btn, col);
            _rpTabSwitch.Children.Add(btn);
        }

        private void RenderNextInQueuePreview()
        {
            _rpNextQueueHost.Children.Clear();
            IList<TrackItem> q = _audio.Queue;
            TrackItem current = _audio.CurrentTrack;
            if (q.Count == 0) return;

            TrackItem next = q[0];
            for (int i = 0; i < q.Count; i++)
            {
                if (current != null && q[i].Id == current.Id)
                {
                    next = q[(i + 1) % q.Count];
                    break;
                }
            }

            _rpNextQueueHost.Children.Add(CreateQueueRow(next, false));
        }

        private void RenderQueuePanel()
        {
            _rpQueueItemsHost.Children.Clear();
            TrackItem current = _audio.CurrentTrack;
            IList<TrackItem> q = _audio.Queue;

            _rpQueueItemsHost.Children.Add(new TextBlock
            {
                Text = "Now playing",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                Margin = new Thickness(0, 0, 0, 8)
            });

            if (current != null)
            {
                _rpQueueItemsHost.Children.Add(CreateQueueRow(current, true));
            }

            _rpQueueItemsHost.Children.Add(new TextBlock
            {
                Text = "Next in queue",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface,
                Margin = new Thickness(0, 16, 0, 8)
            });

            for (int i = 0; i < q.Count; i++)
            {
                if (current != null && q[i].Id == current.Id) continue;
                _rpQueueItemsHost.Children.Add(CreateQueueRow(q[i], false));
            }
        }

        private UIElement CreateQueueRow(TrackItem track, bool isActive)
        {
            Border row = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 4),
                Background = isActive ? _theme.HoverBg : Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border art = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Image artImg = new Image { Stretch = Stretch.UniformToFill };
            AlbumArtFactory.BindArt(artImg, track.ArtKey, track.ArtworkUrl);
            art.Child = artImg;
            Grid.SetColumn(art, 0);
            g.Children.Add(art);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock
            {
                Text = track.Title,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = isActive ? _theme.SpotifyGreen : _theme.OnSurface,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            meta.Children.Add(new TextBlock
            {
                Text = track.Artist,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                Foreground = _theme.OnSurfaceVariant,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(meta, 1);
            g.Children.Add(meta);

            row.Child = g;
            row.MouseEnter += delegate { if (!isActive) row.Background = _theme.HoverBg; };
            row.MouseLeave += delegate { if (!isActive) row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate { PlayTrackAndLoadWatchLyrics(track); };
            return row;
        }

        private static readonly string[] VerciFontFamilies = { "Segoe UI", "Calibri", "Arial", "Segoe UI Variable Display, Segoe UI", "Georgia", "Consolas", "Trebuchet MS" };
        private static readonly string[] VerciFontLabels = { "Segoe UI", "Calibri", "Arial", "Display", "Georgia", "Mono", "Trebuchet" };

        private string GetVerciFontName()
        {
            int idx = Math.Max(0, Math.Min(VerciFontFamilies.Length - 1, _settings.LyricsFont));
            return VerciFontFamilies[idx];
        }

        private string GetVerciFontLabel()
        {
            int idx = Math.Max(0, Math.Min(VerciFontLabels.Length - 1, _settings.LyricsFont));
            return VerciFontLabels[idx];
        }

        private void ToggleLyricsOverlay()
        {
            if (_lyricsOverlay != null)
            {
                try { _lyricsOverlay.Close(); } catch { }
                _lyricsOverlay = null;
                UpdateCenterLyricsControlPills();
                ShowToast("Verci Desktop Lyrics Overlay closed");
                return;
            }

            _lyricsOverlay = new LyricsOverlay(
                _audio,
                delegate { return _settings.LyricsStyle; },
                delegate { return Math.Max(22, _settings.LyricsSize * 0.9); },
                delegate { return GetVerciFontName(); },
                delegate { return _settings.LyricsOffsetMs; },
                0,
                delegate
                {
                    return _settings.LyricsMatchAlbum
                        ? Brushes.White
                        : (Brush)new SolidColorBrush(AmbientController.ParseColor(_settings.LyricsHighlightColor, Colors.White));
                },
                delegate { return new SolidColorBrush(Color.FromArgb(145, 255, 255, 255)); },
                delegate { return _extractedAlbumPrimary; },
                delegate { return _extractedAlbumDeep; }
            );
            _lyricsOverlay.Closed += delegate
            {
                _lyricsOverlay = null;
                Dispatcher.BeginInvoke(new Action(UpdateCenterLyricsControlPills));
            };
            _lyricsOverlay.Show();
            UpdateCenterLyricsControlPills();
            ShowToast("Verci Click-Through Desktop Overlay active");
        }

        private void OpenAmbientCustomizer()
        {
            new AmbientWindow(_audio, _settings, _ambientController).Show();
        }

        private void UpdateCenterLyricsControlPills()
        {
            if (_centerVerciStylePills == null) return;

            _centerVerciStylePills.Children.Clear();
            string[] styles = VerciLyricsRenderer.StyleNames;
            for (int i = 0; i < styles.Length; i++)
            {
                int idx = i;
                bool sel = _settings.LyricsStyle == i;
                var normal = new SolidColorBrush(Color.FromArgb(100, 10, 12, 20));
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    Background = sel ? Brushes.White : normal,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(48,255,255,255)),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(13, 6, 13, 6),
                    Margin = new Thickness(0, 0, 6, 0),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = styles[i], FontFamily = ThemePalette.BodyFont,
                        FontSize = 12, FontWeight = sel ? FontWeights.Bold : FontWeights.SemiBold,
                        Foreground = sel ? Brushes.Black : Brushes.White }
                };
                if (!sel)
                {
                    pill.MouseEnter += delegate { pill.Background = new SolidColorBrush(Color.FromArgb(65,255,255,255)); };
                    pill.MouseLeave += delegate { pill.Background = normal; };
                }
                else pill.Loaded += delegate { pill.BringIntoView(); };
                pill.MouseLeftButtonUp += delegate
                {
                    _settings.LyricsStyle = idx;
                    _cachedHeroLineIdx = -1;
                    _cachedHeroWordIdx = -2;
                    _lastCenterWeatherKey = null;
                    UpdateCenterLyricsControlPills();
                    RenderCenterLyricsCanvas();
                };
                _centerVerciStylePills.Children.Add(pill);
            }

            if (_centerOffsetLabel != null)
            {
                double sec = _settings.LyricsOffsetMs / 1000.0;
                _centerOffsetLabel.Text = string.Format("{0:+0.00;-0.00;+0.00}s", sec);
            }

            if (_centerOverlayPill != null)
            {
                bool on = _lyricsOverlay != null;
                _centerOverlayPill.Background = on ? new SolidColorBrush(Color.FromRgb(29, 185, 84)) : new SolidColorBrush(Color.FromArgb(65, 0, 0, 0));
                ((TextBlock)_centerOverlayPill.Child).Foreground = on ? Brushes.Black : Brushes.White;
            }

            if (_centerAmbientPill != null)
            {
                bool on = _ambientController != null && _ambientController.IsActive;
                _centerAmbientPill.Background = on ? new SolidColorBrush(Color.FromRgb(29, 185, 84)) : new SolidColorBrush(Color.FromArgb(65, 0, 0, 0));
                ((TextBlock)_centerAmbientPill.Child).Foreground = on ? Brushes.Black : Brushes.White;
            }

            if (_centerFontPill != null)
            {
                ((TextBlock)_centerFontPill.Child).Text = "Font: " + GetVerciFontLabel();
            }
        }

        private void RefreshCenterWeatherBackdrop()
        {
            if (!_isLyricsCenterOpen || _centerWeatherBackdropLayer == null) return;
            double w = _centerLyricsHost != null && _centerLyricsHost.ActualWidth > 80 ? _centerLyricsHost.ActualWidth : 760;
            double h = _centerLyricsHost != null && _centerLyricsHost.ActualHeight > 80 ? _centerLyricsHost.ActualHeight : 640;
            string key = _settings.LyricsStyle + "|" + ((int)w) + "|" + ((int)h) + "|" + _extractedAlbumPrimary.ToString();
            if (key == _lastCenterWeatherKey) return;
            _lastCenterWeatherKey = key;

            bool isWeather = VerciLyricsRenderer.IsWeatherStyle(_settings.LyricsStyle);
            bool walk = _settings.LyricsStyle == AmberTrail.StyleIndex;
            if (_centerHeroFrame != null)
            {
                bool scene = LyricScene.Supports(_settings.LyricsStyle);
                _centerHeroFrame.Padding = walk || scene ? new Thickness(0) : new Thickness(20, 14, 20, 14);
                double available = h - (w < 847 ? 350 : 310);
                bool original = VerciLyricsRenderer.IsOriginalStyle(_settings.LyricsStyle);
                _centerHeroFrame.Height = original ? double.NaN :
                    Math.Max(135,Math.Min(available,Math.Min(walk ? 420 : 385,Math.Max(190,(w-56)*.56))));
                _centerHeroFrame.Background = isWeather || scene
                    ? Brushes.Transparent
                    : new SolidColorBrush(Color.FromArgb(88, 6, 8, 14));
                _centerHeroFrame.BorderBrush = Brushes.Transparent;
                _centerHeroFrame.BorderThickness = isWeather || scene ? new Thickness(0) : new Thickness(1);
                if (!isWeather && !scene) _centerHeroFrame.BorderBrush = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255));
                _centerHeroFrame.MaxHeight = original ? (isWeather ? 340 : 290) : 420;
                _centerHeroFrame.MinHeight = original ? (isWeather ? 260 : 220) : 135;
                _centerVerciHeroHost.MinHeight = original ? 190 : 0;
            }
            VerciLyricsRenderer.RenderFullWeatherBackdrop(_centerWeatherBackdropLayer, w, h, _settings.LyricsStyle, _extractedAlbumPrimary);
        }

        private static bool IsFetching(TrackItem track)
        {
            return !track.LyricsLoaded && !string.IsNullOrEmpty(track.VideoId);
        }

        private void RenderCenterLyricsCanvas()
        {
            RefreshCenterWeatherBackdrop();
            TrackItem current = _audio.CurrentTrack;
            if (current == null) return;

            TimeSpan dur = _audio.CurrentDuration;
            bool timed = current.SyncedLyrics != null && current.SyncedLyrics.Count > 0;
            var lines = timed ? current.SyncedLyrics : current.LyricsLines == null ? null : _centerTiming.Get(current.LyricsLines,dur);
            int lineCount = lines == null ? 0 : lines.Count;
            bool original = VerciLyricsRenderer.IsOriginalStyle(_settings.LyricsStyle);
            bool showCover = original && _settings.LyricsStyle != 3 && lineCount > 0 && _centerLyricsHost.ActualWidth >= 820;
            _originalCoverSlot.Visibility = showCover ? Visibility.Visible : Visibility.Collapsed;
            if (!showCover && _originalCoverSlot.Children.Count > 0) _originalCoverSlot.Children.Clear();
            string cacheKey = current.Id + "|" + current.LyricsSource + "|" + lineCount + "|" + _settings.LyricsFont + "|" + _settings.LyricsStyle + "|" + current.LyricsLoaded;
            bool rebuiltStructure = _cachedLyricsKey != cacheKey || !ReferenceEquals(_displayedLyrics, lines);
            _displayedLyrics = lines;

            if (_extractedAlbumTrackId != current.Id)
            {
                _extractedAlbumTrackId = current.Id;
                Color[] fallback = ThemePalette.GetFallbackAlbumColors(current.ArtKey);
                _extractedAlbumPrimary = fallback[0];
                _extractedAlbumDeep = fallback[1];
                rebuiltStructure = true;

                string captureId = current.Id;
                if (!string.IsNullOrEmpty(current.ArtworkUrl))
                {
                    ThemePalette.ExtractAlbumColorsAsync(current.ArtKey, current.ArtworkUrl, delegate(Color primary, Color deep)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (_audio.CurrentTrack != null && _audio.CurrentTrack.Id == captureId)
                            {
                                _extractedAlbumPrimary = primary;
                                _extractedAlbumDeep = deep;
                                if (_isLyricsCenterOpen)
                                {
                                    _centerLyricsHost.Background = ThemePalette.BuildBackdropBrush(_extractedAlbumPrimary, _extractedAlbumDeep);
                                }
                            }
                        }));
                    });
                }
            }

            if (rebuiltStructure)
            {
                _centerLyricsHost.Background = ThemePalette.BuildBackdropBrush(_extractedAlbumPrimary, _extractedAlbumDeep);
                AlbumArtFactory.BindArt(_centerLyricsCover, current.ArtKey, current.ArtworkUrl);
                _centerLyricsTitle.Text = current.Title;
                _centerLyricsArtist.Text = current.Artist;
                _centerLyricsBadge.Text = lineCount == 0 ? (IsFetching(current) ? "Finding lyrics" : "No lyrics")
                    : !timed ? "Estimated timing" : current.LyricsSource ?? "Synced";
                _centerLyricsBadge.ToolTip = _centerLyricsBadge.Text;
            }

            TimeSpan rawPos = _audio.CurrentPosition;
            TimeSpan pos = rawPos.Add(TimeSpan.FromMilliseconds(_settings.LyricsOffsetMs));
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            _lyricClock.Text = TrackItem.FormatTime(rawPos);
            _lyricEnd.Text = TrackItem.FormatTime(dur);
            ((ScaleTransform)_lyricFill.RenderTransform).ScaleX = dur.TotalSeconds > 0 ? Math.Max(0,Math.Min(1,rawPos.TotalSeconds/dur.TotalSeconds)) : 0;
            bool walking = _settings.LyricsStyle == AmberTrail.StyleIndex;
            if (walking)
            {
                var walk = AmberTrail.Attach(_centerVerciHeroHost, _audio, () => _settings.LyricsOffsetMs);
                walk.SetSong(lines, null, dur);

            }

            if (lineCount == 0)
            {
                if (rebuiltStructure)
                {
                    _cachedLyricsKey = cacheKey;
                    _cachedLyricsRows.Clear();
                    _centerLyricsLinesHost.Children.Clear();
                    if (!walking)
                    {
                        _centerVerciHeroHost.Children.Clear();
                        _centerVerciHeroHost.Children.Add(VerciLyricsRenderer.LyricsStatus(IsFetching(current), _extractedAlbumPrimary));
                    }
                }
                return;
            }

            int active = LyricsParser.ActiveLine(lines, pos);
            string[] words;
            int word = WordTimingHelper.GetActiveWordIndex(lines, active, pos, dur, out words);
            VerciLyricsRenderer.Sample(_centerVerciHeroHost,pos,_audio.IsPlaying);
            if (!walking && (rebuiltStructure || _cachedHeroLineIdx != active || _cachedHeroWordIdx != word))
            {
                _cachedHeroLineIdx = active;
                _cachedHeroWordIdx = word;
                int style = _settings.LyricsStyle;
                bool weather = VerciLyricsRenderer.IsWeatherStyle(style);
                if (showCover)
                {
                    _originalCoverSlot.Children.Clear();
                    _originalCoverSlot.Children.Add(VerciLyricsRenderer.Build3DAlbumCoverCard(current, lines, active,
                        word, pos, dur, _extractedAlbumPrimary, 202, GetVerciFontName(), true));
                }
                if (active < 0)
                {
                    _centerVerciHeroHost.Children.Clear();
                    _centerVerciHeroHost.Children.Add(VerciLyricsRenderer.BuildInstrumentalDots(_extractedAlbumPrimary,32,true));
                }
                else
                {
                    string sub = string.IsNullOrEmpty(current.Album) ? current.Artist ?? "" :
                        current.Artist + (original ? " \u2014 " : " - ") + current.Album;
                    VerciLyricsRenderer.Render(_centerVerciHeroHost, lines, active, pos, dur, style, original ? 28 : 34, GetVerciFontName(),
                        _extractedAlbumPrimary, _extractedAlbumDeep, Brushes.White, new SolidColorBrush(Color.FromArgb((byte)(original ? 145 : 176),255,255,255)),
                        false, sub, current, weather);
                }
            }

            if (rebuiltStructure)
            {
                _cachedLyricsKey = cacheKey;
                _cachedLyricsRows.Clear();
                _centerLyricsLinesHost.Children.Clear();
                _cachedActiveRowIdx = -2;
                _cachedActiveRowWordIdx = -2;
                _centerLyricsScroll.ScrollToTop();
                FontFamily face = new FontFamily(GetVerciFontName());
                foreach (var line in lines)
                {
                    var target = line.Timestamp;
                    var row = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12,9,12,9),
                        Margin = new Thickness(0,1,0,1), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                    var content = new DockPanel();
                    var stamp = new TextBlock { Text = TrackItem.FormatTime(target), Width = 52, Margin = new Thickness(0,6,0,0),
                        FontFamily = ThemePalette.MonoFont, FontSize = 11, Foreground = Brushes.White, Opacity = .68 };
                    var text = new TextBlock { Text = LineText(line), FontFamily = face, FontSize = 20, FontWeight = FontWeights.SemiBold,
                        Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Opacity = .74 };
                    content.Children.Add(stamp);
                    content.Children.Add(text);
                    row.Child = content;
                    row.MouseLeftButtonUp += delegate { _audio.Seek(TimeSpan.FromSeconds(Math.Max(0,target.TotalSeconds - _settings.LyricsOffsetMs*.001))); };
                    row.MouseEnter += delegate { if (row.Background == Brushes.Transparent) row.Background = new SolidColorBrush(Color.FromArgb(22,255,255,255)); };
                    row.MouseLeave += delegate { if (text.Opacity < 1) row.Background = Brushes.Transparent; };
                    _centerLyricsLinesHost.Children.Add(row);
                    _cachedLyricsRows.Add(text);
                }
            }

            if (_cachedActiveRowIdx == active && _cachedActiveRowWordIdx == word) return;
            if (_cachedActiveRowIdx != active)
            {
                if (_cachedActiveRowIdx >= 0)
                {
                    var old = _cachedLyricsRows[_cachedActiveRowIdx];
                    old.Text = LineText(lines[_cachedActiveRowIdx]);
                    old.FontSize = 20;
                    ((Border)_centerLyricsLinesHost.Children[_cachedActiveRowIdx]).Background = Brushes.Transparent;
                }
                int start = rebuiltStructure ? 0 : Math.Max(0,Math.Min(active,_cachedActiveRowIdx));
                int end = rebuiltStructure ? lineCount-1 : Math.Max(active,_cachedActiveRowIdx);
                for (int i=start; i<=end; i++) _cachedLyricsRows[i].Opacity = i<active ? .48 : .74;
                if (active >= 0)
                {
                    var row = (Border)_centerLyricsLinesHost.Children[active];
                    row.Background = new SolidColorBrush(Color.FromArgb(36,255,255,255));
                    var text = _cachedLyricsRows[active];
                    text.FontSize = 24;
                    text.Opacity = 1;
                    if (SystemParameters.ClientAreaAnimation)
                    {
                        var glide = new TranslateTransform();
                        text.RenderTransform = glide;
                        glide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(5,0,TimeSpan.FromMilliseconds(180))
                            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                    }
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                    {
                        if (!_isLyricsCenterOpen || row.Parent != _centerLyricsLinesHost || _cachedActiveRowIdx != active) return;
                        double y = row.TranslatePoint(new Point(),_centerLyricsLinesHost).Y;
                        _centerLyricsScroll.ScrollToVerticalOffset(Math.Max(0,y - Math.Max(0,_centerLyricsScroll.ViewportHeight-row.ActualHeight)*.35));
                    }));
                }
            }
            if (active >= 0 && !lines[active].IsInstrumental && words.Length > 0)
            {
                var text = _cachedLyricsRows[active];
                var accent = _extractedAlbumPrimary;
                var highlight = new SolidColorBrush(Color.FromRgb((byte)(128+accent.R/2),(byte)(155+accent.G*.39),(byte)(128+accent.B/2)));
                var upcoming = new SolidColorBrush(Color.FromArgb(163,255,255,255));
                text.Inlines.Clear();
                for (int i=0; i<words.Length; i++)
                    text.Inlines.Add(new Run(words[i]) { FontWeight = FontWeights.Bold,
                        Foreground = i==word ? highlight : i<word ? Brushes.White : upcoming });
            }
            _cachedActiveRowIdx = active;
            _cachedActiveRowWordIdx = word;
        }

        private static string LineText(SyncedLyricLine line)
        {
            return line.IsInstrumental ? "\u2022   \u2022   \u2022" : line.Text ?? "";
        }

        private void RefreshTransportBar()
        {
            TrackItem current = _audio.CurrentTrack;
            if (current != null)
            {
                AlbumArtFactory.BindArt(_npCoverImg, current.ArtKey, current.ArtworkUrl);
                _npTitleText.Text = current.Title;
                _npTitleText.Foreground = _theme.OnSurface;
                _npArtistText.Text = current.Artist;
                _npArtistText.Foreground = _theme.OnSurfaceVariant;
                _npLikeBtn.Content = Icons.Create(current.IsLiked ? "favorite" : "favorite_outline",
                    current.IsLiked ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 16);
            }
            else
            {
                _npCoverImg.Source = AlbumArtFactory.GetArt("glass_harbor");
                _npTitleText.Text = "Choose a song";
                _npTitleText.Foreground = _theme.OnSurface;
                _npArtistText.Text = "YouTube Music";
                _npArtistText.Foreground = _theme.OnSurfaceVariant;
                _npLikeBtn.Content = Icons.Create("favorite_outline", _theme.OnSurfaceVariant, 16);
            }

            _npShuffleBtn.Content = Icons.Create("shuffle", _audio.IsShuffle ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 16);
            _npShuffleDot.Background = _theme.SpotifyGreen;
            _npShuffleDot.Visibility = _audio.IsShuffle ? Visibility.Visible : Visibility.Hidden;

            _npPrevBtn.Content = Icons.Create("skip_previous", _theme.OnSurface, 18);
            _npPlayBtn.Background = _theme.PlayCircleBg;
            _npPlayBtn.Content = Icons.Create(_audio.IsPlaying ? "pause" : "play_arrow", _theme.PlayCircleFg, 18);
            _npNextBtn.Content = Icons.Create("skip_next", _theme.OnSurface, 18);

            bool repeatOn = _audio.RepeatMode != RepeatMode.Off;
            _npRepeatBtn.Content = Icons.Create("repeat", repeatOn ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 16);
            _npRepeatBtn.ToolTip = _audio.RepeatMode == RepeatMode.One ? "Repeat One" : (_audio.RepeatMode == RepeatMode.All ? "Repeat All" : "Repeat Off");
            _npRepeatDot.Background = _theme.SpotifyGreen;
            _npRepeatDot.Visibility = repeatOn ? Visibility.Visible : Visibility.Hidden;

            _npElapsedText.Foreground = _theme.OnSurfaceVariant;
            _npDurationText.Foreground = _theme.OnSurfaceVariant;
            _progressBg.Background = _theme.TrackRail;
            _progressFill.Background = (_isHoveringProgress || _isDraggingProgress) ? _theme.SpotifyGreen : _theme.TrackFill;

            SetFooterTabButtonStyle(_ftNowPlayingBtn, "smart_display", _rightTab == RightPanelTab.NowPlaying);
            SetFooterTabButtonStyle(_ftLyricsBtn, "lyrics", _isLyricsCenterOpen);
            SetFooterTabButtonStyle(_ftQueueBtn, "queue_music", _rightTab == RightPanelTab.Queue);
            SetFooterTabButtonStyle(_ftSoundBtn, "tune", (_settings.PlaybackSpeed != 1.0 || _settings.EqPresetIndex > 0));
            bool curDownloaded = current != null && !string.IsNullOrEmpty(current.VideoId) && _downloadedMap.ContainsKey(current.VideoId);
            SetFooterTabButtonStyle(_ftDownloadBtn, curDownloaded ? "download_done" : "download", curDownloaded);
            SetFooterTabButtonStyle(_ftNotchBtn, "dock_top", _settings.NotchEnabled);
            SetFooterTabButtonStyle(_ftMiniPlayerBtn, "crop_square", _miniPlayerWindow != null && _miniPlayerWindow.IsVisible);
            SetFooterTabButtonStyle(_ftAmbientBtn, "light_mode", _ambientController != null && _ambientController.IsActive);

            // Sync Discord Rich Presence on state changes
            if (_lastDiscordTrack != current || _lastDiscordPlaying != _audio.IsPlaying)
            {
                _lastDiscordTrack = current;
                _lastDiscordPlaying = _audio.IsPlaying;
                BetterLyricsService.UpdateDiscordPresenceAsync(current, _audio.IsPlaying, _audio.CurrentPosition, _audio.CurrentDuration, _settings.DiscordRpcEnabled);
            }

            _volumeMuteBtn.Content = Icons.Create(_audio.IsMuted || _audio.Volume <= 0.01 ? "volume_off" : "volume_up", _theme.OnSurfaceVariant, 16);
            _volumeBg.Background = _theme.TrackRail;
            _volumeFill.Background = (_isHoveringVolume || _isDraggingVolume) ? _theme.SpotifyGreen : _theme.TrackFill;
            double effectiveVol = _audio.IsMuted ? 0.0 : _audio.Volume;
            _volumeFill.Width = 94.0 * effectiveVol;

            UpdateProgressVisual(_audio.CurrentPosition, _audio.CurrentDuration);
        }

        private void SetFooterTabButtonStyle(Button btn, string iconName, bool active)
        {
            btn.Background = Brushes.Transparent;
            btn.Content = Icons.Create(iconName, active ? _theme.SpotifyGreen : _theme.OnSurfaceVariant, 16);
        }

        private void UpdateProgressVisual(TimeSpan pos, TimeSpan dur)
        {
            _npElapsedText.Text = TrackItem.FormatTime(pos);
            _npDurationText.Text = TrackItem.FormatTime(dur);

            double trackWidth = _progressTrackGrid.ActualWidth;
            if (trackWidth <= 0) trackWidth = 390.0;

            double ratio = dur.TotalMilliseconds > 0 ? (pos.TotalMilliseconds / dur.TotalMilliseconds) : 0.0;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            _progressFill.Width = trackWidth * ratio;

            // Update A-B Repeat Loop marker on progress bar
            if (_progressAbRange != null)
            {
                double? abStart = _audio.AbStartSec;
                double? abEnd = _audio.AbEndSec;
                if (abStart.HasValue && abEnd.HasValue && dur.TotalSeconds > 0)
                {
                    double startFrac = Math.Max(0, Math.Min(1, abStart.Value / dur.TotalSeconds));
                    double endFrac = Math.Max(startFrac, Math.Min(1, abEnd.Value / dur.TotalSeconds));
                    _progressAbRange.Margin = new Thickness(trackWidth * startFrac, 0, 0, 0);
                    _progressAbRange.Width = Math.Max(4, trackWidth * (endFrac - startFrac));
                    _progressAbRange.Visibility = Visibility.Visible;
                }
                else
                {
                    _progressAbRange.Visibility = Visibility.Collapsed;
                }
            }

            if (_isLyricsCenterOpen)
            {
                RenderCenterLyricsCanvas();
            }
            if (_notchWindow != null)
            {
                TrackItem ct = _audio.CurrentTrack;
                _notchWindow.RefreshProgress(pos, dur, ct != null ? ct.SyncedLyrics : null);
            }
            if (_miniPlayerWindow != null && _miniPlayerWindow.IsVisible)
            {
                _miniPlayerWindow.RefreshProgress(pos, dur);
            }
        }

        private void OpenSoundEqWindow()
        {
            var win = new YtmSoundEqWindow(
                _audio,
                _settings,
                delegate
                {
                    _theme = YtmThemeCatalog.BuildPalette(_settings.ActiveThemeId, _settings.CustomAccentHex, _isDarkMode);
                    ApplyThemeAndRefreshAll();
                },
                ShowToast,
                delegate(string q)
                {
                    _searchBox.Text = q;
                    ExecuteSearchNow(q);
                });
            win.Show();
        }

        private void OnAudioStateChanged()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                bool trackChanged = !ReferenceEquals(_lastStateTrack, _audio.CurrentTrack);
                _lastStateTrack = _audio.CurrentTrack;
                if (trackChanged) LoadWatchAndLyricsAsync(_lastStateTrack);
                else if (_lastStateTrack != null) ScheduleNextLyrics();
                _lastAudioIsPlaying = _audio.IsPlaying;

                if (trackChanged)
                {
                    RenderLibraryList();
                    if (_feedCategory == FeedCategory.Downloads || _activeDetail != null) RenderCenterFeed();
                    RenderRightPanel();
                    if (_notchWindow != null && _audio.CurrentTrack != null)
                    {
                        _notchWindow.AddNotification("Now Playing", (_audio.CurrentTrack.Title ?? "") + " · " + (_audio.CurrentTrack.Artist ?? ""), "🎧");
                    }
                }
                if (_isLyricsCenterOpen) RenderCenterLyricsCanvas();
                if (_notchWindow != null) _notchWindow.RefreshAudioState();
                if (_miniPlayerWindow != null && _miniPlayerWindow.IsVisible) _miniPlayerWindow.RefreshState();
                RefreshTransportBar();
            }));
        }

        private async void OnAudioAutoplayNeeded(TrackItem finishedTrack)
        {
            if (finishedTrack == null || string.IsNullOrEmpty(finishedTrack.VideoId)) return;
            string region = _settings.RegionCode, lang = _settings.LanguageCode;
            try
            {
                var watch = await Task.Run(() => YtMusicClient.GetWatchPlaylist(finishedTrack.VideoId, finishedTrack.PlaylistId, region, lang));
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_audio.CurrentTrack != null && _audio.CurrentTrack.Id != finishedTrack.Id) return;
                    if (watch != null && watch.Tracks != null && watch.Tracks.Count > 0)
                    {
                        var related = new List<TrackItem>();
                        for (int i = 0; i < watch.Tracks.Count && i < 15; i++)
                        {
                            var item = watch.Tracks[i];
                            if (item != null && item.VideoId != finishedTrack.VideoId) related.Add(item);
                        }
                        if (related.Count > 0)
                        {
                            int before = _audio.Queue.Count;
                            _audio.AppendRelated(related);
                            if (_audio.Queue.Count > before)
                            {
                                _audio.Next();
                                return;
                            }
                        }
                    }
                    if (_audio.Queue.Count > 1) _audio.Next();
                }));
            }
            catch
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_audio.Queue.Count > 1) _audio.Next();
                }));
            }
        }

        private void ToggleMiniPlayer()
        {
            if (_miniPlayerWindow == null)
            {
                _miniPlayerWindow = new MiniPlayerWindow(_audio, delegate
                {
                    if (_miniPlayerWindow != null) _miniPlayerWindow.Hide();
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    Show();
                    Activate();
                    RefreshTransportBar();
                });
                _miniPlayerWindow.IsVisibleChanged += delegate { RefreshTransportBar(); };
            }
            if (_miniPlayerWindow.IsVisible)
            {
                _miniPlayerWindow.Hide();
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate();
            }
            else
            {
                _miniPlayerWindow.RefreshState();
                _miniPlayerWindow.Show();
                WindowState = WindowState.Minimized;
            }
            RefreshTransportBar();
        }

        private void InitNotchWindow()
        {
            if (_notchWindow != null) return;
            _notchWindow = new NotchWindow(
                _audio,
                _settings,
                delegate
                {
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    Activate();
                },
                delegate(int styleIdx)
                {
                    _settings.LyricsStyle = styleIdx;
                    _cachedHeroLineIdx = -1;
                    _cachedHeroWordIdx = -2;
                    _lastCenterWeatherKey = null;
                    if (_isLyricsCenterOpen)
                    {
                        UpdateCenterLyricsControlPills();
                        RenderCenterLyricsCanvas();
                    }
                });
            if (_settings.NotchEnabled) _notchWindow.Show();
            _notchWindow.SyncLockWidgetVisibility();
        }

        private void ToggleNotchEnabled()
        {
            _settings.NotchEnabled = !_settings.NotchEnabled;
            _settings.Save();
            if (_notchWindow == null) InitNotchWindow();
            if (_settings.NotchEnabled)
            {
                _notchWindow.ApplyGeometrySettings();
                _notchWindow.Show();
                ShowToast("Dynamic Notch enabled at top of screen (hover to expand)");
            }
            else
            {
                _notchWindow.Hide();
                ShowToast("Dynamic Notch hidden");
            }
            RefreshTransportBar();
        }

        private void DownloadTrackForOffline(TrackItem track)
        {
            if (track == null || string.IsNullOrEmpty(track.VideoId))
            {
                ShowToast("Only catalog / YouTube tracks can be downloaded offline.");
                return;
            }
            if (_downloadingIds.Contains(track.VideoId))
            {
                ShowToast("Already downloading " + track.Title + "...");
                return;
            }
            if (_downloadedMap.ContainsKey(track.VideoId))
            {
                _feedCategory = FeedCategory.Downloads;
                ExitLyricsCenter();
                RenderCategoryPills();
                RenderCenterFeed();
                ShowToast(track.Title + " is already saved for offline playback!");
                return;
            }

            _downloadingIds.Add(track.VideoId);
            ShowToast("Downloading offline (.m4a + synced lyrics): " + track.Title);

            BetterLyricsService.SaveTrackOfflineAsync(track, _settings, _settings.LyricsOffsetMs, delegate(bool ok, string status)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _downloadingIds.Remove(track.VideoId);
                    RebuildLibraryEntries();
                    RenderLibraryList();
                    if (_feedCategory == FeedCategory.Downloads || _activeDetail != null) RenderCenterFeed();
                    RefreshTransportBar();
                    ShowToast(status);
                    if (_notchWindow != null && ok)
                    {
                        _notchWindow.AddNotification("Downloaded Offline", track.Title + " ready with lyrics", "⬇️");
                    }
                }));
            });
        }

        private void RenderDownloadsView()
        {
            RebuildLibraryEntries();
            Border hero = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = _theme.QuickTileBg,
                BorderBrush = _theme.Divider,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 18)
            };
            Grid hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel hMeta = new StackPanel();
            hMeta.Children.Add(new TextBlock
            {
                Text = "OFFLINE LIBRARY",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.SpotifyGreen,
                Margin = new Thickness(0, 0, 0, 4)
            });
            hMeta.Children.Add(new TextBlock
            {
                Text = "Offline Downloads (.m4a + Synced Lyrics)",
                FontFamily = ThemePalette.HeadlineFont,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = _theme.OnSurface
            });
            hMeta.Children.Add(new TextBlock
            {
                Text = string.Format("{0} saved song(s) · Stored in {1}", _offlineDownloads.Count, BetterLyricsService.GetDownloadsDir(_settings)),
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                Foreground = _theme.OnSurfaceVariant,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetColumn(hMeta, 0);
            hg.Children.Add(hMeta);

            StackPanel hBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (_offlineDownloads.Count > 0)
            {
                Border playAll = new Border { CornerRadius = new CornerRadius(999), Background = _theme.SpotifyGreen, Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand };
                playAll.Child = new TextBlock { Text = "▶ Play Offline", FontFamily = ThemePalette.BodyFont, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = _theme.OnSpotifyGreen };
                playAll.MouseLeftButtonUp += delegate
                {
                    _audio.ReplaceQueue(_offlineDownloads);
                    PlayTrackAndLoadWatchLyrics(_offlineDownloads[0]);
                };
                hBtns.Children.Add(playAll);
            }
            Border openDir = new Border { CornerRadius = new CornerRadius(999), Background = _theme.ElevatedBg, Padding = new Thickness(14, 8, 14, 8), Cursor = Cursors.Hand };
            openDir.Child = new TextBlock { Text = "Open Folder", FontFamily = ThemePalette.BodyFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _theme.OnSurface };
            openDir.MouseLeftButtonUp += delegate
            {
                try { Process.Start("explorer.exe", BetterLyricsService.GetDownloadsDir(_settings)); } catch { }
            };
            hBtns.Children.Add(openDir);
            Grid.SetColumn(hBtns, 1);
            hg.Children.Add(hBtns);
            hero.Child = hg;
            _feedContentPanel.Children.Add(hero);

            if (_offlineDownloads.Count == 0)
            {
                Border empty = new Border { CornerRadius = new CornerRadius(8), Background = _theme.CardBg, Padding = new Thickness(20) };
                empty.Child = new TextBlock
                {
                    Text = "No offline songs yet. Click the ⬇ Download icon next to any song or in the bottom player bar to save real .m4a audio, album cover, and synced .lrc lyrics for offline playback.",
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 13,
                    Foreground = _theme.OnSurfaceVariant,
                    TextWrapping = TextWrapping.Wrap
                };
                _feedContentPanel.Children.Add(empty);
                return;
            }

            StackPanel rows = new StackPanel();
            TrackItem current = _audio.CurrentTrack;
            for (int i = 0; i < _offlineDownloads.Count; i++)
            {
                TrackItem dl = _offlineDownloads[i];
                bool isCurrent = current != null && current.VideoId == dl.VideoId;
                Border row = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 4),
                    Background = isCurrent ? _theme.ElevatedBg : _theme.CardBg,
                    Cursor = Cursors.Hand
                };
                Grid rg = new Grid();
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Border artWrap = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(5), ClipToBounds = true };
                Image aImg = new Image { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(aImg, BitmapScalingMode.LowQuality);
                AlbumArtFactory.BindArt(aImg, dl.ArtKey, dl.ArtworkUrl);
                artWrap.Child = aImg;
                Grid.SetColumn(artWrap, 0);
                rg.Children.Add(artWrap);

                StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                meta.Children.Add(new TextBlock
                {
                    Text = dl.Title ?? "Offline Track",
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isCurrent ? _theme.SpotifyGreen : _theme.OnSurface
                });
                bool hasLrc = dl.SyncedLyrics != null && dl.SyncedLyrics.Count > 0;
                meta.Children.Add(new TextBlock
                {
                    Text = (dl.Artist ?? "Artist") + " · Offline .M4A" + (hasLrc ? " + Synced LRC Lyrics" : ""),
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 12,
                    Foreground = _theme.OnSurfaceVariant
                });
                Grid.SetColumn(meta, 2);
                rg.Children.Add(meta);

                Border badge = new Border { CornerRadius = new CornerRadius(999), Background = new SolidColorBrush(Color.FromArgb(40, 29, 185, 84)), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                badge.Child = new TextBlock { Text = hasLrc ? "OFFLINE · LRC" : "OFFLINE", FontFamily = ThemePalette.MonoFont, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = _theme.SpotifyGreen };
                Grid.SetColumn(badge, 3);
                rg.Children.Add(badge);

                Border delBtn = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Delete offline copy", Cursor = Cursors.Hand };
                delBtn.Child = new TextBlock { Text = "✕", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = _theme.OnSurfaceVariant, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                delBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    BetterLyricsService.DeleteDownloadedTrack(dl, _settings);
                    RebuildLibraryEntries();
                    RenderLibraryList();
                    RenderCenterFeed();
                    RefreshTransportBar();
                    ShowToast("Removed offline copy of " + dl.Title);
                };
                Grid.SetColumn(delBtn, 4);
                rg.Children.Add(delBtn);

                row.Child = rg;
                row.MouseLeftButtonUp += delegate { PlayTrackAndLoadWatchLyrics(dl); };
                _feedContentPanel.Children.Add(row);
            }
            if (rows.Children.Count > 0) _feedContentPanel.Children.Add(rows);
        }

        private void OnAudioProgressChanged(TimeSpan pos, TimeSpan dur)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!_isDraggingProgress)
                {
                    UpdateProgressVisual(pos, dur);
                }
            }));
        }

        private void OnProgressMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingProgress = true;
            _progressFill.Background = _theme.SpotifyGreen;
            _progressTrackGrid.CaptureMouse();
            SeekFromMouse(e.GetPosition(_progressTrackGrid).X);
        }

        private void OnProgressMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingProgress) SeekFromMouse(e.GetPosition(_progressTrackGrid).X);
        }

        private void OnProgressMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingProgress)
            {
                SeekFromMouse(e.GetPosition(_progressTrackGrid).X);
                _isDraggingProgress = false;
                if (!_isHoveringProgress) _progressFill.Background = _theme.TrackFill;
                _progressTrackGrid.ReleaseMouseCapture();
            }
        }

        private void SeekFromMouse(double x)
        {
            double w = _progressTrackGrid.ActualWidth;
            if (w <= 0) return;
            double ratio = x / w;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            TimeSpan dur = _audio.CurrentDuration;
            _audio.Seek(TimeSpan.FromMilliseconds(dur.TotalMilliseconds * ratio));
        }

        private void OnVolumeMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingVolume = true;
            _volumeFill.Background = _theme.SpotifyGreen;
            _volumeTrackGrid.CaptureMouse();
            SetVolumeFromMouse(e.GetPosition(_volumeTrackGrid).X);
        }

        private void OnVolumeMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingVolume) SetVolumeFromMouse(e.GetPosition(_volumeTrackGrid).X);
        }

        private void OnVolumeMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingVolume)
            {
                SetVolumeFromMouse(e.GetPosition(_volumeTrackGrid).X);
                _isDraggingVolume = false;
                if (!_isHoveringVolume) _volumeFill.Background = _theme.TrackFill;
                _volumeTrackGrid.ReleaseMouseCapture();
            }
        }

        private void SetVolumeFromMouse(double x)
        {
            double w = _volumeTrackGrid.ActualWidth;
            if (w <= 0) w = 94.0;
            _audio.SetVolume(x / w);
        }

        private void OpenLocalFilesDialog()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Open Audio Files";
            dlg.Multiselect = true;
            dlg.Filter = "Audio Files (*.flac;*.wav;*.mp3;*.m4a;*.aac;*.wma)|*.flac;*.wav;*.mp3;*.m4a;*.aac;*.wma|All Files (*.*)|*.*";
            if (dlg.ShowDialog(this) == true)
            {
                ImportAudioFiles(dlg.FileNames, true);
            }
        }

        private void OnFilesDropped(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                ImportAudioFiles(files, true);
            }
        }

        private void ImportAudioFiles(string[] paths, bool playFirst)
        {
            if (paths == null || paths.Length == 0) return;
            int added = 0;
            TrackItem firstNew = null;

            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (Directory.Exists(path))
                {
                    string[] dirFiles = Directory.GetFiles(path);
                    for (int j = 0; j < dirFiles.Length; j++)
                    {
                        if (IsSupportedAudio(dirFiles[j]))
                        {
                            TrackItem t = RegisterLocalTrack(dirFiles[j]);
                            if (firstNew == null) firstNew = t;
                            added++;
                        }
                    }
                }
                else if (File.Exists(path) && IsSupportedAudio(path))
                {
                    TrackItem t = RegisterLocalTrack(path);
                    if (firstNew == null) firstNew = t;
                    added++;
                }
            }

            if (added > 0)
            {
                RebuildLibraryEntries();
                if (playFirst && firstNew != null)
                {
                    _audio.AddTrackToQueue(firstNew, true);
                }
                else
                {
                    RenderLibraryList();
                    RenderCenterFeed();
                    RenderRightPanel();
                }
                ShowToast(string.Format("Added {0} local audio {1}", added, added == 1 ? "track" : "tracks"));
            }
            else
            {
                ShowToast("No supported audio files (.flac, .wav, .mp3, .m4a, .aac, .wma)");
            }
        }

        private TrackItem RegisterLocalTrack(string filePath)
        {
            TrackItem track = AudioEngine.CreateTrackFromFile(filePath);
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (_catalog[i].Id == track.Id) return _catalog[i];
            }
            _catalog.Insert(0, track);
            _audio.AddTrackToQueue(track, false);
            return track;
        }

        private static bool IsSupportedAudio(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".flac" || ext == ".wav" || ext == ".mp3" || ext == ".m4a" || ext == ".aac" || ext == ".wma";
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            _rootShell.Padding = WindowState == WindowState.Maximized ? new Thickness(6) : new Thickness(0);
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_searchBox.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.Escape)
                {
                    _suggestPopupOverlay.Visibility = Visibility.Collapsed;
                    _searchBox.Text = string.Empty;
                    Keyboard.ClearFocus();
                    e.Handled = true;
                }
                return;
            }

            if (e.Key == Key.Escape)
            {
                if (_settingsModalOverlay.Visibility == Visibility.Visible)
                {
                    _settingsModalOverlay.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                    return;
                }
                if (_isLyricsCenterOpen)
                {
                    ExitLyricsCenter();
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Space)
            {
                _audio.TogglePlay();
                e.Handled = true;
            }
            else if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                _searchBox.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.O && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                OpenLocalFilesDialog();
                e.Handled = true;
            }
            else if (e.Key == Key.M && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ToggleMiniPlayer();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                _audio.Seek(_audio.CurrentPosition.Add(TimeSpan.FromSeconds(5)));
                e.Handled = true;
            }
            else if (e.Key == Key.Left)
            {
                _audio.Seek(_audio.CurrentPosition.Subtract(TimeSpan.FromSeconds(5)));
                e.Handled = true;
            }
        }

        private void ShowToast(string message)
        {
            _toastText = message;
            _toastLabel.Text = _toastText;
            _toastBanner.Visibility = Visibility.Visible;

            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(2.8);
            timer.Tick += delegate
            {
                timer.Stop();
                if (_toastLabel.Text == message)
                {
                    _toastBanner.Visibility = Visibility.Collapsed;
                }
            };
            timer.Start();
        }

        private Button CreateCircleIconButton(double size, string tooltip)
        {
            Button btn = new Button
            {
                Width = size,
                Height = size,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            btn.Template = CreateRoundedButtonTemplate(999);
            return btn;
        }

        private Button CreateCaptionButton(string tooltip)
        {
            Button btn = new Button
            {
                Width = 30,
                Height = 28,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Margin = new Thickness(2, 0, 0, 0)
            };
            btn.Template = CreateRoundedButtonTemplate(4);
            return btn;
        }

        private static ControlTemplate CreateCleanTextBoxTemplate()
        {
            ControlTemplate tpl = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory sv = new FrameworkElementFactory(typeof(ScrollViewer));
            sv.Name = "PART_ContentHost";
            sv.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
            sv.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            tpl.VisualTree = sv;
            return tpl;
        }

        private static ControlTemplate CreateRoundedButtonTemplate(double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            tpl.VisualTree = border;
            return tpl;
        }

        private static void ApplyTagActions(DependencyObject root, Action<FrameworkElement, string> action)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                FrameworkElement fe = child as FrameworkElement;
                if (fe != null && fe.Tag is string)
                {
                    action(fe, (string)fe.Tag);
                }
                ApplyTagActions(child, action);
            }
        }
    }
}
