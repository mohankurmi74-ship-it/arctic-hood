using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Sonora
{
    /// <summary>
    /// Embedded EdgeWebView2 YouTube Music audio stream controller.
    /// Streams full tracks directly from music.youtube.com without 403/1MB throttling.
    /// </summary>
    public sealed class YouTubeWebPlayer : IDisposable
    {
        private readonly WebView2 _webView;
        private readonly JavaScriptSerializer _json;

        private bool _initialized;
        private bool _initializing;
        private bool _disposed;
        private bool _isActive;
        private bool _isPlaying;
        private bool _isAd;
        private bool _endedFired;
        private bool _userPaused;
        private double _positionSec;
        private double _durationSec;
        private double _seekTarget = -1;
        private DateTime _seekIssued = DateTime.MinValue;
        private int _resetAttempts;
        private DateTime _lastLoadUtc = DateTime.MinValue;
        private DateTime _lastAdUtc = DateTime.MinValue;
        private DateTime _lastPlayKickUtc = DateTime.MinValue;
        private double _volume = 0.75;
        private bool _muted;
        private double _playbackRate = 1.0;
        private bool _preservePitch = true;
        private bool _videoViewportMode;
        private double[] _eqBands = new double[10];
        private bool _normalize;
        private string _pendingVideoId;
        private string _currentVideoId;

        public event Action<double, double, bool, bool> StateUpdated; // pos, dur, isPlaying, isAd
        public event Action TrackEnded;

        public YouTubeWebPlayer()
        {
            _json = new JavaScriptSerializer();
            _webView = new WebView2();
            _webView.Width = 2;
            _webView.Height = 2;
            _webView.Margin = new Thickness(0);
            _webView.IsHitTestVisible = false;
            _webView.Focusable = false;
            _webView.HorizontalAlignment = HorizontalAlignment.Left;
            _webView.VerticalAlignment = VerticalAlignment.Top;
        }

        public WebView2 Control { get { return _webView; } }
        public UIElement HostElement { get { return _webView; } }
        public bool IsActive { get { return _isActive; } }
        public bool IsPlaying { get { return _isPlaying; } }
        public bool IsAd { get { return _isAd; } }
        public double PositionSeconds { get { return _positionSec; } }
        public double DurationSeconds { get { return _durationSec; } }

        public async void EnsureInitializedAsync()
        {
            if (_initialized || _initializing || _disposed) return;
            _initializing = true;
            try
            {
                string userData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SonoraHiFi",
                    "WebView2");
                Directory.CreateDirectory(userData);

                CoreWebView2EnvironmentOptions opts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding");
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData, opts);
                if (_disposed) return;

                await _webView.EnsureCoreWebView2Async(env);
                if (_disposed) return;

                _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _webView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
                _webView.CoreWebView2.ScriptDialogOpening += delegate(object s, CoreWebView2ScriptDialogOpeningEventArgs ev)
                {
                    try { ev.Accept(); } catch { }
                };
                _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;

                string bridgeScript =
                    "(function(){" +
                    "  try {" +
                    "    window.onbeforeunload = null;" +
                    "    Object.defineProperty(window, 'onbeforeunload', { configurable: true, get: function(){ return null; }, set: function(){} });" +
                    "    var origAdd = EventTarget.prototype.addEventListener;" +
                    "    EventTarget.prototype.addEventListener = function(type, fn, opts) {" +
                    "      if (type === 'beforeunload' || type === 'unload') return;" +
                    "      return origAdd.call(this, type, fn, opts);" +
                    "    };" +
                    "  } catch(e) {}" +
                    "  if (window.__sonoraInstalled) return;" +
                    "  window.__sonoraInstalled = true;" +
                    "  window.__sonoraDesiredPaused = false;" +
                    "  window.__sonoraVol = 0.75;" +
                    "  window.__sonoraMuted = false;" +
                    "  window.__sonoraRate = 1.0;" +
                    "  window.__sonoraKeepPitch = true;" +
                    "  window.__sonoraEndedSent = false;" +
                    "  window.__sonoraWasInAd = false;" +
                    "  window.__sonoraEqBands = [0,0,0,0,0,0,0,0,0,0];" +
                    "  window.__sonoraNorm = false;" +
                    "  window.__sonoraEnsureEq = function(v) {" +
                    "    if (!v || v.__sonoraEqAttached) return;" +
                    "    var anyEq = window.__sonoraNorm;" +
                    "    for (var i = 0; i < 10; i++) { if (Math.abs(window.__sonoraEqBands[i] || 0) > 0.05) { anyEq = true; break; } }" +
                    "    if (!anyEq) return;" +
                    "    try {" +
                    "      var AC = window.AudioContext || window.webkitAudioContext;" +
                    "      if (!AC) return;" +
                    "      var ctx = window.__sonoraAudioCtx || new AC();" +
                    "      window.__sonoraAudioCtx = ctx;" +
                    "      var src = ctx.createMediaElementSource(v);" +
                    "      v.__sonoraEqAttached = true;" +
                    "      var freqs = [31.25,62.5,125,250,500,1000,2000,4000,8000,16000];" +
                    "      var nodes = [];" +
                    "      var prev = src;" +
                    "      for (var k = 0; k < freqs.length; k++) {" +
                    "        var f = ctx.createBiquadFilter();" +
                    "        f.type = 'peaking';" +
                    "        f.frequency.value = freqs[k];" +
                    "        f.Q.value = 1.0;" +
                    "        f.gain.value = window.__sonoraEqBands[k] || 0;" +
                    "        prev.connect(f);" +
                    "        prev = f;" +
                    "        nodes.push(f);" +
                    "      }" +
                    "      var comp = ctx.createDynamicsCompressor();" +
                    "      comp.threshold.value = window.__sonoraNorm ? -18 : 0;" +
                    "      comp.ratio.value = window.__sonoraNorm ? 4 : 1;" +
                    "      prev.connect(comp);" +
                    "      comp.connect(ctx.destination);" +
                    "      window.__sonoraEqNodes = nodes;" +
                    "      window.__sonoraComp = comp;" +
                    "    } catch(e) {}" +
                    "  };" +
                    "  window.__sonoraCmd = function(cmd, val, extra) {" +
                    "    var v = document.querySelector('video');" +
                    "    var mp = document.getElementById('movie_player');" +
                    "    if (cmd === 'play') { window.__sonoraDesiredPaused = false; if (window.__sonoraAudioCtx && window.__sonoraAudioCtx.state === 'suspended') { try { window.__sonoraAudioCtx.resume(); } catch(e){} } if (v) { try { v.play().catch(function(){}); } catch(e){} } if (mp && mp.playVideo) { try { mp.playVideo(); } catch(e){} } }" +
                    "    else if (cmd === 'pause') { window.__sonoraDesiredPaused = true; if (v) try { v.pause(); } catch(e){} if (mp && mp.pauseVideo) { try { mp.pauseVideo(); } catch(e){} } }" +
                    "    else if (cmd === 'seek') { if (v && !isNaN(val)) v.currentTime = val; }" +
                    "    else if (cmd === 'vol') { window.__sonoraVol = val; if (v && !document.querySelector('.ad-showing')) v.volume = val; }" +
                    "    else if (cmd === 'mute') { window.__sonoraMuted = !!val; if (v && !document.querySelector('.ad-showing')) v.muted = !!val; }" +
                    "    else if (cmd === 'speed') { window.__sonoraRate = val || 1.0; window.__sonoraKeepPitch = (extra !== false); if (v) { v.playbackRate = window.__sonoraRate; try { v.preservesPitch = window.__sonoraKeepPitch; } catch(e){} try { v.webkitPreservesPitch = window.__sonoraKeepPitch; } catch(e){} } }" +
                    "    else if (cmd === 'eq') { window.__sonoraEqBands = val || [0,0,0,0,0,0,0,0,0,0]; window.__sonoraNorm = !!extra; if (v) window.__sonoraEnsureEq(v); if (window.__sonoraEqNodes) { for (var j=0;j<10;j++) window.__sonoraEqNodes[j].gain.value = window.__sonoraEqBands[j] || 0; } if (window.__sonoraComp) { window.__sonoraComp.threshold.value = window.__sonoraNorm ? -18 : 0; window.__sonoraComp.ratio.value = window.__sonoraNorm ? 4 : 1; } }" +
                    "    else if (cmd === 'videomode') { var id = 'sonora-video-style'; var st = document.getElementById(id); if (val) { if (!st) { st = document.createElement('style'); st.id = id; st.textContent = 'ytmusic-app-layout,ytmusic-nav-bar,ytmusic-player-bar,#nav-bar-background{opacity:0 !important;pointer-events:none !important;} video.html5-main-video{position:fixed !important;left:0 !important;top:0 !important;width:100vw !important;height:100vh !important;object-fit:contain !important;background:#000 !important;z-index:999999 !important;}'; document.head.appendChild(st); } } else if (st) { st.remove(); } }" +
                    "  };" +
                    "  setInterval(function() {" +
                    "    var v = document.querySelector('video');" +
                    "    if (!v) return;" +
                    "    var mp = document.getElementById('movie_player');" +
                    "    var dlg = document.querySelector('ytmusic-you-there-renderer yt-button-renderer button, tp-yt-paper-dialog #confirm-button button');" +
                    "    if (dlg) { try { dlg.click(); } catch(e){} }" +
                    "    var ad = !!document.querySelector('.ad-showing, .ad-interrupting');" +
                    "    if (ad) {" +
                    "      window.__sonoraWasInAd = true;" +
                    "      v.muted = true;" +
                    "      var skip = document.querySelector('.ytp-skip-ad-button, .ytp-ad-skip-button, .ytp-ad-skip-button-modern, .ytp-ad-skip-button-slot button, button[id*=\"skip-button\"]');" +
                    "      if (skip) { try { skip.click(); } catch(e){} }" +
                    "      else if (isFinite(v.duration) && v.duration > 0.4 && v.currentTime < v.duration - 0.12) { try { v.playbackRate = 16.0; v.currentTime = v.duration - 0.06; } catch(e){} }" +
                    "    } else {" +
                    "      v.muted = window.__sonoraMuted;" +
                    "      v.volume = window.__sonoraVol;" +
                    "      if (Math.abs(v.playbackRate - window.__sonoraRate) > 0.02) { v.playbackRate = window.__sonoraRate; try { v.preservesPitch = window.__sonoraKeepPitch; } catch(e){} try { v.webkitPreservesPitch = window.__sonoraKeepPitch; } catch(e){} }" +
                    "      if (window.__sonoraWasInAd) {" +
                    "        window.__sonoraWasInAd = false;" +
                    "        if (!window.__sonoraDesiredPaused) {" +
                    "          try { v.play().catch(function(){}); } catch(e){}" +
                    "          if (mp && mp.playVideo) { try { mp.playVideo(); } catch(e){} }" +
                    "        }" +
                    "      }" +
                    "      if (!window.__sonoraDesiredPaused && v.paused && !v.ended && v.readyState >= 1) { try { v.play().catch(function(){}); } catch(e){} if (mp && mp.playVideo) { try { mp.playVideo(); } catch(e){} } }" +
                    "      if (window.__sonoraDesiredPaused && !v.paused) { try { v.pause(); } catch(e){} }" +
                    "    }" +
                    "    if (!ad && v.addEventListener && !v.__sonoraEndHook) {" +
                    "      v.__sonoraEndHook = true;" +
                    "      v.addEventListener('ended', function() {" +
                    "        if (document.querySelector('.ad-showing, .ad-interrupting')) return;" +
                    "        var d = (isFinite(v.duration) && v.duration > 5) ? v.duration : 0;" +
                    "        if (d > 5 && !window.__sonoraEndedSent) {" +
                    "          window.__sonoraEndedSent = true;" +
                    "          window.chrome.webview.postMessage(JSON.stringify({ pos: d, dur: d, paused: true, ended: true, ad: false }));" +
                    "        }" +
                    "      });" +
                    "    }" +
                    "    var mpEnded = (!ad && mp && mp.getPlayerState && mp.getPlayerState() === 0 && v.duration > 5);" +
                    "    var nearEndPaused = (!ad && !window.__sonoraDesiredPaused && v.paused && isFinite(v.duration) && v.duration > 5 && v.currentTime >= v.duration - 0.65);" +
                    "    var ended = (!ad && v.duration > 5 && (v.ended || mpEnded || nearEndPaused));" +
                    "    if (ended && !window.__sonoraEndedSent) { window.__sonoraEndedSent = true; }" +
                    "    else if (!v.ended && !mpEnded && !nearEndPaused) { window.__sonoraEndedSent = false; }" +
                    "    window.chrome.webview.postMessage(JSON.stringify({" +
                    "      pos: isNaN(v.currentTime) ? 0 : v.currentTime," +
                    "      dur: isNaN(v.duration) ? 0 : v.duration," +
                    "      paused: !!v.paused," +
                    "      ended: ended," +
                    "      ad: ad" +
                    "    }));" +
                    "  }, 220);" +
                    "})();";

                await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(bridgeScript);
                _initialized = true;

                if (!string.IsNullOrEmpty(_pendingVideoId))
                {
                    string vid = _pendingVideoId;
                    _pendingVideoId = null;
                    Load(vid);
                }
            }
            catch
            {
            }
            finally
            {
                _initializing = false;
            }
        }

        public void Load(string videoId)
        {
            if (_disposed || string.IsNullOrEmpty(videoId)) return;
            _isActive = true;
            _isPlaying = true;
            _isAd = false;
            _endedFired = false;
            _userPaused = false;
            _lastLoadUtc = DateTime.UtcNow;
            _positionSec = 0;
            _durationSec = 0;
            _seekTarget = -1; _seekIssued = DateTime.MinValue; _resetAttempts = 0;
            _currentVideoId = videoId;

            if (!_initialized)
            {
                _pendingVideoId = videoId;
                EnsureInitializedAsync();
                return;
            }

            try
            {
                RunJs("try{window.onbeforeunload=null;}catch(e){}");
                _webView.CoreWebView2.Navigate("https://music.youtube.com/watch?v=" + Uri.EscapeDataString(videoId));
                ApplyVolume();
                ApplySoundEffects();
                RunJs("if(window.__sonoraCmd) window.__sonoraCmd('play');");
            }
            catch
            {
            }
        }

        public void SetPlaybackSpeed(double speed, bool keepPitch)
        {
            _playbackRate = Math.Max(0.25, Math.Min(2.5, speed));
            _preservePitch = keepPitch;
            ApplySoundEffects();
        }

        public void SetEqualizer(double[] bandsDb, bool normalize)
        {
            if (bandsDb != null && bandsDb.Length == 10)
                _eqBands = (double[])bandsDb.Clone();
            _normalize = normalize;
            ApplySoundEffects();
        }

        public void SetVideoViewport(bool videoMode, double width, double height)
        {
            _videoViewportMode = videoMode;
            if (videoMode)
            {
                _webView.Width = Math.Max(180, width);
                _webView.Height = Math.Max(140, height);
                _webView.Margin = new Thickness(0);
            }
            else
            {
                _webView.Width = 1;
                _webView.Height = 1;
                _webView.Margin = new Thickness(-4, -4, 0, 0);
            }
            if (_initialized && !_disposed)
            {
                RunJs("if(window.__sonoraCmd) window.__sonoraCmd('videomode'," + (videoMode ? "true" : "false") + ");");
            }
        }

        private void ApplySoundEffects()
        {
            if (!_initialized || _disposed) return;
            RunJs(string.Format(CultureInfo.InvariantCulture,
                "if(window.__sonoraCmd) window.__sonoraCmd('speed',{0:0.###},{1});",
                _playbackRate, _preservePitch ? "true" : "false"));

            string[] arr = new string[10];
            for (int i = 0; i < 10; i++) arr[i] = _eqBands[i].ToString("0.##", CultureInfo.InvariantCulture);
            RunJs(string.Format(CultureInfo.InvariantCulture,
                "if(window.__sonoraCmd) window.__sonoraCmd('eq',[{0}],{1});",
                string.Join(",", arr), _normalize ? "true" : "false"));
        }

        public void Play()
        {
            if (!_isActive || !_initialized || _disposed) return;
            _userPaused = false;
            _isPlaying = true;
            _lastPlayKickUtc = DateTime.UtcNow;
            RunJs("if(window.__sonoraCmd) window.__sonoraCmd('play');");
        }

        public void Pause()
        {
            if (!_isActive || !_initialized || _disposed) return;
            _userPaused = true;
            _isPlaying = false;
            RunJs("if(window.__sonoraCmd) window.__sonoraCmd('pause');");
        }

        public void Seek(double seconds)
        {
            if (!_isActive || !_initialized || _disposed) return;
            _seekTarget = Math.Max(0, seconds);
            _seekIssued = DateTime.UtcNow;
            RunJs(string.Format(CultureInfo.InvariantCulture, "if(window.__sonoraCmd) window.__sonoraCmd('seek', {0:0.###});", seconds));
        }

        public void SetVolume(double volume, bool muted)
        {
            _volume = Math.Max(0.0, Math.Min(1.0, volume));
            _muted = muted;
            ApplyVolume();
        }

        public void Stop()
        {
            _isActive = false;
            _isPlaying = false;
            _isAd = false;
            _positionSec = 0;
            _durationSec = 0;
            _currentVideoId = null;
            _pendingVideoId = null;
            if (_initialized && !_disposed)
            {
                RunJs("if(window.__sonoraCmd) window.__sonoraCmd('pause');");
                try { _webView.CoreWebView2.Navigate("about:blank"); } catch { }
            }
        }

        private void ApplyVolume()
        {
            if (!_initialized || _disposed) return;
            RunJs(string.Format(CultureInfo.InvariantCulture, "if(window.__sonoraCmd){{window.__sonoraCmd('vol',{0:0.###});window.__sonoraCmd('mute',{1});}}",
                _volume, _muted ? "true" : "false"));
        }

        private async void RunJs(string script)
        {
            if (!_initialized || _disposed || _webView.CoreWebView2 == null) return;
            try
            {
                await _webView.CoreWebView2.ExecuteScriptAsync(script);
            }
            catch
            {
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!_isActive || _disposed) return;
            try
            {
                string raw = e.TryGetWebMessageAsString();
                if (string.IsNullOrEmpty(raw)) return;
                Dictionary<string, object> data = _json.DeserializeObject(raw) as Dictionary<string, object>;
                if (data == null) return;

                bool ad = GetBool(data, "ad");
                bool paused = GetBool(data, "paused");
                bool ended = GetBool(data, "ended");
                double pos = GetDouble(data, "pos");
                double dur = GetDouble(data, "dur");

                _isAd = ad;
                if (ad)
                {
                    _lastAdUtc = DateTime.UtcNow;
                }
                else
                {
                    if (dur <= 0 && _durationSec > 0) return;
                    if (_seekTarget < 0 && !ended && pos + 2.5 < _positionSec)
                    {
                        if (!_userPaused && _durationSec > 5 && _positionSec >= _durationSec - 2.5 && pos < 2.0)
                        {
                            ended = true;
                        }
                        else
                        {
                            if (++_resetAttempts > 2) { Pause(); return; }
                            _seekTarget = _positionSec;
                            _seekIssued = DateTime.UtcNow;
                            RunJs(string.Format(CultureInfo.InvariantCulture,
                                "if(window.__sonoraCmd) window.__sonoraCmd('seek', {0:0.###});", _seekTarget));
                            return;
                        }
                    }
                    if (_seekTarget >= 0)
                    {
                        if (Math.Abs(pos - _seekTarget) <= 1.5) _seekTarget = -1;
                        else
                        {
                            if ((DateTime.UtcNow - _seekIssued).TotalSeconds > 12) { _seekTarget = -1; Pause(); }
                            return;
                        }
                    }
                    _positionSec = pos;
                    if (dur > 0) _durationSec = dur;
                    bool withinGrace = !_userPaused && (
                        (DateTime.UtcNow - _lastLoadUtc).TotalSeconds < 4.0 ||
                        (DateTime.UtcNow - _lastAdUtc).TotalSeconds < 3.0);

                    if (paused && !ended && !_userPaused)
                    {
                        if ((DateTime.UtcNow - _lastPlayKickUtc).TotalMilliseconds > 550)
                        {
                            _lastPlayKickUtc = DateTime.UtcNow;
                            RunJs("if(window.__sonoraCmd) window.__sonoraCmd('play');");
                        }
                        _isPlaying = withinGrace;
                    }
                    else
                    {
                        _isPlaying = !paused && !ended;
                    }
                }

                Action<double, double, bool, bool> handler = StateUpdated;
                if (handler != null) handler(_positionSec, _durationSec, _isPlaying, _isAd);

                if (ended && !_endedFired)
                {
                    _endedFired = true;
                    Action endHandler = TrackEnded;
                    if (endHandler != null) endHandler();
                }
            }
            catch
            {
            }
        }

        private static bool GetBool(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                bool b;
                if (bool.TryParse(v.ToString(), out b)) return b;
            }
            return false;
        }

        private static double GetDouble(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                double num;
                if (double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out num)) return num;
            }
            return 0.0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _webView.Dispose(); } catch { }
        }
    }
}
