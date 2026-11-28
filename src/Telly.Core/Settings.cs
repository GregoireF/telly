using System.IO;

namespace Telly;

/// <summary>
/// Where Telly keeps its data, and the little it remembers between starts. The data folder is %APPDATA%\Telly, apart
/// from %LOCALAPPDATA%\Telly, which belongs to the installer (Velopack replaces it on every update). Files:
/// docs/reference/files-and-folders.md.
/// </summary>
public static class Settings
{
    /// <summary>%APPDATA%\Telly, or <c>TELLY_DATA_DIR</c> (tests, portable use).</summary>
    internal static readonly string Dir = Environment.GetEnvironmentVariable("TELLY_DATA_DIR") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Telly");

    public static string WebViewDataDir => Path.Combine(Dir, "WebView2");

    /// <summary>The channel Telly reopens on.</summary>
    public static string? LastChannel
    {
        get => ReadLine("last-channel.txt");
        set => WriteLine("last-channel.txt", value);
    }

    /// <summary>The last TV channel (not a radio): where « Retour à la télé » goes, even after a restart.</summary>
    public static string? LastTvChannel
    {
        get => ReadLine("last-tv-channel.txt");
        set => WriteLine("last-tv-channel.txt", value);
    }

    /// <summary>The installer's folder, where builds before the public 1.0.0 kept their data. Tests point it elsewhere.</summary>
    internal static string OldDir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Telly");

    /// <summary>
    /// Moves, once, the data that builds before 1.0.0 wrote into the installer's folder, so an update never takes the
    /// viewer's favourites and lists with it. The installer's own files stay where they are.
    /// </summary>
    public static void MigrateOldData()
    {
        try
        {
            if (!Directory.Exists(OldDir)) return;
            Directory.CreateDirectory(Dir);
            foreach (var f in (string[])["prefs.json", "favorites.txt", "last-channel.txt", "channels.json", "diagnostic.log", "startup-error.log"])
            {
                var (src, dst) = (Path.Combine(OldDir, f), Path.Combine(Dir, f));
                if (File.Exists(src) && !File.Exists(dst)) File.Move(src, dst);
            }
            foreach (var d in (string[])["imports", "journal", "logos", "epg", "WebView2"])
            {
                var (src, dst) = (Path.Combine(OldDir, d), Path.Combine(Dir, d));
                if (Directory.Exists(src) && !Directory.Exists(dst)) Directory.Move(src, dst);
            }
        }
        catch (Exception ex) when (Expected.Disk(ex)) { } // a failed move costs a cache, never the start
    }

    static string? ReadLine(string file)
    {
        try { return File.Exists(Path.Combine(Dir, file)) ? File.ReadAllText(Path.Combine(Dir, file)).Trim() : null; }
        catch (Exception ex) when (Expected.Disk(ex)) { return null; }
    }

    static void WriteLine(string file, string? value)
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(Path.Combine(Dir, file), value ?? ""); }
        catch (Exception ex) when (Expected.Disk(ex)) { }
    }
}
