using System.Diagnostics;
using System.IO;
using System.Text;

namespace Telly;

/// <summary>
/// "Désinstaller Telly" from Réglages › Aide: saves the viewer's answer about their data, starts the Velopack
/// uninstaller (which runs Cleanup through the uninstall hook in Program.cs), and leaves a small watcher that
/// says "Telly a bien été retiré" once it is done — Windows itself says nothing.
/// </summary>
internal static class Uninstaller
{
    /// <summary>Velopack layout: %LOCALAPPDATA%\Telly\current\Telly.exe next to %LOCALAPPDATA%\Telly\Update.exe.</summary>
    static string UpdateExe => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Update.exe"));

    /// <summary>False in a development build (nothing installed to remove).</summary>
    public static bool Available => File.Exists(UpdateExe);

    public static bool Start(bool keepData)
    {
        if (!Available) return false;
        Cleanup.SaveChoice(keepData);
        Journal.Write("uninstall", keepData ? "désinstallation, données gardées" : "désinstallation, données effacées");
        // Started from %TEMP%, never from Telly's own folder: a process whose working directory is that folder locks
        // it, and Velopack could not remove it (the "current" folder used to stay behind).
        var temp = Path.GetTempPath();
        using var update = Process.Start(new ProcessStartInfo(UpdateExe, "uninstall --silent") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = temp });
        if (update is null) return false;
        var installDir = Path.GetDirectoryName(UpdateExe)!;
        var script = Cleanup.UninstallWatcherScript(update.Id, Path.Combine(AppContext.BaseDirectory, "Telly.exe"), installDir, keepData);
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        try
        {
            // Hidden PowerShell (on every Windows) that waits for the uninstall to really finish, then says so.
            Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {encoded}")
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = temp })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception) { /* the uninstall goes on; only the final message is lost */ }
        return true;
    }
}
