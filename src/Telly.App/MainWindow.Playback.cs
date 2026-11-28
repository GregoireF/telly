using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Web.WebView2.Core;

namespace Telly;

public partial class MainWindow
{
    // ---------- Playback ----------

    void Play(Channel c, bool isRetry = false)
    {
        if (Environment.GetEnvironmentVariable("TELLY_DEBUG") is { Length: > 0 } dbg)
            System.IO.File.AppendAllText(dbg, $"{DateTime.Now:HH:mm:ss.fff} Play {c.Id} retry={isRetry} from {new StackTrace(1, false).GetFrame(0)?.GetMethod()?.Name} / {new StackTrace(2, false).GetFrame(0)?.GetMethod()?.Name}\n");
        _current = c;
        _health.Start(DateTime.UtcNow, newChannel: !isRetry);
        if (!isRetry)
        {
            _zapAt = Stopwatch.GetTimestamp();
            _zapMeasured = false;
            Settings.LastChannel = c.Id;
            Journal.Write("play", c.Name, c);
            if (_quality.OnChannelChange() is { } up) Journal.Write("quality", up, c);
            _overlay.SetCurrent(c);
            _overlay.SetPreviewReady(false, c);
            _paused = false;
            _overlay.SetRadioState(false);
            _overlay.SetNowPlaying(null);
            if (c.Kind == "tv") { _lastTvId = c.Id; Settings.LastTvChannel = c.Id; }
            // "Changement de chaîne" screen only if the picture is late by more than 1 s.
            _overlay.HideSwitching();
            _switchTimer.Stop(); _switchTimer.Start();
            // Radio stations open the Radio v2 screen; TV channels show the small zapping card over the picture
            // (the big strip stays open only if the viewer opened it with ▲ ▼).
            if (_overlay.ShowsPreview || _overlay.Mode == UiMode.Help) { } // Accueil, Guide, Aide: stay where the viewer is
            else if (c.Kind == "radio") _overlay.ShowRadio();
            else if (_overlay.Mode == UiMode.Bandeau) _overlay.ShowBandeau();
            else { _overlay.HideAll(); _overlay.ShowChip(c); }
        }

        if (c.UsesVlc)
        {
            if (_webReady) Web.CoreWebView2.Navigate("about:blank");
            Web.Visibility = Visibility.Collapsed;
            bool radio = c.Kind == "radio";
            Video.Visibility = radio ? Visibility.Collapsed : Visibility.Visible;
            RadioPanel.Visibility = radio ? Visibility.Visible : Visibility.Collapsed;
            RadioName.Text = c.Name;
            RadioMeta.Text = "";
            // After repeated failures on radio, fall back to the low-bitrate stream.
            _ = StartVlcAsync(c, radio, ++_generation);
        }
        else ShowPage(c.Url);
        Focus();
    }

    // ---------- Accueil: live preview window and blurred backdrop ----------

    // Every 20 s only: each snapshot asks the video decoder for a frame, and a tight rhythm caused micro-hitches.
    readonly DispatcherTimer _backdropTimer = new() { Interval = TimeSpan.FromSeconds(20) };

    /// <summary>On the Accueil the live picture shrinks into the "Aperçu du direct" window; elsewhere it is full screen.</summary>
    void OnModeChanged(UiMode m)
    {
        if (_overlay.ShowsPreview) // Accueil and Guide: the picture sits in their preview window
        {
            var r = _overlay.PreviewRect;
            StageHost.Margin = new Thickness(r.Left, r.Top, Math.Max(0, ActualWidth - r.Right), Math.Max(0, ActualHeight - r.Bottom));
            _ = RefreshBackdropAsync();
        }
        else StageHost.Margin = new Thickness(0);
        if (m != UiMode.Watching && m != UiMode.Bandeau) _switchTimer.Stop();
        ReclaimFocus();
    }

    /// <summary>Gives the keyboard back to the TV window, but never takes it from another app (see <see cref="FocusPolicy"/>).</summary>
    internal void ReclaimFocus()
    {
        var active = Application.Current?.Windows.OfType<Window>().Any(w => w.IsActive) ?? false;
        if (!FocusPolicy.MayReclaim(WindowState == WindowState.Minimized, active)) return;
        Activate();
        Focus();
    }

