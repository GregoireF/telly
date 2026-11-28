using System.IO;

namespace Telly;

/// <summary>
/// What uninstalling Telly removes. Always: the start-up entry, caches, the web profile
/// (france.tv sign-in), logs and temporary files. The viewer's own data (favourites, added lists, réglages,
/// journal) only when they asked for it in Telly's "Désinstaller Telly" screen; an uninstall started from
/// Windows Settings cannot ask, so it keeps them for a reinstall.
/// </summary>
public static class Cleanup
{
    /// <summary>Written by Telly's own uninstall screen just before the uninstaller starts.</summary>
    public static string ChoicePath => Path.Combine(Settings.Dir, "uninstall-choice.txt");

    /// <summary>Remembers the viewer's answer for the uninstall hook, which runs in another process.</summary>
    public static void SaveChoice(bool keepData)
    {
        Directory.CreateDirectory(Settings.Dir);
        File.WriteAllText(ChoicePath, keepData ? "keep" : "erase");
    }

    /// <summary>True unless the viewer explicitly asked to erase everything.</summary>
    public static bool KeepDataChoice()
    {
        try { return !File.Exists(ChoicePath) || File.ReadAllText(ChoicePath).Trim() != "erase"; }
        catch (Exception ex) when (Expected.Disk(ex)) { return true; }
    }

    // Rebuilt on every start: safe to remove at any time.
    static readonly string[] CacheDirs = ["logos", "epg", "WebView2"];
    static readonly string[] CacheFiles = ["channels.json", "diagnostic.log", "startup-error.log", "uninstall-choice.txt"];

    /// <summary>Temporary files Telly writes outside its folder.</summary>
    internal static string TempDir { get; set; } = Path.GetTempPath();

    /// <summary>Removes Telly's traces; returns what was removed (for the journal and the tests).</summary>
    public static List<string> RemoveTraces(bool keepData) => RemoveTraces(keepData, Settings.Dir);

    internal static List<string> RemoveTraces(bool keepData, string dataDir)
    {
        var removed = new List<string>();
        if (Prefs.AutoStartRegistered)
        {
            Prefs.ApplyAutoStart(false);
            removed.Add("démarrage automatique");
        }
        Delete(Path.Combine(TempDir, "telly-backdrop.jpg"), removed);

        if (!keepData)
        {
            if (Directory.Exists(dataDir) && Try(() => Directory.Delete(dataDir, recursive: true))) removed.Add(dataDir);
            return removed;
        }
        foreach (var d in CacheDirs)
        {
            var path = Path.Combine(dataDir, d);
            if (Directory.Exists(path) && Try(() => Directory.Delete(path, recursive: true))) removed.Add(path);
        }
        foreach (var f in CacheFiles) Delete(Path.Combine(dataDir, f), removed);
        return removed;
    }

    /// <summary>The last words once the uninstaller has finished (shown by Telly's own uninstall screen).</summary>
    public static string FinalMessage(bool uninstalled, bool keepData) => !uninstalled
        ? "La désinstallation de Telly n'a pas pu se terminer.\nRedémarrez l'ordinateur, puis réessayez depuis Paramètres › Applications."
        : keepData
            ? "Telly a bien été retiré de cet ordinateur.\nVos chaînes, favoris et réglages sont gardés pour une prochaine installation."
            : "Telly a bien été retiré de cet ordinateur.\nToutes ses données ont été effacées.";

    /// <summary>
    /// The hidden PowerShell script that follows Telly's own uninstall and says how it went. Velopack's Update.exe
    /// exits before the app's files are gone (they are removed just after), so the script waits up to
    /// <paramref name="waitSeconds"/> for <paramref name="tellyExe"/> to disappear instead of checking at once; then it
    /// removes the install folder if not a single file is left in it (Velopack may leave its empty folders).
    /// </summary>
    public static string UninstallWatcherScript(int updatePid, string tellyExe, string installDir, bool keepData, int waitSeconds = 60)
    {
        static string Quote(string s) => "'" + s.Replace("'", "''", StringComparison.Ordinal) + "'";
        return $$"""
            Add-Type -AssemblyName PresentationFramework
            Wait-Process -Id {{updatePid}} -ErrorAction SilentlyContinue
            $deadline = (Get-Date).AddSeconds({{waitSeconds}})
            while ((Test-Path -LiteralPath {{Quote(tellyExe)}}) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }
            $done = -not (Test-Path -LiteralPath {{Quote(tellyExe)}})
            if ($done -and (Test-Path -LiteralPath {{Quote(installDir)}}) -and -not (Get-ChildItem -LiteralPath {{Quote(installDir)}} -Recurse -File -Force -ErrorAction SilentlyContinue)) {
              Remove-Item -LiteralPath {{Quote(installDir)}} -Recurse -Force -ErrorAction SilentlyContinue
            }
            if ($done) { $m = {{Quote(FinalMessage(true, keepData))}} } else { $m = {{Quote(FinalMessage(false, keepData))}} }
            [System.Windows.MessageBox]::Show($m, 'Telly') | Out-Null
            """;
    }

    static void Delete(string path, List<string> removed)
    {
        if (File.Exists(path) && Try(() => File.Delete(path))) removed.Add(path);
    }

    static bool Try(Action a)
    {
        try { a(); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
