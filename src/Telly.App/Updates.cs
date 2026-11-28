using Velopack;
using Velopack.Sources;

namespace Telly;

/// <summary>
/// Silent updates from GitHub Releases (docs/adr/0002-velopack-and-github-releases.md): checked two minutes after
/// start, then every six hours; downloaded in the background (Velopack checks each package's SHA-256 against the
/// release feed); installed when Telly closes, or at once during the inactivity pause. Never interrupts the TV. A
/// development build is not installed, so it never updates.
/// </summary>
public static class Updates
{
    static UpdateManager? _mgr;
    static VelopackAsset? _ready;
    static System.Windows.Threading.DispatcherTimer? _timer;

    public static void Start()
    {
        if (Config.GitHubRepo.Length == 0) return;
        try
        {
            _mgr = new UpdateManager(new GithubSource(Config.GitHubRepo, null, false));
            if (!_mgr.IsInstalled) { _mgr = null; return; }
        }
        // Velopack documents no exception types: an updater that cannot start must never stop the TV.
        catch (Exception ex) { _mgr = null; Journal.Write("update", "mises à jour indisponibles : " + ex.Message); return; }
        _timer = new() { Interval = TimeSpan.FromMinutes(2) };
        _timer.Tick += async (_, _) => { _timer.Interval = TimeSpan.FromHours(6); await CheckAsync(); };
        _timer.Start();
    }

    static async Task CheckAsync()
    {
        if (_mgr is null || _ready is not null) return;
        try
        {
            var info = await _mgr.CheckForUpdatesAsync();
            if (info is null) return;
            await _mgr.DownloadUpdatesAsync(info);
            _ready = info.TargetFullRelease;
            Journal.Write("update", $"version {_ready.Version} téléchargée, installée à la fermeture");
        }
        catch (Exception ex) { Journal.Write("update", "vérification impossible : " + ex.Message); } // tried again in 6 h
    }

    /// <summary>When Telly closes: install the downloaded version in the background, without restarting.</summary>
    public static void ApplyOnExit()
    {
        if (_mgr is null || _ready is null) return;
        try { _mgr.WaitExitThenApplyUpdates(_ready, silent: true, restart: false); }
        catch (Exception ex) { Journal.Write("update", "installation reportée : " + ex.Message); } // tried at the next close
    }

    /// <summary>During the inactivity pause, nobody watches: install now and come back on the same channel.</summary>
    public static void ApplyNowIfReady()
    {
        if (_mgr is null || _ready is null) return;
        try { _mgr.ApplyUpdatesAndRestart(_ready); }
        catch (Exception ex) { Journal.Write("update", "installation reportée : " + ex.Message); }
    }
}
