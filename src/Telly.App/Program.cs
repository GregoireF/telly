using System.IO;
using Velopack;

namespace Telly;

public static class Program
{
    /// <summary>
    /// Velopack must run before anything else: it handles the install / update / uninstall hooks
    /// (shortcuts, first run after an update) and exits early when Windows calls it for those.
    /// Any start-up failure is written to %LOCALAPPDATA%\Telly\startup-error.log for the helper.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        // French everywhere (dates, numbers), whatever the Windows display language.
        var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = fr;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = fr;
        try
        {
            Trace("velopack");
            VelopackApp.Build()
                .OnFirstRun(_ => Journal.Write("install", "Telly installé"))
                .OnAfterUpdateFastCallback(v => Journal.Write("update", $"mis à jour en {v}"))
                // Every uninstall (Telly's own screen or Windows Settings): start-up entry, caches, web profile and
                // logs go; the viewer's data goes too only if they chose "tout effacer" in Telly.
                .OnBeforeUninstallFastCallback(_ => Cleanup.RemoveTraces(Cleanup.KeepDataChoice()))
                .Run();
            Settings.MigrateOldData();
            Trace("app");
            var app = new App();
            app.InitializeComponent();
            Trace("run");
            app.Run();
        }
        catch (Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "startup-error.log"), $"{DateTime.Now:s}\n{ex}\n\n");
            }
            catch (Exception logEx) when (Expected.Disk(logEx)) { }
            throw;
        }
    }

    static void Trace(string step)
    {
        if (Environment.GetEnvironmentVariable("TELLY_DEBUG") is { Length: > 0 } f)
            try { File.AppendAllText(f, $"{DateTime.Now:HH:mm:ss.fff} startup {step}\n"); } catch (Exception ex) when (Expected.Disk(ex)) { }
    }
}
