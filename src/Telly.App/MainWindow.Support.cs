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
    // ---------- Inactivity (4 h without a key: "Vous regardez toujours ?", then pause) ----------

    readonly DispatcherTimer _idleTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _switchTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    DateTime _lastInput = DateTime.UtcNow;
    bool _idlePaused;
    // Test hook: TELLY_IDLE_SECONDS shortens the 4 h.
    static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(int.TryParse(Environment.GetEnvironmentVariable("TELLY_IDLE_SECONDS"), out var s) ? s : 4 * 3600);

    void IdleTick()
    {
        if (_idlePaused) return;
        var idle = DateTime.UtcNow - _lastInput;
        if (idle < IdleAfter) return;
        var left = 60 - (int)(idle - IdleAfter).TotalSeconds;
        if (left > 0) { _overlay.ShowIdle(left); return; }
        // No answer: stop the stream (saves the connection); any key resumes the last channel.
        _idlePaused = true;
        _player.StopPlayback();
        Journal.Write("idle", "pause après 4 h sans touche", _current);
        Updates.ApplyNowIfReady(); // nobody is watching: a good moment to install a downloaded update
        _overlay.CloseDialog();
        _overlay.ShowPaused();
    }

    // ---------- Mise à jour toast and Diagnostic ----------

    void ShowUpdateToasts()
    {
        var p = Prefs.Current;
        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        string listHash;
        try { listHash = UserLists.Hash(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "channels.json"))); }
        catch (Exception ex) when (Expected.Disk(ex)) { listHash = ""; }
        if (p.LastVersion is not null && p.LastVersion != version)
            _overlay.ShowToast("Telly a été mis à jour", $"Version {version} installée. Tout fonctionne comme avant.", refreshIcon: false);
        else if (p.ChannelsHash is not null && p.ChannelsHash != listHash)
            _overlay.ShowToast("Liste des chaînes mise à jour", "Des chaînes ont changé d'adresse ou ont été ajoutées. C'est réglé, rien à faire.", refreshIcon: true);
        p.LastVersion = version; p.ChannelsHash = listHash; p.Save();
    }

    void OpenDiagnostic()
    {
        var w = new DiagnosticWindow(_channels, _health.Cuts) { Owner = this, Topmost = true };
        w.ShowDialog();
        Activate(); Focus();
    }

    // Lives that are switched off (Dailymotion "Contenu non disponible") leave the tiles until they come back.
    readonly DispatcherTimer _availabilityTimer = new() { Interval = TimeSpan.FromMinutes(30) };

    async Task CheckAvailabilityAsync()
    {
        bool changed = false;
        foreach (var c in _channels.Where(c => c.Type == "dailymotion").ToList())
        {
            var off = !await Resolver.IsAvailableAsync(c);
            if (off != c.Unavailable) { c.Unavailable = off; changed = true; }
        }
        if (changed) _overlay.SetChannels(_channels);
    }
}
