using System.Windows;
using System.Windows.Media;

namespace Telly;

public partial class App : Application
{
    /// <summary>What Telly was started with, parsed once (<see cref="LaunchOptions"/>).</summary>
    public static LaunchOptions Options { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        Options = LaunchOptions.Parse(e.Args);
        LibVLCSharp.Shared.Core.Initialize();
        // The accent colour chosen in Réglages replaces the default before any window resolves it.
        try { Resources["Accent"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Prefs.Current.Accent)); }
        catch (FormatException) { }
        // An unexpected error shows « Telly a eu un souci » and restarts by itself, never a Windows crash box.
        DispatcherUnhandledException += (_, ev) =>
        {
            ev.Handled = true;
            if (MainWindow is MainWindow mw) mw.ShowProblem(ev.Exception);
        };
        base.OnStartup(e);
        if (Environment.GetEnvironmentVariable("TELLY_DEBUG") is { Length: > 0 } trace)
            System.IO.File.AppendAllText(trace, $"{DateTime.Now:HH:mm:ss.fff} start args=[{string.Join(' ', e.Args)}] setupDone={Prefs.Current.SetupDone}\n");

        // The five-step welcome on first launch (or with --setup), then the TV.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if ((!Prefs.Current.SetupDone && !Options.NoSetup) || Options.Setup)
        {
            var setup = new SetupWindow(ChannelStore.Load()) { Topmost = Options.Topmost };
            if (setup.ShowDialog() != true) { Shutdown(); return; }
        }
        var tv = new MainWindow();
        MainWindow = tv;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        tv.Show();
    }
}
