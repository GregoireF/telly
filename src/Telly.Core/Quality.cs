namespace Telly;

/// <summary>
/// Automatic quality (docs/explanation/picture-quality.md): a ceiling for TV, a stream choice for radio.
/// TV: LibVLC plays the best variant under a ceiling that comes from the PC (cores, memory) and the viewer's choice;
/// three freezes within a minute lower it one step, ten calm minutes raise it again, at the next channel change, so
/// the picture is never interrupted just to go up.
/// Radio: same idea over the station's high / medium / light streams.
/// </summary>
public sealed class Quality
{
    static readonly int[] Ladder = [1080, 720, 540, 360, 270];
    public int TvStep { get; private set; }
    public int RadioStep { get; private set; }
    DateTime _stableSince = DateTime.UtcNow;
    readonly Queue<DateTime> _stalls = new();

    /// <summary>Highest resolution this PC handles comfortably.</summary>
    public static int PcMaxHeight
    {
        get
        {
            var cores = Environment.ProcessorCount;
            var ramGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024 * 1024);
            return cores >= 8 && ramGb >= 7.5 ? 1080 : cores >= 4 && ramGb >= 3.5 ? 720 : 540;
        }
    }

    /// <summary>The height ceiling to pass to VLC now, from the settings, the PC and recent trouble.</summary>
    public int TvCap(int extraFailures)
    {
        var top = Prefs.Current.Quality switch { "moyenne" => 540, "eco" => 270, _ => PcMaxHeight };
        var steps = Ladder.Where(h => h <= top).ToArray();
        return steps[Math.Min(TvStep + extraFailures, steps.Length - 1)];
    }

    /// <summary>Radio stream for the current step: always the best one, lighter only after real cuts.</summary>
    public string RadioUrl(Channel c, int failures)
    {
        var step = Math.Min(2, RadioStep + (failures >= 2 ? 1 : 0));
        return step switch
        {
            0 => c.High ?? c.Url,
            1 => c.Url,
            _ => c.Low ?? c.Url,
        };
    }

    /// <summary>A rebuffer while playing. Returns true when it is time to step down (3 within a minute).</summary>
    public bool OnStall(bool radio)
    {
        var now = DateTime.UtcNow;
        _stableSince = now;
        _stalls.Enqueue(now);
        while (_stalls.Count > 0 && now - _stalls.Peek() > TimeSpan.FromMinutes(1)) _stalls.Dequeue();
        if (_stalls.Count < 3) return false;
        _stalls.Clear();
        if (radio) { if (RadioStep >= 2) return false; RadioStep++; }
        else { if (TvStep >= Ladder.Length - 1) return false; TvStep++; }
        return true;
    }

    /// <summary>Called on every channel change: after 10 stable minutes, go one step back up.</summary>
    public string? OnChannelChange()
    {
        if (DateTime.UtcNow - _stableSince < TimeSpan.FromMinutes(10)) return null;
        string? note = null;
        if (TvStep > 0) { TvStep--; note = "qualité télé relevée"; }
        if (RadioStep > 0) { RadioStep--; note = (note is null ? "" : note + ", ") + "qualité radio relevée"; }
        if (note is not null) _stableSince = DateTime.UtcNow;
        return note;
    }
}
