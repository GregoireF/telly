namespace Telly;

/// <summary>
/// What Telly was started with. A viewer only ever starts it plainly, or with a playlist or link to add
/// (« Ouvrir avec Telly »); every other option is a support or test hook, documented in
/// docs/reference/command-line.md. Parsed once, at start-up.
/// </summary>
public sealed record LaunchOptions
{
    /// <summary>Show the welcome again (<c>--setup</c>).</summary>
    public bool Setup { get; init; }

    /// <summary>Never show the welcome, first launch included (<c>--no-setup</c>).</summary>
    public bool NoSetup { get; init; }

    /// <summary>Open on the Accueil instead of the picture (<c>--home</c>).</summary>
    public bool Home { get; init; }

    /// <summary>Stay above every other window (<c>--topmost</c>).</summary>
    public bool Topmost { get; init; }

    /// <summary>Start on this channel number instead of the last one watched (<c>--channel 2</c>).</summary>
    public int? Channel { get; init; }

    /// <summary>A plain window at the top left instead of full screen, for recordings (<c>--window 1600x900</c>).</summary>
    public (int Width, int Height)? Window { get; init; }

    /// <summary>Keys to replay inside Telly (<c>--keys "wait3000 Down Enter"</c>): key names and <c>waitN</c> pauses.</summary>
    public IReadOnlyList<string> Keys { get; init; } = [];

    /// <summary>A screen to open after start (<c>--open settings:section</c>, <c>channels</c>, <c>diagnostic</c>…).</summary>
    public string? Open { get; init; }

    /// <summary>Run Telly's own uninstall, keeping (true) or erasing (false) the viewer's data (<c>--uninstall keep|erase</c>).</summary>
    public bool? UninstallKeepingData { get; init; }

    /// <summary>The playback engine: <c>auto</c> (by channel family, <see cref="EnginePolicy"/>), or <c>vlc</c> / <c>mpv</c> to force one.</summary>
    public string Engine { get; init; } = "auto";

    /// <summary>Playlist files and links to add (« Ouvrir avec Telly »).</summary>
    public IReadOnlyList<string> Imports { get; init; } = [];

    /// <summary>Parses the arguments after the program name. Unknown or malformed options are ignored.</summary>
    public static LaunchOptions Parse(IReadOnlyList<string> args, Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        string? Next(int i) => i + 1 < args.Count ? args[i + 1] : null;
        var o = new LaunchOptions();
        var imports = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--setup": o = o with { Setup = true }; break;
                case "--no-setup": o = o with { NoSetup = true }; break;
                case "--home": o = o with { Home = true }; break;
                case "--topmost": o = o with { Topmost = true }; break;
                case "--channel" when int.TryParse(Next(i), out var n): o = o with { Channel = n }; i++; break;
                case "--window" when Next(i)?.Split('x') is [var w, var h] && int.TryParse(w, out var ww) && int.TryParse(h, out var wh):
                    o = o with { Window = (ww, wh) }; i++; break;
                case "--keys" when Next(i) is { } keys:
                    o = o with { Keys = keys.Split(' ', StringSplitOptions.RemoveEmptyEntries) }; i++; break;
                case "--open" when Next(i) is { } what: o = o with { Open = what }; i++; break;
                case "--engine" when Next(i) is "auto" or "vlc" or "mpv": o = o with { Engine = Next(i)! }; i++; break;
                case "--uninstall" when Next(i) is "keep" or "erase": o = o with { UninstallKeepingData = Next(i) == "keep" }; i++; break;
                case var a when a.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                             || a.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || fileExists(a):
                    imports.Add(a); break;
            }
        }
        return o with { Imports = imports };
    }

    /// <summary>A <c>waitN</c> step of <see cref="Keys"/>: how long to pause, in milliseconds.</summary>
    public static int? WaitMilliseconds(string step) =>
        step.StartsWith("wait", StringComparison.Ordinal) && int.TryParse(step.AsSpan(4), out var ms) ? ms : null;
}
