using System.Windows.Input;

namespace Telly;

/// <summary>
/// The support and test hooks of <see cref="LaunchOptions"/> that act on the TV window (docs/reference/command-line.md).
/// Keys are replayed inside Telly only, never through the system keyboard, which would type into whatever window
/// has the focus.
/// </summary>
public partial class MainWindow
{
    async Task ReplayKeysAsync(IReadOnlyList<string> steps)
    {
        await Task.Delay(3000);
        foreach (var step in steps)
        {
            if (LaunchOptions.WaitMilliseconds(step) is { } ms) { await Task.Delay(ms); continue; }
            var key = step.Length == 1 && char.IsDigit(step[0]) ? Key.D0 + (step[0] - '0')
                : Enum.TryParse<Key>(step, ignoreCase: true, out var k) ? k : Key.None;
            if (key != Key.None) HandleKey(key);
            await Task.Delay(700);
        }
    }

    /// <summary><c>--open</c>: a screen or a state that is otherwise hard to reach in a test or a screenshot.</summary>
    void OpenForTest(string what)
    {
        var (screen, section) = what.Split(':', 2) is [var a, var b] ? (a, b) : (what, null);
        switch (screen)
        {
            case "channels": new ChannelsWindow(_channels) { Owner = this, Topmost = true }.ShowDialog(); break;
            case "diagnostic": OpenDiagnostic(); break;
            case "problem": throw new InvalidOperationException("Test of the « Telly a eu un souci » screen (--open problem)");
            case "reconnect": _health.SetFailures(2); _overlay.ShowReconnect(OverlayWindow.Trouble.Reconnecting, _current, 2, 5, 5); break;
            case "offline": _overlay.ShowReconnect(OverlayWindow.Trouble.Offline, _current, 1, 5, 30); break;
            case "uninstall": _overlay.ShowUninstall(); break;
            case "uninstall2": _overlay.ShowUninstallData(); break;
            default: OpenSettings(section); break;
        }
    }
}
