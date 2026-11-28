using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Web.WebView2.Core;

namespace Telly;

// The player and the cache are disposed in the Closed handler (a Window cannot be IDisposable in a meaningful way).
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "Disposed in Closed")]
public partial class MainWindow : Window
{
    readonly List<Channel> _channels = LoadAll();
    readonly OverlayWindow _overlay = new();
    readonly HybridPlayer _player = new(); // LibVLC or libmpv by channel family (EnginePolicy)
    readonly DispatcherTimer _watchdog = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer _mouseWatch = new() { Interval = TimeSpan.FromMilliseconds(300) };

    Channel _current = null!;
    bool _webReady;
    POINT _lastCursor;
    string _digits = "";
    readonly DispatcherTimer _digitTimer = new() { Interval = TimeSpan.FromMilliseconds(1200) };

    public MainWindow()
    {
        InitializeComponent();
        Video.Child = _player.View;
        _player.Volume = _volume;
        // Success is judged in Watchdog, once the position really advances (an engine may say "playing" while no
        // picture comes); quality drops only on real freezes measured there, never on the engine's buffering news.
        _player.Failed += () => Dispatcher.BeginInvoke(() => ScheduleRetry("Le direct s'est interrompu."));
        // The first picture of a zap, for the « ready » measure.
        _player.FirstPicture += () => Interlocked.Exchange(ref _firstFrameAt, Stopwatch.GetTimestamp());

        _watchdog.Tick += (_, _) => Watchdog();
        _mouseWatch.Tick += (_, _) => MouseWatch();
        _digitTimer.Tick += (_, _) => { _digitTimer.Stop(); GoToNumber(_digits); };
        _overlay.TroubleAction += t =>
        {
            switch (t)
            {
                case OverlayWindow.Trouble.Reconnecting: _lightMode = true; Play(_current, isRetry: true); break;
                case OverlayWindow.Trouble.Offline when _channels.FirstOrDefault(c => c.Kind == "radio") is Channel radio: Play(radio); break;
                default: _overlay.HideReconnect(); _overlay.ShowHome(); break;
            }
        };
        _overlay.RestartRequested += Restart;

        _overlay.PlayRequested += (c, fullscreen) =>
        {
            if (c.Id != _current?.Id) Play(c);
            if (fullscreen && _overlay.ShowsPreview) { if (c.Kind == "radio") _overlay.ShowRadio(); else _overlay.HideAll(); }
        };
        _overlay.PauseRequested += () =>
        {
            _paused = !_paused;
            _player.SetPause(_paused);
            _overlay.SetRadioState(_paused);
        };
        _overlay.BackToTv += () =>
        {
            _overlay.HideAll();
            if (Lineup.TvToReturnTo(_channels, _lastTvId) is Channel tv) Play(tv);
        };
        _overlay.ModeChanged += OnModeChanged;
        _overlay.PreviewMoved += () => { if (_overlay.ShowsPreview) OnModeChanged(_overlay.Mode); };
        _overlay.HelpRequested += () => _overlay.ShowHelpScreen();
        _overlay.HelpOpenRequested += () =>
        {
            var code = _overlay.HelpCode;
            OpenHelp(code);
            if (!AssistCode.IsComplete(code)) _overlay.SetHelpNote("Assistance rapide est ouverte : suivez les étapes avec votre proche.");
        };
        _codeReady.Tick += (_, _) => OpenHelp(_overlay.HelpCode);
        _overlay.DialogChoice += (kind, index) =>
        {
            switch (kind)
            {
                case OverlayWindow.DialogKind.Quit when index == 1: Close(); break;
                case OverlayWindow.DialogKind.Idle: _lastInput = DateTime.UtcNow; break;
                case OverlayWindow.DialogKind.Paused: _lastInput = DateTime.UtcNow; _idlePaused = false; Play(_current); break;
                case OverlayWindow.DialogKind.Uninstall when index == 1: _overlay.ShowUninstallData(); break;
                case OverlayWindow.DialogKind.UninstallData when index is 0 or 1:
                    if (Uninstaller.Start(keepData: index == 0)) Close();
                    else _overlay.ShowToast("Désinstallation", "Cette copie de Telly n'est pas installée : rien à retirer.", false);
                    break;
            }
        };
        _idleTimer.Tick += (_, _) => IdleTick();
        _assistWatch.Tick += (_, _) => { _assistWatch.Tag ??= DateTime.UtcNow; WatchAssist(); };
        _switchTimer.Tick += (_, _) =>
        {
            _switchTimer.Stop();
            if (!_health.HasPicture && _current.UsesVlc && Web.Visibility != Visibility.Visible) _overlay.ShowSwitching(_current);
        };
        // Réglages screen comes next; until then the gear opens "add a link" (the most used setting).
        _overlay.SettingsRequested += () => OpenSettings();
        _overlay.Dropped += s => _ = ImportAsync(s);
        _backdropTimer.Tick += (_, _) => _ = RefreshBackdropAsync();
        SizeChanged += (_, _) => { if (_overlay.Mode == UiMode.Home) Dispatcher.BeginInvoke(() => OnModeChanged(UiMode.Home), DispatcherPriority.Background); };

        // Always full screen on the screen where Telly opened, even if Windows restored a smaller window
        // (--window: a plain window at the top left, which the demo recordings film).
        var options = App.Options;
        SourceInitialized += (_, _) =>
        {
            if (options.Window is { } size) { WindowState = WindowState.Normal; Left = 0; Top = 0; Width = size.Width; Height = size.Height; }
            else WindowState = WindowState.Maximized;
        };
        Loaded += async (_, _) =>
        {
            if (options.Window is null && WindowState != WindowState.Maximized) WindowState = WindowState.Maximized;
            if (options.Topmost) Topmost = true;
            _overlay.Follow(this);
            _overlay.SetChannels(_channels);
            _overlay.Show();
            if (options.UninstallKeepingData is { } keep && Uninstaller.Start(keep)) { Close(); return; }

            var first = (options.Channel is { } n ? _channels.FirstOrDefault(c => c.Number == n) : null)
                ?? _channels.FirstOrDefault(c => c.Id == Settings.LastChannel) ?? _channels[0];
            // The start-up screen covers the wait for the first picture (10 s at most; the reconnect screens follow).
            if (!options.Home) { _overlay.ShowSplash(first); _ = Task.Delay(10_000).ContinueWith(_ => Dispatcher.Invoke(_overlay.HideSplash)); }
            _ = Epg.StartAsync();
            Journal.Prune();
            Journal.Write("start", $"Telly {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} · plafond PC {Quality.PcMaxHeight}p");
            Updates.Start();
            _ = ChannelFeed.RefreshAsync();
            // A VLC channel starts at once; preparing the web view takes a second or two and only page channels need it.
            _watchdog.Start();
            var web = InitWebAsync();
            if (first.UsesVlc) Play(first);
            await web;
            if (!first.UsesVlc) Play(first);
            if (options.Home) _overlay.ShowHome();
            _backdropTimer.Start();
            _idleTimer.Start();
            ShowUpdateToasts();
            _availabilityTimer.Tick += (_, _) => _ = CheckAvailabilityAsync();
            _availabilityTimer.Start();
            _ = CheckAvailabilityAsync();
            if (options.Open is { } open) { await Task.Delay(2500); OpenForTest(open); }
            if (options.Keys.Count > 0) await ReplayKeysAsync(options.Keys);
            else _mouseWatch.Start();
            foreach (var import in options.Imports) await ImportAsync(import);
            // Lists added from a link are refreshed in the background; the saved copy is used when offline.
            if (await UserLists.RefreshAsync()) Reload();
        };
        Closed += (_, _) =>
        {
            _player.Dispose(); _streams.Dispose(); _overlay.Close();
            Updates.ApplyOnExit(); // a downloaded update installs once Telly has closed
            Application.Current.Shutdown();
        };
        PreviewKeyDown += (_, e) => { if (HandleKey(e.Key)) e.Handled = true; };
    }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
}
