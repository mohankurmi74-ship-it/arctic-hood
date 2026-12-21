using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Sonora
{
    /// <summary>
    /// Floating pill-shaped frosted Mini Player for Windows matching the mobile capsule aesthetic.
    /// </summary>
    public sealed class MiniPlayerWindow : Window
    {
        private readonly AudioEngine _audio;
        private readonly Action _restoreMain;
        private readonly Image _coverImg;
        private readonly TextBlock _titleText;
        private readonly TextBlock _artistText;
        private readonly Button _prevBtn;
        private readonly Button _playBtn;
        private readonly Button _nextBtn;
        private readonly Button _expandBtn;
        private readonly Button _closeBtn;
        private readonly Grid _progressHost;
        private readonly Border _progressFill;
        private string _lastArtKey;
        private string _lastArtUrl;

        public MiniPlayerWindow(AudioEngine audio, Action restoreMain)
        {
            _audio = audio;
            _restoreMain = restoreMain;

            Title = "Arctic hood Mini Player";
            Icon = Brand.Logo();
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = true;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Width = 456;
            Height = 92;

            Rect work = SystemParameters.WorkArea;
            Left = Math.Max(work.Left + 16, work.Right - Width - 24);
            Top = Math.Max(work.Top + 16, work.Bottom - Height - 24);

            Border pill = new Border
            {
                Margin = new Thickness(10),
                CornerRadius = new CornerRadius(36),
                Padding = new Thickness(11, 9, 13, 9),
                Background = new SolidColorBrush(Color.FromArgb(236, 22, 22, 28)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = 0.62 }
            };
            pill.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && !(e.OriginalSource is Button))
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border artClip = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(11),
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromRgb(42, 17, 21)),
                Margin = new Thickness(0, 0, 12, 0),
                ToolTip = "Open Arctic hood"
            };
            _coverImg = new Image { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(_coverImg, BitmapScalingMode.HighQuality);
            artClip.Child = _coverImg;
            artClip.MouseLeftButtonUp += delegate { if (_restoreMain != null) _restoreMain(); };
            Grid.SetColumn(artClip, 0);
            grid.Children.Add(artClip);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _titleText = new TextBlock
            {
                Text = "Nothing Playing",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Cursor = Cursors.Hand
            };
            _titleText.MouseLeftButtonUp += delegate { if (_restoreMain != null) _restoreMain(); };

            _artistText = new TextBlock
            {
                Text = "Arctic hood",
                FontFamily = ThemePalette.BodyFont,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(185, 185, 195)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 5)
            };

            _progressHost = new Grid
            {
                Height = 6,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "Click to seek"
            };
            Border progBg = new Border
            {
                Height = 2.5,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)),
                VerticalAlignment = VerticalAlignment.Center
            };
            _progressFill = new Border
            {
                Height = 2.5,
                CornerRadius = new CornerRadius(1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 0,
                Background = Brushes.White
            };
            _progressHost.Children.Add(progBg);
            _progressHost.Children.Add(_progressFill);
            _progressHost.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                double w = _progressHost.ActualWidth;
                if (w > 0 && _audio != null)
                {
                    double ratio = Math.Max(0, Math.Min(1, e.GetPosition(_progressHost).X / w));
                    _audio.Seek(TimeSpan.FromMilliseconds(_audio.CurrentDuration.TotalMilliseconds * ratio));
                }
                e.Handled = true;
            };

            meta.Children.Add(_titleText);
            meta.Children.Add(_artistText);
            meta.Children.Add(_progressHost);
            Grid.SetColumn(meta, 1);
            grid.Children.Add(meta);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _prevBtn = MakeBtn("Previous", delegate { if (_audio != null) _audio.Previous(); });
            _playBtn = MakeBtn("Play / Pause", delegate { if (_audio != null) _audio.TogglePlay(); });
            _nextBtn = MakeBtn("Next", delegate { if (_audio != null) _audio.Next(); });
            _expandBtn = MakeBtn("Restore Main Window", delegate { if (_restoreMain != null) _restoreMain(); });
            _closeBtn = MakeBtn("Close Mini Player", delegate { Hide(); });

            _prevBtn.Content = Icons.Create("skip_previous", new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), 16);
            _nextBtn.Content = Icons.Create("skip_next", Brushes.White, 17);
            _expandBtn.Content = Icons.Create("dock_top", new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), 14);
            _closeBtn.Content = Icons.Create("close", new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)), 13);

            actions.Children.Add(_prevBtn);
            actions.Children.Add(_playBtn);
            actions.Children.Add(_nextBtn);
            actions.Children.Add(_expandBtn);
            actions.Children.Add(_closeBtn);
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);

            pill.Child = grid;
            Content = pill;
            RefreshState();
        }

        private static Button MakeBtn(string tip, RoutedEventHandler click)
        {
            Button b = new Button
            {
                Width = 32,
                Height = 32,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tip
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.Click += click;
            return b;
        }

        public void RefreshState()
        {
            if (_audio == null) return;
            TrackItem t = _audio.CurrentTrack;
            if (t != null)
            {
                _titleText.Text = string.IsNullOrEmpty(t.Title) ? "Untitled" : t.Title;
                _artistText.Text = string.IsNullOrEmpty(t.Artist) ? "Arctic hood" : t.Artist;
                if (_lastArtKey != t.ArtKey || _lastArtUrl != t.ArtworkUrl)
                {
                    _lastArtKey = t.ArtKey;
                    _lastArtUrl = t.ArtworkUrl;
                    AlbumArtFactory.BindArt(_coverImg, t.ArtKey, t.ArtworkUrl);
                }
            }
            else
            {
                _titleText.Text = "Nothing Playing";
                _artistText.Text = "Arctic hood";
            }
            _playBtn.Content = Icons.Create(_audio.IsPlaying ? "pause" : "play_arrow", Brushes.White, 19);
            RefreshProgress(_audio.CurrentPosition, _audio.CurrentDuration);
        }

        public void RefreshProgress(TimeSpan pos, TimeSpan dur)
        {
            double w = _progressHost.ActualWidth;
            if (w <= 0) w = 160;
            double ratio = dur.TotalMilliseconds > 0 ? Math.Max(0, Math.Min(1, pos.TotalMilliseconds / dur.TotalMilliseconds)) : 0;
            _progressFill.Width = w * ratio;
        }
    }
}