    /// <summary>"Direct flouté": a small snapshot of the live picture, blurred behind the Accueil.</summary>
    async Task RefreshBackdropAsync()
    {
        if (_overlay.Mode != UiMode.Home) return;
        // Réglages › Fond: a landscape instead of the blurred live picture.
        if (Prefs.Current.Background != "direct") { _overlay.SetLandscape(Prefs.Current.Background); return; }
        if (!_current.UsesVlc || _current.Kind == "radio" || !_player.IsPlaying) { _overlay.SetBackdrop(null); return; }
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "telly-backdrop.jpg");
        if (!_player.Snapshot(path, 320, 180)) return;
        await Task.Delay(400); // VLC writes the file asynchronously
        try
        {
            var bytes = await System.IO.File.ReadAllBytesAsync(path);
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.StreamSource = new System.IO.MemoryStream(bytes);
            img.EndInit();
            img.Freeze();
            _overlay.SetBackdrop(img);
        }
        catch (Exception ex) when (Expected.Disk(ex) || ex is NotSupportedException) { } // the previous backdrop stays
    }

    int _generation;
    public string LastResolve { get; private set; } = "";

    // ---------- Zapping speed: addresses prepared ahead, and the time to the first picture measured ----------

    readonly StreamCache _streams = new(TimeSpan.FromSeconds(90));
    long _zapAt, _firstFrameAt; // Stopwatch timestamps; _firstFrameAt is written by VLC's thread
    bool _zapMeasured, _addressWasReady;

    /// <summary>
    /// The first picture of a channel: writes how long the zap took (journal « ready », read by
    /// build/check-playback.ps1), then prepares the addresses of the channels ◀ ▶ lead to.
    /// </summary>
    void OnFirstPicture()
    {
        if (!_zapMeasured)
        {
            _zapMeasured = true;
            // VLC's own "video output created" moment when it came after the zap; else this watchdog tick (±1 s).
            var end = Interlocked.Read(ref _firstFrameAt) is var f && f > _zapAt ? f : Stopwatch.GetTimestamp();
            var ms = Stopwatch.GetElapsedTime(_zapAt, end).TotalMilliseconds;
            Journal.Write("ready", $"{ms:0} ms · {_player.ActiveEngine}{(_addressWasReady ? " · adresse préparée" : "")}", _current);
        }
        if (_current.Category is { } category) _streams.Prefetch(StreamCache.Neighbours(Lineup.For(_channels, category), _current));
    }
    bool _paused;
    string? _lastTvId = Settings.LastTvChannel;

    async Task StartVlcAsync(Channel c, bool radio, int gen)
    {
        string url;
        var engine = EnginePolicy.For(c, App.Options.Engine, _player.MpvAvailable);
        try
        {
            if (radio && c.Type == "audio") { url = _quality.RadioUrl(c, Failures); LastResolve = $"audio {new Uri(url).Host}"; }
            else
            {
                var (s, cached) = await _streams.GetAsync(c, Failures);
                _addressWasReady = cached;
                if (s.OfficialPlayer is { } page && engine == EnginePolicy.Vlc)
                {
                    // A CMAF live LibVLC cannot read (libmpv can): the broadcaster's own player, in the web view.
                    if (gen != _generation) return;
                    LastResolve = "web " + new Uri(page).Host;
                    ShowPage(page);
                    return;
                }
                url = s.Url;
                LastResolve = $"{s.Kind} {new Uri(url).Host}";
                if (Resolver.UsesBackup(c, Failures)) Journal.Write("backup", "source de secours " + new Uri(url).Host, c);
            }
        }
        catch (Exception ex)
        {
            if (gen != _generation) return;
            LastResolve = "resolve failed: " + ex.Message;
            // The broadcaster's API refused: after two tries, show the official page instead.
            if (Failures >= 1 && c.FallbackPage is not null) { _player.StopPlayback(); ShowPage(c.FallbackPage); }
            else ScheduleRetry("La chaîne ne répond pas.");
            return;
        }
        if (gen != _generation) return; // user zapped meanwhile
        // Telly's own identity, exactly the one that asked the broadcaster's API for this address (TF1 refuses any
        // other); a playlist's own header (#EXTVLCOPT) wins. TV gets a quality ceiling from the PC, the Réglages and
        // recent trouble (Quality.cs); « Mode léger » forces the lowest.
        int? cap = radio ? null : _lightMode ? 270 : _quality.TvCap(Math.Max(0, Failures - 1));
        if (cap is { } c2) LastCap = c2;
        _player.Play(new PlayRequest(url, c.UserAgent ?? Net.UserAgent, c.Referrer, cap), engine);
    }

    void ShowPage(string url)
    {
        _generation++;
        _player.StopPlayback();
        Video.Visibility = Visibility.Collapsed;
        RadioPanel.Visibility = Visibility.Collapsed;
        Web.Visibility = Visibility.Visible;
        if (!_webReady) { ScheduleRetry("Le lecteur web n'est pas prêt."); return; }
        LastResolve = "page " + new Uri(url).Host;
        Web.CoreWebView2.Navigate(url);
    }

    /// <summary>Applies PlaybackHealth's decision: journal, "Reconnexion v2" screen, or the official page.</summary>
    void ScheduleRetry(string reason)
    {
        _streams.Forget(_current.Id); // an address that did not play is never offered again
        // The broadcaster's API answered but its CDN refuses our player (France TV may answer 403 to segments asked
        // outside a browser): after two failed starts, the official live page opens in the built-in web player.
        var canFallback = _current.FallbackPage is not null && Web.Visibility != Visibility.Visible;
        if (_health.Fail(DateTime.UtcNow, IsOnline(), canFallback) is not { } plan) return;
        if (plan.JournalKind is { } kind) Journal.Write(kind, kind == "unavailable" ? "la chaîne ne répond plus" : reason, _current);
        const int max = PlaybackHealth.MaxTries;
        switch (plan.Kind)
        {
            case RetryKind.Fallback:
                _overlay.HideReconnect();
                Journal.Write("fallback", "page officielle " + new Uri(_current.FallbackPage!).Host, _current);
                ShowPage(_current.FallbackPage!);
                break;
            case RetryKind.Offline: _overlay.ShowReconnect(OverlayWindow.Trouble.Offline, _current, plan.Tries, max, plan.DelaySeconds); break;
            case RetryKind.Unavailable: _overlay.ShowReconnect(OverlayWindow.Trouble.Unavailable, _current, max, max, plan.DelaySeconds); break;
            case RetryKind.Reconnecting: _overlay.ShowReconnect(OverlayWindow.Trouble.Reconnecting, _current, plan.Tries, max, plan.DelaySeconds); break;
        }
    }

    /// <summary>
    /// The real picture size, 10 s after the start (once the adaptive logic has settled): written to the journal and
    /// shown by the Diagnostic, so picture quality is measured, not guessed.
    /// </summary>
    void LogPictureSize()
    {
        var gen = _generation;
        var channel = _current;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            if (gen != _generation || channel.Kind == "radio") return;
            if (_player.PictureSize is not var (w, h)) return;

            LastPicture = $"{w}×{h}";
            Journal.Write("picture", $"image {w}×{h} · plafond {LastCap}p", channel);
        };
        t.Start();
    }

    /// <summary>Real size of the picture playing now (e.g. "1920×1080"), for the Diagnostic.</summary>
    internal string LastPicture { get; private set; } = "";

    bool _lightMode; // "Passer en mode léger": lowest quality until Telly restarts
    readonly Quality _quality = new();
    readonly PlaybackHealth _health = new();
    int Failures => _health.Failures;
    public int LastCap { get; private set; }

    // ---------- Problème: Telly itself failed ----------

    public void ShowProblem(Exception ex)
    {
        var code = $"{ex.GetType().Name}-{(uint)(ex.StackTrace ?? "").GetHashCode():X8}";
        try
        {
            System.IO.Directory.CreateDirectory(Settings.Dir);
            System.IO.File.AppendAllText(System.IO.Path.Combine(Settings.Dir, "diagnostic.log"), $"{DateTime.Now:s} {code}\n{ex}\n\n");
        }
        catch (Exception logEx) when (Expected.Disk(logEx)) { }
        // Reporting a problem must never cause another one: whatever stopping the player throws is only noted.
        try { _player.StopPlayback(); }
        catch (Exception stopEx) { Journal.Write("crash", "arrêt du lecteur : " + stopEx.Message, _current); }
        Journal.Write("crash", code, _current);
        _overlay.ShowProblem(_current, code);
    }

    void Restart()
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }); }
        catch (System.ComponentModel.Win32Exception) { } // Windows refused: Telly simply closes
        Application.Current.Shutdown();
    }

    void Watchdog()
    {
        if (_idlePaused) return; // stopped on purpose after inactivity
        long? time = _current.UsesVlc && Web.Visibility != Visibility.Visible ? _player.Time : null;
        if (Environment.GetEnvironmentVariable("TELLY_DEBUG") is { Length: > 0 } dbg)
            System.IO.File.AppendAllText(dbg, $"{DateTime.Now:HH:mm:ss} wd t={time} fail={_health.Failures} retryAt={_health.RetryAt}\n");
        switch (_health.Tick(DateTime.UtcNow, _paused, time))
        {
            case WatchResult.RetryNow: Play(_current, isRetry: true); return;
            case WatchResult.Started:
                _overlay.ShowMessage(null); _overlay.HideReconnect(); _overlay.HideSplash(); _overlay.HideSwitching();
                _switchTimer.Stop(); _overlay.SetPreviewReady(true, _current);
                LogPictureSize();
                OnFirstPicture();
                break;
            // Never started: give up after 8 s; started then frozen: after 15 s.
            case WatchResult.NeverStarted: ScheduleRetry("Le direct ne démarre pas."); break;
            case WatchResult.Frozen: ScheduleRetry("L'image est bloquée."); break;
            // A real freeze (picture stuck ≥ 3 s, counted once): 3 of them within a minute lower the quality one step.
            case WatchResult.Freeze:
                Journal.Write("stall", "image figée 3 s", _current);
                if (_quality.OnStall(_current.Kind == "radio"))
                {
                    Journal.Write("quality", _current.Kind == "radio" ? "qualité radio baissée" : $"qualité baissée, plafond {_quality.TvCap(0)}p", _current);
                    Play(_current, isRetry: true);
                }
                break;
        }

        if (_current.Kind == "radio" && _player.NowPlaying is { } np)
        {

            if (!string.IsNullOrWhiteSpace(np)) { RadioMeta.Text = np; _overlay.SetNowPlaying(np); }
        }
    }

    static bool IsOnline() => System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
}
