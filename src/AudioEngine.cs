using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sonora
{
    public sealed class AudioEngine : IDisposable
    {
        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint esFlags);
        private readonly MediaPlayer _player;
        private readonly DispatcherTimer _timer;
        private readonly Dispatcher _uiDispatcher;
        private readonly YouTubeWebPlayer _ytPlayer;
        private WindowsPlayback native;
        private bool pending, sawPlayback, paused;
        private bool _ytAdNotified;
        private DateTime requested;
        private readonly Random _rng;
        private readonly List<TrackItem> _queue;
        private readonly List<TrackItem> _history;

        private TrackItem _currentTrack;
        private bool _isPlaying;
        private bool _isMediaLoaded;
        private bool _isShuffle;
        private bool _isSmartShuffle;
        private RepeatMode _repeatMode;
        private TimeSpan _simulatedPosition;
        private double _volume;
        private bool _isMuted;

        // ytm-rs Playback Features: A-B Loop, Sleep Timer, SponsorBlock, Keep Screen On
        private string _abTrackId;
        private double? _abStartSec;
        private double? _abEndSec;
        private DateTime? _sleepDeadlineUtc;
        private bool _keepScreenOn;
        private bool _sponsorBlockEnabled = true;
        private string _sponsorTrackId;
        private List<SponsorSegment> _sponsorSegments = new List<SponsorSegment>();
        private DateTime _lastSkipUtc = DateTime.MinValue;
        private DateTime _lastDiscordUpdateUtc = DateTime.MinValue;

        public event Action StateChanged;
        public event Action<TimeSpan, TimeSpan> ProgressChanged;
        public event Action<string> StatusMessage;
        public event Action<TrackItem> AutoplayNeeded;

        public AudioEngine(List<TrackItem> initialTracks)
        {
            _player = new MediaPlayer();
            _player.MediaEnded += OnMediaEnded;
            _player.MediaOpened += OnMediaOpened;
            _player.MediaFailed += OnMediaFailed;
            _uiDispatcher = Dispatcher.CurrentDispatcher;

            try { native = new WindowsPlayback(); } catch (System.Runtime.InteropServices.COMException) { }
            _ytPlayer = new YouTubeWebPlayer();
            _ytPlayer.StateUpdated += OnYtPlayerStateUpdated;
            _ytPlayer.TrackEnded += OnYtTrackEnded;
            _rng = new Random();
            _queue = new List<TrackItem>();
            if (initialTracks != null)
            {
                _queue.AddRange(initialTracks);
            }
            _history = new List<TrackItem>();

            _volume = 0.75;
            _player.Volume = _volume;
            if (native != null) native.Volume(_volume);
            _ytPlayer.SetVolume(_volume, false);

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(80);
            _timer.Tick += OnTimerTick;

            if (_queue.Count > 0)
            {
                _currentTrack = _queue[0];
                _simulatedPosition = TimeSpan.Zero;
            }
        }

        public TrackItem CurrentTrack { get { return _currentTrack; } }
        public bool IsPlaying { get { return _isPlaying; } }
        public bool IsShuffle { get { return _isShuffle; } }
        public bool IsSmartShuffle { get { return _isSmartShuffle; } }
        public RepeatMode RepeatMode { get { return _repeatMode; } }
        public double Volume { get { return _volume; } }
        public bool IsMuted { get { return _isMuted; } }
        public IList<TrackItem> Queue { get { return _queue.AsReadOnly(); } }
        public IList<TrackItem> History { get { return _history.AsReadOnly(); } }

        public double? AbStartSec { get { return _currentTrack != null && _abTrackId == _currentTrack.Id ? _abStartSec : null; } }
        public double? AbEndSec { get { return _currentTrack != null && _abTrackId == _currentTrack.Id ? _abEndSec : null; } }
        public DateTime? SleepDeadlineUtc { get { return _sleepDeadlineUtc; } }
        public bool SponsorBlockEnabled { get { return _sponsorBlockEnabled; } set { _sponsorBlockEnabled = value; } }
        public bool KeepScreenOn
        {
            get { return _keepScreenOn; }
            set
            {
                _keepScreenOn = value;
                UpdateScreenAwakeState();
            }
        }

        public void SetLoopA(double? seconds = null)
        {
            if (_currentTrack == null) return;
            double at = seconds ?? CurrentPosition.TotalSeconds;
            if (_abTrackId != _currentTrack.Id) { _abTrackId = _currentTrack.Id; _abEndSec = null; }
            _abStartSec = Math.Max(0, at);
            if (_abEndSec.HasValue && _abEndSec.Value < _abStartSec.Value + 2.0) _abEndSec = null;
            RaiseStatus("A-B Loop Start (A): " + TrackItem.FormatTime(TimeSpan.FromSeconds(_abStartSec.Value)));
            RaiseStateChanged();
        }

        public void SetLoopB(double? seconds = null)
        {
            if (_currentTrack == null) return;
            double at = seconds ?? CurrentPosition.TotalSeconds;
            if (_abTrackId != _currentTrack.Id) { _abTrackId = _currentTrack.Id; _abStartSec = 0; }
            if (!_abStartSec.HasValue) _abStartSec = 0;
            if (at < _abStartSec.Value + 2.0) _abStartSec = Math.Max(0, at - 2.0);
            _abEndSec = Math.Max(2.0, at);
            RaiseStatus(string.Format("A-B Loop Active: {0} -> {1}", TrackItem.FormatTime(TimeSpan.FromSeconds(_abStartSec.Value)), TrackItem.FormatTime(TimeSpan.FromSeconds(_abEndSec.Value))));
            RaiseStateChanged();
        }

        public void ClearAbLoop()
        {
            _abTrackId = null;
            _abStartSec = null;
            _abEndSec = null;
            RaiseStatus("A-B Loop cleared");
            RaiseStateChanged();
        }

        public void SetSleepTimer(int minutes)
        {
            if (minutes <= 0)
            {
                _sleepDeadlineUtc = null;
                RaiseStatus("Sleep timer turned off");
            }
            else
            {
                _sleepDeadlineUtc = DateTime.UtcNow.AddMinutes(minutes);
                RaiseStatus("Sleep timer set for " + minutes + " min");
            }
            RaiseStateChanged();
        }

        public void SetSponsorSegments(string videoId, List<SponsorSegment> segs)
        {
            _sponsorTrackId = videoId;
            _sponsorSegments = segs ?? new List<SponsorSegment>();
        }

        public void MoveQueueItem(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= _queue.Count || toIndex < 0 || toIndex >= _queue.Count || fromIndex == toIndex) return;
            TrackItem item = _queue[fromIndex];
            _queue.RemoveAt(fromIndex);
            _queue.Insert(toIndex, item);
            RaiseStateChanged();
        }

        public void ToggleSmartShuffle()
        {
            _isSmartShuffle = !_isSmartShuffle;
            if (_isSmartShuffle) _isShuffle = true;
            RaiseStatus(_isSmartShuffle ? "Smart Shuffle enabled (blending similar tracks)" : "Smart Shuffle off");
            RaiseStateChanged();
        }

        public void ApplySoundSettings(double speed, bool keepPitch, double[] eqBands, bool normalize)
        {
            _ytPlayer.SetPlaybackSpeed(speed, keepPitch);
            _ytPlayer.SetEqualizer(eqBands, normalize);
            try { _player.SpeedRatio = Math.Max(0.25, Math.Min(2.5, speed)); } catch { }
        }

        public void SetVideoViewport(bool videoMode, double width, double height)
        {
            _ytPlayer.SetVideoViewport(videoMode, width, height);
        }

        public UIElement WebPlayerHost { get { return _ytPlayer.HostElement; } }
        public void InitializeWebPlayer() { _ytPlayer.EnsureInitializedAsync(); }

        public TimeSpan CurrentPosition
        {
            get
            {
                if (_ytPlayer.IsActive) return TimeSpan.FromSeconds(Math.Max(0, _ytPlayer.PositionSeconds));
                if (native != null) return _isMediaLoaded ? TimeSpan.FromSeconds(Math.Max(0,native.Position)) : TimeSpan.Zero;
                if (_isMediaLoaded)
                {
                    return _player.Position;
                }
                return _simulatedPosition;
            }
        }

        public TimeSpan CurrentDuration
        {
            get
            {
                if (_ytPlayer.IsActive && _ytPlayer.DurationSeconds > 0) return TimeSpan.FromSeconds(_ytPlayer.DurationSeconds);
                if (native == null && _isMediaLoaded && _player.NaturalDuration.HasTimeSpan)
                {
                    return _player.NaturalDuration.TimeSpan;
                }
                return _currentTrack != null ? _currentTrack.Duration : TimeSpan.Zero;
            }
        }

        public void ReplaceQueue(IEnumerable<TrackItem> tracks)
        {
            _queue.Clear();
            if (tracks != null)
            {
                _queue.AddRange(tracks);
            }
            RaiseStateChanged();
        }

        internal void AppendRelated(IEnumerable<TrackItem> tracks)
        {
            int previousCount = _queue.Count;
            foreach (var track in tracks)
                if (track != null && !_queue.Exists(item => item.Id == track.Id)) _queue.Add(track);
            if (_queue.Count != previousCount) RaiseStateChanged();
        }

        public void AddTrackToQueue(TrackItem track, bool playImmediately)
        {
            if (track == null) return;
            bool exists = false;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Id == track.Id)
                {
                    exists = true;
                    break;
                }
            }
            if (exists) track = _queue.Find(t => t.Id == track.Id);
            if (!exists)
            {
                _queue.Add(track);
            }
            if (playImmediately)
            {
                PlayTrack(track);
            }
            else
            {
                RaiseStateChanged();
            }
        }

        public void PlayTrack(TrackItem track)
        {
            if (track == null) return;

            if (_currentTrack != null && _currentTrack.Id != track.Id)
            {
                _history.Add(_currentTrack);
            }

            _currentTrack = track;
            if (_abTrackId != track.Id) { _abTrackId = null; _abStartSec = null; _abEndSec = null; }
            _sponsorTrackId = track.VideoId;
            _sponsorSegments = new List<SponsorSegment>();
            _simulatedPosition = TimeSpan.Zero;
            _isMediaLoaded = false;
            _ytAdNotified = false;
            _player.Stop();
            if (native != null)
            {
                _timer.Stop();
                native.Stop();
                pending = sawPlayback = paused = _isPlaying = false;
            }

            bool hasLocal = !string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath);
            if (!hasLocal && !string.IsNullOrEmpty(track.VideoId))
            {
                _isPlaying = true;
                _ytPlayer.SetVolume(_volume, _isMuted);
                _ytPlayer.Load(track.VideoId);
                RaiseStatus("Streaming: " + track.Title);
                RaiseStateChanged();
                RaiseProgressChanged();
                return;
            }

            _ytPlayer.Stop();
            OpenResolvedTrack(track);
        }

        private void OpenResolvedTrack(TrackItem track)
        {
            if (native != null)
            {
                string source = !string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath)
                    ? Path.GetFullPath(track.FilePath) : track.StreamUrl;
                if (string.IsNullOrEmpty(source)) RaiseStatus("Audio unavailable for " + track.Title);
                else
                {
                    try
                    {
                        native.Open(source);
                        pending = true;
                        requested = DateTime.UtcNow;
                        _timer.Start();
                    }
                    catch (Exception e) { RaiseStatus("Cannot open " + track.Title + ": " + e.Message); }
                }
                RaiseStateChanged();
                RaiseProgressChanged();
                return;
            }

            bool opened = false;
            if (!string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
            {
                try
                {
                    _player.Open(new Uri(track.FilePath));
                    _player.Volume = _isMuted ? 0.0 : _volume;
                    _player.Play();
                    _isMediaLoaded = true;
                    opened = true;
                }
                catch
                {
                    _isMediaLoaded = false;
                }
            }
            else if (!string.IsNullOrEmpty(track.StreamUrl))
            {
                try
                {
                    _player.Open(new Uri(track.StreamUrl));
                    _player.Volume = _isMuted ? 0.0 : _volume;
                    _player.Play();
                    _isMediaLoaded = true;
                    opened = true;
                    RaiseStatus("Playing: " + track.Title);
                }
                catch
                {
                    _isMediaLoaded = false;
                }
            }

            _isPlaying = opened;
            if (opened) _timer.Start();
            else { _timer.Stop(); RaiseStatus("Audio unavailable for this track. Try a YouTube Music song or local file."); }
            RaiseStateChanged();
            RaiseProgressChanged();
        }

        public void TogglePlay()
        {
            if (_currentTrack == null) return;

            if (_ytPlayer.IsActive)
            {
                if (_isPlaying && !_ytPlayer.IsAd)
                {
                    _ytPlayer.Pause();
                    _isPlaying = false;
                }
                else
                {
                    _ytPlayer.Play();
                    _isPlaying = true;
                }
                RaiseStateChanged();
                return;
            }

            if (native != null)
            {
                if (pending) return;
                if (!_isMediaLoaded) { PlayTrack(_currentTrack); return; }
                paused = _isPlaying;
                if (paused)
                {
                    native.Pause();
                    _timer.Stop();
                }
                else
                {
                    sawPlayback = false;
                    pending = true;
                    requested = DateTime.UtcNow;
                    native.Play();
                    _timer.Start();
                }
                _isPlaying = false;
                RaiseStateChanged();
                return;
            }
            if (_isPlaying)
            {
                if (_isMediaLoaded)
                {
                    _player.Pause();
                }
                _isPlaying = false;
                _timer.Stop();
            }
            else
            {
                if (_isMediaLoaded)
                {
                    _player.Play();
                }
                else if ((!string.IsNullOrEmpty(_currentTrack.FilePath) && File.Exists(_currentTrack.FilePath)) ||
                         !string.IsNullOrEmpty(_currentTrack.StreamUrl))
                {
                    PlayTrack(_currentTrack);
                    return;
                }
                else { RaiseStatus("No audio is available for this track."); return; }
                _isPlaying = true;
                _timer.Start();
            }

            RaiseStateChanged();
        }

        public List<TrackItem> PlayOrder { get; set; }
        private List<TrackItem> Sequence { get { return PlayOrder != null && PlayOrder.Count > 0 ? PlayOrder : _queue; } }
        internal TrackItem NextInOrder
        {
            get { return _isShuffle || Sequence.Count < 2 ? null : Sequence[(IndexOfCurrent() + 1) % Sequence.Count]; }
        }

        public void Next()
        {
            if (Sequence.Count == 0) return;

            int idx = IndexOfCurrent();
            int nextIdx;
            if (_isShuffle && Sequence.Count > 1)
            {
                do
                {
                    nextIdx = _rng.Next(Sequence.Count);
                } while (nextIdx == idx);
            }
            else
            {
                nextIdx = idx + 1;
                if (nextIdx >= Sequence.Count)
                {
                    nextIdx = 0;
                }
            }

            PlayTrack(Sequence[nextIdx]);
        }

        public void Previous()
        {
            if (Sequence.Count == 0) return;

            if (CurrentPosition.TotalSeconds > 3.0)
            {
                Seek(TimeSpan.Zero);
                return;
            }

            if (_history.Count > 0)
            {
                TrackItem prev = _history[_history.Count - 1];
                string trackWeAreLeaving = _currentTrack == null ? null : _currentTrack.Id;
                _history.RemoveAt(_history.Count - 1);
                PlayTrack(prev);
                // PlayTrack adds the track we just left to history. Remove that
                // entry again so repeated Previous presses continue backwards.
                if (_history.Count > 0 && trackWeAreLeaving != null &&
                    _history[_history.Count - 1].Id == trackWeAreLeaving)
                    _history.RemoveAt(_history.Count - 1);
                return;
            }

            int idx = IndexOfCurrent();
            int prevIdx = idx - 1;
            if (prevIdx < 0) prevIdx = Sequence.Count - 1;
            PlayTrack(Sequence[prevIdx]);
        }

        public void Seek(TimeSpan position)
        {
            TimeSpan dur = CurrentDuration;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;
            if (dur > TimeSpan.Zero && position > dur) position = dur;

            if (_ytPlayer.IsActive)
            {
                _ytPlayer.Seek(position.TotalSeconds);
                RaiseProgressChanged();
                return;
            }

            if (_isMediaLoaded)
            {
                if (native != null) native.Position = position.TotalSeconds;
                else _player.Position = position;
            }
            else
            {
                _simulatedPosition = position;
            }

            RaiseProgressChanged();
        }

        public void ToggleShuffle()
        {
            _isShuffle = !_isShuffle;
            RaiseStateChanged();
        }

        public void CycleRepeat()
        {
            if (_repeatMode == RepeatMode.Off) _repeatMode = RepeatMode.All;
            else if (_repeatMode == RepeatMode.All) _repeatMode = RepeatMode.One;
            else _repeatMode = RepeatMode.Off;
            RaiseStateChanged();
        }

        public void SetVolume(double vol)
        {
            if (vol < 0.0) vol = 0.0;
            if (vol > 1.0) vol = 1.0;
            _volume = vol;
            if (_volume > 0.0) _isMuted = false;
            _player.Volume = _isMuted ? 0.0 : _volume;
            if (native != null) native.Volume(_isMuted ? 0.0 : _volume);
            _ytPlayer.SetVolume(_volume, _isMuted);
            RaiseStateChanged();
        }

        public void ToggleMute()
        {
            _isMuted = !_isMuted;
            _player.Volume = _isMuted ? 0.0 : _volume;
            if (native != null) native.Volume(_isMuted ? 0.0 : _volume);
            _ytPlayer.SetVolume(_volume, _isMuted);
            RaiseStateChanged();
        }

        public void ToggleLikeCurrent()
        {
            if (_currentTrack == null) return;
            _currentTrack.IsLiked = !_currentTrack.IsLiked;
            RaiseStateChanged();
        }

        public static TrackItem CreateTrackFromFile(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            string ext = Path.GetExtension(filePath).ToUpperInvariant().TrimStart('.');
            string artist = "Local Library";
            string title = fileName;

            int dashIdx = fileName.IndexOf(" - ", StringComparison.Ordinal);
            if (dashIdx > 0 && dashIdx + 3 < fileName.Length)
            {
                artist = fileName.Substring(0, dashIdx).Trim();
                title = fileName.Substring(dashIdx + 3).Trim();
            }

            string quality = ext + " Audio";
            string shortRate = ext == "FLAC" ? "FLAC" : ext;

            TrackItem track = new TrackItem
            {
                Id = "local:" + Path.GetFullPath(filePath).ToUpperInvariant(),
                Title = title,
                Artist = artist,
                Album = Path.GetFileName(Path.GetDirectoryName(filePath)) ?? "Local Folder",
                Duration = TimeSpan.Zero,
                ArtKey = "local_audio",
                Quality = quality,
                ShortRate = shortRate,
                AboutArtist = "Playing directly from your Windows local music collection: " + filePath,
                MonthlyListeners = "Local Hi-Fi File",
                MasterEngineer = "Direct File Playback",
                OutputPath = "Windows Media",
                FilePath = filePath,
                SourceName = "Local",
                IsLiked = false,
                LyricsLines = new string[]
                {
                    "Load a local .lrc file or open Stage view for lyrics",
                    title + " — " + artist
                }
            };
            try
            {
                string sidecar = Path.ChangeExtension(filePath, ".lrc");
                if (File.Exists(sidecar))
                {
                    List<SyncedLyricLine> lyrics = LyricsParser.Parse(File.ReadAllText(sidecar, System.Text.Encoding.UTF8));
                    if (lyrics.Count > 0) { track.SyncedLyrics = lyrics; track.LyricsLoaded = true; track.LyricsSource = "Local LRC"; }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return track;
        }

        private int IndexOfCurrent()
        {
            if (_currentTrack == null) return 0;
            for (int i = 0; i < Sequence.Count; i++)
            {
                if (Sequence[i].Id == _currentTrack.Id) return i;
            }
            return 0;
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (native != null)
            {
                int state = native.State;
                if (pending && native.Failed)
                {
                    pending = false; _timer.Stop();
                    RaiseStatus("Playback failed: " + native.ErrorMessage);
                    RaiseStateChanged(); return;
                }
                if (state == 3 && !paused)
                {
                    bool changed = !_isPlaying || !_isMediaLoaded;
                    pending = false;
                    _isMediaLoaded = _isPlaying = sawPlayback = true;
                    if (changed || _currentTrack.Duration == TimeSpan.Zero)
                    {
                        double duration = native.Duration;
                        if (duration > 0) _currentTrack.Duration = TimeSpan.FromSeconds(duration);
                        if (changed) RaiseStateChanged();
                    }
                }
                else if (sawPlayback && !paused && (state == 8 || state == 1 || state == 10))
                {
                    sawPlayback = false;
                    HandleTrackCompletion();
                    return;
                }
                else if (pending && (DateTime.UtcNow - requested).TotalSeconds > 15)
                {
                    pending = false;
                    _timer.Stop();
                    native.Stop();
                    RaiseStatus("Could not start " + _currentTrack.Title + ". Check the file or stream.");
                    RaiseStateChanged();
                }
            }
            RaiseProgressChanged();
        }

        private void OnMediaOpened(object sender, EventArgs e)
        {
            if (_currentTrack != null && _player.NaturalDuration.HasTimeSpan)
            {
                _currentTrack.Duration = _player.NaturalDuration.TimeSpan;
            }
            RaiseStateChanged();
            RaiseProgressChanged();
        }

        private void OnMediaEnded(object sender, EventArgs e)
        {
            HandleTrackCompletion();
        }

        private void OnMediaFailed(object sender, ExceptionEventArgs e)
        {
            _isMediaLoaded = false;
            _isPlaying = false;
            _timer.Stop();
            RaiseStateChanged();
            RaiseStatus("Playback failed: " + (e.ErrorException == null ? "unknown media error" : e.ErrorException.Message));
        }

        private void OnYtPlayerStateUpdated(double posSec, double durSec, bool playing, bool isAd)
        {
            if (!_ytPlayer.IsActive || _currentTrack == null) return;
            if (isAd)
            {
                if (!_ytAdNotified)
                {
                    _ytAdNotified = true;
                    RaiseStatus("Skipping pre-roll audio ad...");
                }
                return;
            }
            _ytAdNotified = false;
            bool stateChanged = _isPlaying != playing;
            _isPlaying = playing;
            if (durSec > 0)
            {
                _currentTrack.Duration = TimeSpan.FromSeconds(durSec);
            }
            if (stateChanged) RaiseStateChanged();
            RaiseProgressChanged();
        }

        private void OnYtTrackEnded()
        {
            if (_ytPlayer.IsActive)
            {
                HandleTrackCompletion();
            }
        }

        private void HandleTrackCompletion()
        {
            if (_repeatMode == RepeatMode.One)
            {
                Seek(TimeSpan.Zero);
                if (_ytPlayer.IsActive) _ytPlayer.Play();
                else if (native != null) native.Play();
                else if (_isMediaLoaded) _player.Play();
                return;
            }

            int idx = IndexOfCurrent();
            if (Sequence.Count <= 1)
            {
                Action<TrackItem> needMore = AutoplayNeeded;
                if (needMore != null && _currentTrack != null && !string.IsNullOrEmpty(_currentTrack.VideoId))
                {
                    needMore(_currentTrack);
                    return;
                }
                if (_repeatMode == RepeatMode.All && Sequence.Count == 1)
                {
                    Seek(TimeSpan.Zero);
                    if (_ytPlayer.IsActive) _ytPlayer.Play();
                    else if (native != null) native.Play();
                    else if (_isMediaLoaded) _player.Play();
                    return;
                }
                _isPlaying = false;
                if (_ytPlayer.IsActive) _ytPlayer.Pause();
                if (native != null) { native.Pause(); paused = true; }
                _timer.Stop();
                Seek(TimeSpan.Zero);
                RaiseStateChanged();
                return;
            }

            if (_repeatMode == RepeatMode.Off && !_isShuffle && idx >= Sequence.Count - 1)
            {
                Action<TrackItem> needMore = AutoplayNeeded;
                if (needMore != null && _currentTrack != null && !string.IsNullOrEmpty(_currentTrack.VideoId))
                {
                    needMore(_currentTrack);
                    return;
                }
            }

            Next();
        }

        private void RaiseStateChanged()
        {
            Action handler = StateChanged;
            if (handler != null) handler();
        }

        private void RaiseProgressChanged()
        {
            TimeSpan pos = CurrentPosition;
            TimeSpan dur = CurrentDuration;
            CheckPlaybackAutomations(pos, dur);
            Action<TimeSpan, TimeSpan> handler = ProgressChanged;
            if (handler != null) handler(pos, dur);
        }

        private void CheckPlaybackAutomations(TimeSpan pos, TimeSpan dur)
        {
            if (!_isPlaying || _currentTrack == null) return;

            // 1. Sleep timer check
            if (_sleepDeadlineUtc.HasValue && DateTime.UtcNow >= _sleepDeadlineUtc.Value)
            {
                _sleepDeadlineUtc = null;
                TogglePlay();
                RaiseStatus("Sleep timer reached — playback paused");
                return;
            }

            // 2. A-B Repeat loop check
            if (_abTrackId == _currentTrack.Id && _abStartSec.HasValue && _abEndSec.HasValue)
            {
                if (pos.TotalSeconds >= _abEndSec.Value && (DateTime.UtcNow - _lastSkipUtc).TotalMilliseconds > 800)
                {
                    _lastSkipUtc = DateTime.UtcNow;
                    Seek(TimeSpan.FromSeconds(_abStartSec.Value));
                    return;
                }
            }

            // 3. SponsorBlock non-music / intro skip check
            if (_sponsorBlockEnabled && !string.IsNullOrEmpty(_currentTrack.VideoId) && _sponsorTrackId == _currentTrack.VideoId && _sponsorSegments != null && _sponsorSegments.Count > 0)
            {
                double p = pos.TotalSeconds;
                if ((DateTime.UtcNow - _lastSkipUtc).TotalMilliseconds > 1500)
                {
                    foreach (SponsorSegment seg in _sponsorSegments)
                    {
                        if (seg.VideoDuration > 0 && dur.TotalSeconds > 0 && Math.Abs(seg.VideoDuration - dur.TotalSeconds) > 3.5) continue;
                        if (p >= seg.Start && p < seg.End - 0.35)
                        {
                            _lastSkipUtc = DateTime.UtcNow;
                            Seek(TimeSpan.FromSeconds(seg.End));
                            RaiseStatus("Skipped non-music segment (SponsorBlock)");
                            break;
                        }
                    }
                }
            }
        }

        private void UpdateScreenAwakeState()
        {
            try
            {
                if (_keepScreenOn && _isPlaying)
                    SetThreadExecutionState(0x80000003u);
                else
                    SetThreadExecutionState(0x80000000u);
            }
            catch { }
        }

        public void Dispose()
        {
            try { SetThreadExecutionState(0x80000000u); } catch { }
            _timer.Stop();
            _ytPlayer.Dispose();
            if (native != null) native.Dispose();
            _player.Close();
        }

        private void RaiseStatus(string msg)
        {
            Action<string> handler = StatusMessage;
            if (handler != null) handler(msg);
        }
    }
}

