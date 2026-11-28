using System.IO;
using System.Text.Json;

namespace Telly;

/// <summary>
/// Local detailed journal (support): what happened, when, on which channel — one file per day in
/// %LOCALAPPDATA%\Telly\journal, kept 30 days, never sent anywhere. Read by the Diagnostic screen so the helper
/// can answer "it cut out last night".
/// Kinds: start, play, stall, reconnect, unavailable, fallback, quality, update, install, crash, idle.
/// </summary>
public static class Journal
{
    public sealed record Entry(DateTime At, string Kind, string Text, string? Channel);

    static readonly object Gate = new();
    static string Dir => Path.Combine(Settings.Dir, "journal");
    const int KeepDays = 30;

    public static void Write(string kind, string text, Channel? c = null)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Dir);
                var e = new Entry(DateTime.Now, kind, text, c is null ? null : $"{c.Number} {c.Name}");
                File.AppendAllText(Path.Combine(Dir, $"{DateTime.Now:yyyy-MM-dd}.log"), JsonSerializer.Serialize(e) + "\n");
            }
        }
        catch (Exception ex) when (Expected.Disk(ex)) { } // the journal must never break the TV
    }

    /// <summary>Deletes days older than 30 days (called once at start-up).</summary>
    public static void Prune()
    {
        try
        {
            if (!Directory.Exists(Dir)) return;
            foreach (var f in Directory.GetFiles(Dir, "*.log"))
                if (DateTime.TryParse(Path.GetFileNameWithoutExtension(f), out var d) && d < DateTime.Today.AddDays(-KeepDays)) File.Delete(f);
        }
        catch (Exception ex) when (Expected.Disk(ex)) { } // pruning waits for the next start
    }

    public static List<Entry> Read(DateTime day)
    {
        var path = Path.Combine(Dir, $"{day:yyyy-MM-dd}.log");
        var list = new List<Entry>();
        try
        {
            if (!File.Exists(path)) return list;
            lock (Gate)
                foreach (var line in File.ReadAllLines(path))
                    if (line.Length > 0 && JsonSerializer.Deserialize<Entry>(line) is { } e) list.Add(e);
        }
        catch (Exception ex) when (Expected.Disk(ex) || Expected.Data(ex)) { } // a day that cannot be read shows empty
        return list;
    }

    /// <summary>Per day over the last n days: number of cuts (stall/reconnect/unavailable) and of plays.</summary>
    public static List<(DateTime Day, int Cuts, int Plays, int Crashes)> Summary(int days = 30) =>
        Enumerable.Range(0, days).Select(i => DateTime.Today.AddDays(-i)).Select(d =>
        {
            var e = Read(d);
            return (d, e.Count(x => x.Kind is "stall" or "reconnect" or "unavailable"), e.Count(x => x.Kind == "play"), e.Count(x => x.Kind == "crash"));
        }).ToList();
}
