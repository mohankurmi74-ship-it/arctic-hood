using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace Sonora
{
    /// <summary>
    /// Native ytm-rs Sound, 10-Band EQ, SponsorBlock, Sleep Timer & Connected Services Hub.
    /// </summary>
    public sealed class YtmSoundEqWindow : Window
    {
        private readonly AudioEngine _audio;
        private readonly AppSettings _settings;
        private readonly Action _onSettingsChanged;
        private readonly Action<string> _onToast;
        private readonly Action<string> _onSearchSpotifyTrack;

        private readonly Slider[] _bandSliders = new Slider[10];
        private readonly TextBlock[] _bandValueLabels = new TextBlock[10];
        private ComboBox _presetBox;
        private Slider _speedSlider;
        private TextBlock _speedLabel;
        private CheckBox _keepPitchCb, _normCb, _sponsorCb, _hideExpCb, _keepScreenCb, _discordCb, _smartShuffleCb;
        private TextBox _lbTokenBox, _lfmUserBox, _spotifyBox, _jamBox;

        public YtmSoundEqWindow(
            AudioEngine audio,
            AppSettings settings,
            Action onSettingsChanged,
            Action<string> onToast,
            Action<string> onSearchSpotifyTrack)
        {
            _audio = audio;
            _settings = settings;
            _onSettingsChanged = onSettingsChanged;
            _onToast = onToast;
            _onSearchSpotifyTrack = onSearchSpotifyTrack;

            Title = "Arctic hood - Sound, 10-Band EQ & ytm-rs Services";
            Width = 660;
            Height = 680;
            MinWidth = 560;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(18, 18, 22));
            Foreground = Brushes.White;

            BuildUi();
        }

        private void BuildUi()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel root = new StackPanel { Margin = new Thickness(24) };

            // Header
            StackPanel hdr = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            hdr.Children.Add(new TextBlock { Text = "Audio, Equalizer & ytm-rs Services", FontFamily = ThemePalette.HeadlineFont, FontSize = 22, FontWeight = FontWeights.Bold });
            hdr.Children.Add(new TextBlock { Text = "10-band graphic EQ, speed/pitch, SponsorBlock, sleep timer, Discord RPC & playlist transfer", FontFamily = ThemePalette.BodyFont, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 180)), Margin = new Thickness(0, 3, 0, 0) });
            root.Children.Add(hdr);

            // 1. 10-Band Graphic EQ Card
            Border eqCard = MakeCard();
            StackPanel eqStack = new StackPanel();
            Grid eqTop = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            eqTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            eqTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            eqTop.Children.Add(new TextBlock { Text = "10-Band Graphic Equalizer", FontWeight = FontWeights.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });

            _presetBox = new ComboBox { Width = 160, VerticalContentAlignment = VerticalAlignment.Center };
            foreach (YtmEqPreset p in YtmEqCatalog.Presets) _presetBox.Items.Add(p.Name);
            _presetBox.SelectedIndex = Math.Max(0, Math.Min(YtmEqCatalog.Presets.Length - 1, _settings.EqPresetIndex));
            _presetBox.SelectionChanged += delegate
            {
                int idx = _presetBox.SelectedIndex;
                if (idx >= 0 && idx < YtmEqCatalog.Presets.Length)
                {
                    _settings.EqPresetIndex = idx;
                    double[] g = YtmEqCatalog.Presets[idx].Gains;
                    for (int i = 0; i < 10; i++)
                    {
                        _settings.EqBands[i] = g[i];
                        if (_bandSliders[i] != null) _bandSliders[i].Value = g[i];
                    }
                    PushSoundUpdate();
                }
            };
            Grid.SetColumn(_presetBox, 1);
            eqTop.Children.Add(_presetBox);
            eqStack.Children.Add(eqTop);

            Grid bandsGrid = new Grid { Height = 155 };
            string[] bandNames = { "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" };
            for (int i = 0; i < 10; i++)
            {
                bandsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                int bIdx = i;
                Grid col = new Grid();
                col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                double curVal = (_settings.EqBands != null && _settings.EqBands.Length == 10) ? _settings.EqBands[i] : 0;
                TextBlock vLbl = new TextBlock { Text = string.Format("{0:+0.#;-0.#;0}", curVal), FontFamily = ThemePalette.MonoFont, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(185, 225, 200)) };
                _bandValueLabels[i] = vLbl;
                Grid.SetRow(vLbl, 0);
                col.Children.Add(vLbl);

                Slider sl = new Slider
                {
                    Orientation = Orientation.Vertical,
                    Minimum = -12,
                    Maximum = 12,
                    Value = curVal,
                    TickFrequency = 3,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 6, 0, 6)
                };
                sl.ValueChanged += delegate
                {
                    double rounded = Math.Round(sl.Value * 2.0) / 2.0;
                    _settings.EqBands[bIdx] = rounded;
                    vLbl.Text = string.Format("{0:+0.#;-0.#;0}", rounded);
                    PushSoundUpdate();
                };
                _bandSliders[i] = sl;
                Grid.SetRow(sl, 1);
                col.Children.Add(sl);

                TextBlock fLbl = new TextBlock { Text = bandNames[i], FontFamily = ThemePalette.MonoFont, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(165, 165, 175)) };
                Grid.SetRow(fLbl, 2);
                col.Children.Add(fLbl);

                Grid.SetColumn(col, i);
                bandsGrid.Children.Add(col);
            }
            eqStack.Children.Add(bandsGrid);
            eqCard.Child = eqStack;
            root.Children.Add(eqCard);

            // 2. Speed, Pitch, Playback & Sleep Timer Card
            Border playCard = MakeCard();
            StackPanel playStack = new StackPanel();
            playStack.Children.Add(new TextBlock { Text = "Playback Speed, Smart Controls & SponsorBlock", FontWeight = FontWeights.Bold, FontSize = 15, Margin = new Thickness(0, 0, 0, 10) });

            Grid speedRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            speedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            speedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            speedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            speedRow.Children.Add(new TextBlock { Text = "Speed", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), FontSize = 13 });
            _speedSlider = new Slider { Minimum = 0.5, Maximum = 2.0, SmallChange = 0.05, LargeChange = 0.1, Value = Math.Max(0.5, Math.Min(2.0, _settings.PlaybackSpeed)), VerticalAlignment = VerticalAlignment.Center };
            _speedLabel = new TextBlock { Text = string.Format("{0:0.00}x", _speedSlider.Value), FontFamily = ThemePalette.MonoFont, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            _speedSlider.ValueChanged += delegate
            {
                _settings.PlaybackSpeed = Math.Round(_speedSlider.Value, 2);
                _speedLabel.Text = string.Format("{0:0.00}x", _settings.PlaybackSpeed);
                PushSoundUpdate();
            };
            Grid.SetColumn(_speedSlider, 1);
            Grid.SetColumn(_speedLabel, 2);
            speedRow.Children.Add(_speedSlider);
            speedRow.Children.Add(_speedLabel);
            playStack.Children.Add(speedRow);

            _keepPitchCb = MakeCheck("Preserve vocal pitch when changing speed (uncheck for vinyl pitch effect)", _settings.PreservePitch, delegate(bool c) { _settings.PreservePitch = c; PushSoundUpdate(); });
            _normCb = MakeCheck("Normalize volume (dynamic loudness compression)", _settings.VolumeNormalize, delegate(bool c) { _settings.VolumeNormalize = c; PushSoundUpdate(); });
            _smartShuffleCb = MakeCheck("Smart Shuffle (mix recommended similar tracks into queue)", _settings.SmartShuffle, delegate(bool c) { _settings.SmartShuffle = c; if (c != _audio.IsSmartShuffle) _audio.ToggleSmartShuffle(); });
            _sponsorCb = MakeCheck("SponsorBlock: Automatically skip non-music intros, skits & promos in music videos", _settings.SponsorBlockEnabled, delegate(bool c) { _settings.SponsorBlockEnabled = c; _audio.SponsorBlockEnabled = c; });
            _hideExpCb = MakeCheck("Hide Explicit (E) songs across Home, Charts & Search", _settings.HideExplicit, delegate(bool c) { _settings.HideExplicit = c; if (_onSettingsChanged != null) _onSettingsChanged(); });
            _keepScreenCb = MakeCheck("Keep display awake while music is playing", _settings.KeepScreenOn, delegate(bool c) { _settings.KeepScreenOn = c; _audio.KeepScreenOn = c; });

            playStack.Children.Add(_keepPitchCb);
            playStack.Children.Add(_normCb);
            playStack.Children.Add(_smartShuffleCb);
            playStack.Children.Add(_sponsorCb);
            playStack.Children.Add(_hideExpCb);
            playStack.Children.Add(_keepScreenCb);

            // Sleep Timer buttons
            StackPanel sleepRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 2) };
            sleepRow.Children.Add(new TextBlock { Text = "Sleep Timer:", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 200)) });
            int[] mins = { 0, 15, 30, 45, 60 };
            foreach (int m in mins)
            {
                int minVal = m;
                Button b = MakeSmallBtn(m == 0 ? "Off" : (m + "m"));
                b.Click += delegate
                {
                    _audio.SetSleepTimer(minVal);
                    if (_onToast != null) _onToast(minVal == 0 ? "Sleep timer off" : ("Sleep timer: " + minVal + " min"));
                };
                sleepRow.Children.Add(b);
            }
            playStack.Children.Add(sleepRow);
            playCard.Child = playStack;
            root.Children.Add(playCard);

            // 3. Connected Services (Discord RPC, Last.fm, ListenBrainz, Jam, Spotify Transfer)
            Border svcCard = MakeCard();
            StackPanel svcStack = new StackPanel();
            svcStack.Children.Add(new TextBlock { Text = "Connected Services & Listen Together", FontWeight = FontWeights.Bold, FontSize = 15, Margin = new Thickness(0, 0, 0, 10) });

            _discordCb = MakeCheck("Discord Rich Presence ('Listening to Song' via local Discord IPC)", _settings.DiscordRpcEnabled, delegate(bool c)
            {
                _settings.DiscordRpcEnabled = c;
                BetterLyricsService.UpdateDiscordPresenceAsync(_audio.CurrentTrack, _audio.IsPlaying, _audio.CurrentPosition, _audio.CurrentDuration, c);
            });
            svcStack.Children.Add(_discordCb);

            Grid lfmRow = MakeInputRow("Last.fm User", _settings.LastFmUser ?? "", out _lfmUserBox, "Save", delegate
            {
                _settings.LastFmUser = _lfmUserBox.Text.Trim();
                _settings.Save();
                if (_onToast != null) _onToast("Last.fm profile saved: " + _settings.LastFmUser);
            });
            svcStack.Children.Add(lfmRow);

            Grid lbRow = MakeInputRow("ListenBrainz Token", _settings.ListenBrainzToken ?? "", out _lbTokenBox, "Save", delegate
            {
                _settings.ListenBrainzToken = _lbTokenBox.Text.Trim();
                _settings.Save();
                if (_onToast != null) _onToast("ListenBrainz token saved");
            });
            svcStack.Children.Add(lbRow);

            string jamCode = "SONORA-" + (Environment.TickCount & 0xFFFF).ToString("X4");
            Grid jamRow = MakeInputRow("Listen Together (Jam)", jamCode, out _jamBox, "Copy Invite Link", delegate
            {
                string link = "https://music.youtube.com/watch?v=" + (_audio.CurrentTrack != null ? _audio.CurrentTrack.VideoId : "") + "&sonora_jam=" + _jamBox.Text.Trim();
                try { Clipboard.SetText(link); } catch { }
                if (_onToast != null) _onToast("Jam invite copied: " + _jamBox.Text.Trim());
            });
            svcStack.Children.Add(jamRow);

            Grid spRow = MakeInputRow("Spotify Transfer (Song/URL)", "", out _spotifyBox, "Find & Queue", delegate
            {
                string q = _spotifyBox.Text != null ? _spotifyBox.Text.Trim() : "";
                if (!string.IsNullOrEmpty(q) && _onSearchSpotifyTrack != null)
                {
                    _onSearchSpotifyTrack(q);
                    if (_onToast != null) _onToast("Matching on YouTube Music: " + q);
                }
            });
            svcStack.Children.Add(spRow);

            StackPanel expRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            Button expBtn = MakeSmallBtn("Export Settings JSON");
            expBtn.Click += delegate
            {
                SaveFileDialog dlg = new SaveFileDialog { Filter = "Arctic hood Settings (*.json)|*.json", FileName = "sonora-settings.json" };
                if (dlg.ShowDialog(this) == true)
                {
                    _settings.Save();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    File.WriteAllText(dlg.FileName, ser.Serialize(_settings), Encoding.UTF8);
                    if (_onToast != null) _onToast("Exported settings to " + System.IO.Path.GetFileName(dlg.FileName));
                }
            };
            Button impBtn = MakeSmallBtn("Import Settings JSON");
            impBtn.Click += delegate
            {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "Arctic hood Settings (*.json)|*.json" };
                if (dlg.ShowDialog(this) == true)
                {
                    try
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        AppSettings imported = ser.Deserialize<AppSettings>(File.ReadAllText(dlg.FileName, Encoding.UTF8));
                        if (imported != null)
                        {
                            _settings.ActiveThemeId = imported.ActiveThemeId ?? _settings.ActiveThemeId;
                            _settings.DarkMode = imported.DarkMode;
                            _settings.SponsorBlockEnabled = imported.SponsorBlockEnabled;
                            _settings.HideExplicit = imported.HideExplicit;
                            _settings.PlaybackSpeed = imported.PlaybackSpeed > 0 ? imported.PlaybackSpeed : 1.0;
                            if (imported.EqBands != null && imported.EqBands.Length == 10) _settings.EqBands = imported.EqBands;
                            _settings.Save();
                            if (_onSettingsChanged != null) _onSettingsChanged();
                            if (_onToast != null) _onToast("Imported settings from " + System.IO.Path.GetFileName(dlg.FileName));
                            Close();
                        }
                    }
                    catch { MessageBox.Show("Invalid settings JSON file."); }
                }
            };
            expRow.Children.Add(expBtn);
            expRow.Children.Add(impBtn);
            svcStack.Children.Add(expRow);

            svcCard.Child = svcStack;
            root.Children.Add(svcCard);

            sv.Content = root;
            Content = sv;
            Closed += delegate { _settings.Save(); };
        }

        private void PushSoundUpdate()
        {
            _audio.ApplySoundSettings(_settings.PlaybackSpeed, _settings.PreservePitch, _settings.EqBands, _settings.VolumeNormalize);
        }

        private Border MakeCard()
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(28, 28, 34)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(48, 48, 58)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 14)
            };
        }

        private CheckBox MakeCheck(string text, bool init, Action<bool> onChanged)
        {
            CheckBox cb = new CheckBox { Content = text, IsChecked = init, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 7), FontSize = 12 };
            cb.Checked += delegate { onChanged(true); };
            cb.Unchecked += delegate { onChanged(false); };
            return cb;
        }

        private Grid MakeInputRow(string label, string initVal, out TextBox box, string btnText, Action onClick)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 210)) });
            box = new TextBox { Text = initVal, Background = new SolidColorBrush(Color.FromRgb(18, 18, 22)), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(64, 64, 76)), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
            Grid.SetColumn(box, 1);
            g.Children.Add(box);

            Button b = MakeSmallBtn(btnText);
            b.Click += delegate { onClick(); };
            Grid.SetColumn(b, 2);
            g.Children.Add(b);
            return g;
        }

        private Button MakeSmallBtn(string text)
        {
            return new Button
            {
                Content = text,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 0),
                Background = new SolidColorBrush(Color.FromRgb(46, 46, 56)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(70, 70, 84)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                FontSize = 11
            };
        }
    }

    /// <summary>
    /// Frosted glass slide-over Lyrics Management Drawer (Sources, Sync, Romanization/Translation, 30 ytm-rs Themes).
    /// </summary>
    public static class LyricsStudioDrawer
    {
        public static void Populate(
            StackPanel host,
            TrackItem current,
            AppSettings settings,
            bool isOverlayOn,
            bool isAmbientOn,
            Action onClose,
            Action onRefreshLyrics,
            Action onRefreshTranslations,
            Action onImportLrc,
            Action onCopyLyrics,
            Action onSaveOffline,
            Action onToggleOverlay,
            Action onToggleAmbient,
            Action onOpenAmbientCustomizer,
            Action onOpenStageWindow,
            Action<string> onSelectTheme,
            Action onToggleDarkLight,
            Action onRedrawLyrics)
        {
            host.Children.Clear();

            // Header Row
            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel hTitles = new StackPanel();
            hTitles.Children.Add(new TextBlock { Text = "Lyrics Studio", FontFamily = ThemePalette.HeadlineFont, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            hTitles.Children.Add(new TextBlock { Text = "Better Lyrics, Translation, Sync & 30 ytm-rs Themes", FontFamily = ThemePalette.BodyFont, FontSize = 11, Foreground = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)) });
            hdr.Children.Add(hTitles);

            Border closeBtn = PillButton("✕", false, onClose);
            Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(closeBtn);
            host.Children.Add(hdr);

            // Section 1: Active Lyrics Sources
            host.Children.Add(SectionLabel("LYRICS SOURCES (CLICK TO PIN FOR THIS SONG)"));
            WrapPanel srcWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            if (current != null && current.LyricsSources != null && current.LyricsSources.Count > 0)
            {
                foreach (LyricSourceData s in current.LyricsSources)
                {
                    LyricSourceData captured = s;
                    bool isActive = current.ActiveLyricsProviderKey == s.ProviderKey;
                    Border b = PillButton(s.ProviderName + " · " + s.BadgeText, isActive, delegate
                    {
                        BetterLyricsService.ApplySource(current, captured);
                        settings.SetPinnedSource(current.VideoId, captured.ProviderKey);
                        settings.Save();
                        onRefreshTranslations();
                        onRedrawLyrics();
                    });
                    b.Margin = new Thickness(0, 0, 6, 6);
                    srcWrap.Children.Add(b);
                }
            }
            else
            {
                srcWrap.Children.Add(new TextBlock { Text = "Fetching multi-source lyrics...", FontSize = 12, Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)) });
            }
            host.Children.Add(srcWrap);

            WrapPanel srcActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            srcActions.Children.Add(PillButton("↻ Re-fetch", false, onRefreshLyrics));
            srcActions.Children.Add(PillButton(settings.NetEaseLyricsEnabled ? "✓ NetEase On" : "+ NetEase", settings.NetEaseLyricsEnabled, delegate
            {
                settings.NetEaseLyricsEnabled = !settings.NetEaseLyricsEnabled;
                settings.Save();
                onRefreshLyrics();
            }));
            srcActions.Children.Add(PillButton("Load .lrc", false, onImportLrc));
            srcActions.Children.Add(PillButton("Copy Text", false, onCopyLyrics));
            srcActions.Children.Add(PillButton("Save Offline .lrc", false, onSaveOffline));
            host.Children.Add(srcActions);

            // Section 2: Translation & Romanization
            host.Children.Add(SectionLabel("ROMANIZATION & TRANSLATION"));
            WrapPanel trRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            trRow.Children.Add(PillButton(settings.LyricsRomanize ? "✓ Romanize" : "Romanize", settings.LyricsRomanize, delegate
            {
                settings.LyricsRomanize = !settings.LyricsRomanize;
                settings.Save();
                onRefreshTranslations();
                onRedrawLyrics();
            }));
            trRow.Children.Add(PillButton(settings.LyricsTranslate ? "✓ Translate" : "Translate", settings.LyricsTranslate, delegate
            {
                settings.LyricsTranslate = !settings.LyricsTranslate;
                settings.Save();
                onRefreshTranslations();
                onRedrawLyrics();
            }));
            host.Children.Add(trRow);

            WrapPanel langWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            string[] langs = { "en", "hi", "ja", "ko", "es", "fr", "de", "pt" };
            foreach (string lg in langs)
            {
                string capturedLang = lg;
                bool sel = string.Equals(settings.LyricsTranslateLang, lg, StringComparison.OrdinalIgnoreCase);
                Border lb = PillButton(lg.ToUpperInvariant(), sel, delegate
                {
                    settings.LyricsTranslateLang = capturedLang;
                    settings.LyricsTranslate = true;
                    settings.Save();
                    if (current != null && current.SyncedLyrics != null)
                    {
                        foreach (SyncedLyricLine line in current.SyncedLyrics) line.Translation = null;
                    }
                    onRefreshTranslations();
                    onRedrawLyrics();
                });
                lb.Margin = new Thickness(0, 0, 5, 5);
                langWrap.Children.Add(lb);
            }
            host.Children.Add(langWrap);

            // Section 3: Timing Offset (Per-Song + Global)
            host.Children.Add(SectionLabel("TIMING OFFSET (PER-SONG & BLUETOOTH DELAY)"));
            int songOff = current != null ? settings.GetSongOffsetMs(current.VideoId, current.ActiveLyricsProviderKey) : 0;
            WrapPanel syncRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            syncRow.Children.Add(PillButton("-0.10s", false, delegate
            {
                if (current == null) return;
                settings.SetSongOffsetMs(current.VideoId, current.ActiveLyricsProviderKey, songOff - 100);
                settings.Save();
                onRedrawLyrics();
            }));
            syncRow.Children.Add(new TextBlock
            {
                Text = string.Format("Song {0:+0.00;-0.00;0.00}s", songOff / 1000.0),
                FontFamily = ThemePalette.MonoFont,
                FontSize = 11,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 4)
            });
            syncRow.Children.Add(PillButton("+0.10s", false, delegate
            {
                if (current == null) return;
                settings.SetSongOffsetMs(current.VideoId, current.ActiveLyricsProviderKey, songOff + 100);
                settings.Save();
                onRedrawLyrics();
            }));
            syncRow.Children.Add(PillButton("Reset", false, delegate
            {
                if (current == null) return;
                settings.SetSongOffsetMs(current.VideoId, current.ActiveLyricsProviderKey, 0);
                settings.Save();
                onRedrawLyrics();
            }));
            syncRow.Children.Add(PillButton(string.Format("Global {0:+0.00;-0.00;0.00}s", settings.LyricsOffsetMs / 1000.0), false, delegate
            {
                settings.LyricsOffsetMs = settings.LyricsOffsetMs == 0 ? -250 : (settings.LyricsOffsetMs == -250 ? 250 : 0);
                settings.Save();
                onRedrawLyrics();
            }));
            host.Children.Add(syncRow);

            // Section 4: Text, Visualizers & Windows
            host.Children.Add(SectionLabel("EFFECTS, OVERLAY & AMBIENT"));
            WrapPanel fxRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            fxRow.Children.Add(PillButton("A-", false, delegate
            {
                settings.LyricsScale = Math.Max(0.7, settings.LyricsScale - 0.1);
                settings.Save();
                onRedrawLyrics();
            }));
            fxRow.Children.Add(PillButton("A+", false, delegate
            {
                settings.LyricsScale = Math.Min(1.6, settings.LyricsScale + 0.1);
                settings.Save();
                onRedrawLyrics();
            }));
            fxRow.Children.Add(PillButton(settings.ShowVisualizer ? "✓ Visualizer" : "Visualizer", settings.ShowVisualizer, delegate
            {
                settings.ShowVisualizer = !settings.ShowVisualizer;
                settings.Save();
                onRedrawLyrics();
            }));
            fxRow.Children.Add(PillButton(isOverlayOn ? "✓ Desktop Overlay" : "Desktop Overlay", isOverlayOn, onToggleOverlay));
            fxRow.Children.Add(PillButton(isAmbientOn ? "✓ Ambient Edge" : "Ambient Edge", isAmbientOn, onToggleAmbient));
            fxRow.Children.Add(PillButton("Ambient Setup", false, onOpenAmbientCustomizer));
            fxRow.Children.Add(PillButton("Verci Window", false, onOpenStageWindow));
            fxRow.Children.Add(PillButton(settings.DarkMode ? "☀ Light Mode" : "☾ Dark Mode", false, onToggleDarkLight));
            host.Children.Add(fxRow);

            // Section 5: All 30 ytm-rs / Better Lyrics Themes
            host.Children.Add(SectionLabel("30 BETTER LYRICS & YTM-RS THEMES"));
            WrapPanel themeGrid = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            foreach (YtmThemePreset t in YtmThemeCatalog.All)
            {
                YtmThemePreset captured = t;
                bool active = string.Equals(settings.ActiveThemeId, t.Id, StringComparison.OrdinalIgnoreCase);

                Border card = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    Background = active ? new SolidColorBrush(Color.FromRgb(29, 185, 84)) : new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)),
                    BorderBrush = active ? Brushes.White : new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    ToolTip = t.Blurb + " — by " + t.Creators
                };

                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Color dotCol = YtmThemeCatalog.ResolveAccent(t, null, true);
                sp.Children.Add(new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = new SolidColorBrush(dotCol),
                    Margin = new Thickness(0, 0, 6, 0)
                });
                sp.Children.Add(new TextBlock
                {
                    Text = t.Name,
                    FontFamily = ThemePalette.BodyFont,
                    FontSize = 11,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = active ? Brushes.Black : Brushes.White
                });
                card.Child = sp;
                card.MouseLeftButtonUp += delegate { onSelectTheme(captured.Id); };
                themeGrid.Children.Add(card);
            }
            host.Children.Add(themeGrid);
        }

        private static TextBlock SectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = ThemePalette.MonoFont,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)),
                Margin = new Thickness(0, 2, 0, 6)
            };
        }

        private static Border PillButton(string text, bool active, Action onClick)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                Background = active ? new SolidColorBrush(Color.FromRgb(29, 185, 84)) : new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
                BorderThickness = new Thickness(1)
            };
            b.Child = new TextBlock
            {
                Text = text,
                FontFamily = ThemePalette.BodyFont,
                FontSize = 11,
                FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = active ? Brushes.Black : Brushes.White
            };
            b.MouseLeftButtonUp += delegate { if (onClick != null) onClick(); };
            return b;
        }
    }
}
