using System.IO;

namespace Telly.Tests;

// Both classes switch Prefs.RunValueName, a static: they must not run in parallel.
[Collection("Run key")]
public class PrefsTests : IDisposable
{
    static string PrefsFile => Path.Combine(TestSetup.DataDir, "prefs.json");

    public void Dispose()
    {
        File.Delete(PrefsFile);
        Prefs.Reload();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Choices_are_saved_and_read_back()
    {
        Prefs.Current.City = "Lille";
        Prefs.Current.TextScale = 1.3;
        Prefs.Current.Order["Info"] = ["lci"];
        Prefs.Current.Save();
        Prefs.Reload();
        Assert.Equal(("Lille", 1.3), (Prefs.Current.City, Prefs.Current.TextScale));
        Assert.Equal(["lci"], Prefs.Current.Order["Info"]);
    }

    [Fact]
    public void A_damaged_file_gives_the_defaults()
    {
        File.WriteAllText(PrefsFile, "{ not json");
        Prefs.Reload();
        Assert.Equal("Paris", Prefs.Current.City);
        Assert.Equal("auto", Prefs.Current.Quality);
    }

    [Fact]
    public void The_last_channel_survives_a_restart()
    {
        Settings.LastChannel = "arte";
        Assert.Equal("arte", Settings.LastChannel);
        Assert.EndsWith("WebView2", Settings.WebViewDataDir, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_with_windows_uses_the_per_user_run_key()
    {
        Prefs.RunValueName = "Telly-tests-" + Guid.NewGuid().ToString("N")[..6]; // never Telly's real entry
        try
        {
            Prefs.ApplyAutoStart(true);
            Assert.True(Prefs.AutoStartRegistered);
            Prefs.ApplyAutoStart(false);
            Assert.False(Prefs.AutoStartRegistered);
            Prefs.ApplyAutoStart(false); // already off: no error
        }
        finally { Prefs.ApplyAutoStart(false); Prefs.RunValueName = "Telly"; }
    }
}

public class MigrationTests
{
    [Fact]
    public void Old_data_moves_once_and_never_overwrites_newer_data()
    {
        var old = TestSetup.TempDir();
        File.WriteAllText(Path.Combine(old, "favorites.txt"), "old-favourites");
        File.WriteAllText(Path.Combine(old, "last-channel.txt"), "old-channel");
        Directory.CreateDirectory(Path.Combine(old, "imports"));
        File.WriteAllText(Path.Combine(old, "Update.exe"), "installer file");   // not ours: stays
        File.Delete(Path.Combine(TestSetup.DataDir, "favorites.txt"));
        Settings.LastChannel = "newer";
        var keep = Settings.OldDir;
        Settings.OldDir = old;
        try { Settings.MigrateOldData(); }
        finally { Settings.OldDir = keep; }

        Assert.False(File.Exists(Path.Combine(old, "favorites.txt")));
        Assert.True(File.Exists(Path.Combine(TestSetup.DataDir, "favorites.txt")));
        Assert.Equal("newer", Settings.LastChannel);
        Assert.True(File.Exists(Path.Combine(old, "last-channel.txt")));
        Assert.True(File.Exists(Path.Combine(old, "Update.exe")));
        File.Delete(Path.Combine(TestSetup.DataDir, "favorites.txt"));
    }

    [Fact]
    public void Nothing_to_migrate_is_fine()
    {
        var keep = Settings.OldDir;
        Settings.OldDir = Path.Combine(TestSetup.DataDir, "does-not-exist");
        try { Settings.MigrateOldData(); }
        finally { Settings.OldDir = keep; }
    }
}

public class FavoritesTests
{
    [Fact]
    public void Toggle_adds_then_removes_and_is_saved()
    {
        var c = TestSetup.Tv("w9", 9);
        Favorites.Toggle(c);
        Assert.True(Favorites.Contains(c));
        Assert.Contains("w9", File.ReadAllLines(Path.Combine(TestSetup.DataDir, "favorites.txt")));
        Favorites.Toggle(c);
        Assert.False(Favorites.Contains(c));
    }

    [Fact]
    public void First_launch_choice_replaces_the_list()
    {
        var before = Favorites.Ids.ToList();
        Favorites.Set(["lci", "arte"]);
        Assert.Equal(["lci", "arte"], Favorites.Ids);
        Favorites.Set(before);
    }
}

public class JournalMaintenanceTests
{
    [Fact]
    public void Days_older_than_30_are_pruned_and_damaged_lines_are_skipped()
    {
        var dir = Path.Combine(TestSetup.DataDir, "journal");
        Directory.CreateDirectory(dir);
        var old = Path.Combine(dir, $"{DateTime.Today.AddDays(-40):yyyy-MM-dd}.log");
        var recent = Path.Combine(dir, $"{DateTime.Today.AddDays(-3):yyyy-MM-dd}.log");
        File.WriteAllText(old, "");
        File.WriteAllText(recent, """{"At":"2026-11-23T10:00:00","Kind":"play","Text":"x","Channel":null}""" + "\nnot json\n");
        Journal.Prune();
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
        Assert.Single(Journal.Read(DateTime.Today.AddDays(-3)));
        Assert.Empty(Journal.Read(DateTime.Today.AddDays(-200)));
    }
}

[Collection("Run key")]
public class CleanupTests
{
    static string Fill()
    {
        var dir = TestSetup.TempDir();
        foreach (var d in new[] { "logos", "epg", "WebView2", "imports", "journal" }) Directory.CreateDirectory(Path.Combine(dir, d));
        foreach (var f in new[] { "channels.json", "diagnostic.log", "prefs.json", "favorites.txt" }) File.WriteAllText(Path.Combine(dir, f), "x");
        return dir;
    }

    [Fact]
    public void Keeping_the_data_removes_caches_web_profile_and_logs_only()
    {
        var dir = Fill();
        var temp = TestSetup.TempDir();
        File.WriteAllText(Path.Combine(temp, "telly-backdrop.jpg"), "x");
        var keepTemp = Cleanup.TempDir;
        Cleanup.TempDir = temp;
        try
        {
            var removed = Cleanup.RemoveTraces(keepData: true, dir);
            Assert.Contains(Path.Combine(dir, "WebView2"), removed);    // the france.tv sign-in goes
            Assert.Contains(Path.Combine(temp, "telly-backdrop.jpg"), removed);
        }
        finally { Cleanup.TempDir = keepTemp; }
        Assert.Equal(["favorites.txt", "prefs.json"], Directory.GetFiles(dir).Select(Path.GetFileName).Order());
        Assert.Equal(["imports", "journal"], Directory.GetDirectories(dir).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void Erasing_removes_everything()
    {
        var dir = Fill();
        Assert.Contains(dir, Cleanup.RemoveTraces(keepData: false, dir));
        Assert.False(Directory.Exists(dir));
        Assert.Empty(Cleanup.RemoveTraces(keepData: false, dir)); // twice: nothing left, no error
    }

    [Fact]
    public void The_start_up_entry_is_always_removed()
    {
        Prefs.RunValueName = "Telly-tests-" + Guid.NewGuid().ToString("N")[..6];
        try
        {
            Prefs.ApplyAutoStart(true);
            Assert.Contains("démarrage automatique", Cleanup.RemoveTraces(keepData: true, TestSetup.TempDir()));
            Assert.False(Prefs.AutoStartRegistered);
        }
        finally { Prefs.ApplyAutoStart(false); Prefs.RunValueName = "Telly"; }
    }

    [Fact]
    public void The_final_message_says_what_happened()
    {
        Assert.Contains("gardés", Cleanup.FinalMessage(uninstalled: true, keepData: true), StringComparison.Ordinal);
        Assert.Contains("effacées", Cleanup.FinalMessage(uninstalled: true, keepData: false), StringComparison.Ordinal);
        Assert.Contains("n'a pas pu", Cleanup.FinalMessage(uninstalled: false, keepData: true), StringComparison.Ordinal);
    }

    // Regression: the watcher checked 1 s after Update.exe exited, before Velopack had removed the files, and said
    // "n'a pas pu se terminer" although the uninstall went fine; the empty install folder stayed behind.
    [Fact]
    public void The_uninstall_watcher_waits_for_the_files_to_go_before_concluding()
    {
        var script = Cleanup.UninstallWatcherScript(1234, @"C:\Users\x\AppData\Local\Telly\current\Telly.exe", @"C:\Users\x\AppData\Local\Telly", keepData: true);
        Assert.Contains("Wait-Process -Id 1234", script, StringComparison.Ordinal);
        Assert.Contains("AddSeconds(60)", script, StringComparison.Ordinal);
        Assert.Matches(@"while \(\(Test-Path -LiteralPath 'C:\\Users\\x\\AppData\\Local\\Telly\\current\\Telly\.exe'\)", script);
        // The install folder goes only when not a single file is left in it.
        Assert.Contains("-not (Get-ChildItem -LiteralPath 'C:\\Users\\x\\AppData\\Local\\Telly' -Recurse -File", script, StringComparison.Ordinal);
        Assert.Contains(Cleanup.FinalMessage(true, true), script, StringComparison.Ordinal);
    }

    [Fact]
    public void Paths_with_quotes_cannot_break_the_watcher_script() =>
        Assert.Contains("'C:\\O''Brien\\Telly.exe'", Cleanup.UninstallWatcherScript(1, @"C:\O'Brien\Telly.exe", @"C:\O'Brien", false), StringComparison.Ordinal);

    [Fact]
    public void Windows_settings_uninstall_keeps_the_data_unless_the_viewer_chose_to_erase()
    {
        File.Delete(Cleanup.ChoicePath);
        Assert.True(Cleanup.KeepDataChoice());       // no answer: keep
        Cleanup.SaveChoice(keepData: false);
        Assert.False(Cleanup.KeepDataChoice());
        Cleanup.SaveChoice(keepData: true);
        Assert.True(Cleanup.KeepDataChoice());
        File.Delete(Cleanup.ChoicePath);
    }
}
