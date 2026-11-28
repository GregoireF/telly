namespace Telly;

/// <summary>What the player should do after a failure.</summary>
public enum RetryKind
{
    /// <summary>First failure: try again at once, quietly.</summary>
    Retry,
    /// <summary>Tries 2 to 5: "Reconnexion…" screen with a countdown.</summary>
    Reconnecting,
    /// <summary>No network at all: wait 30 s.</summary>
    Offline,
    /// <summary>The channel itself is down after 5 tries: once a minute.</summary>
    Unavailable,
    /// <summary>The broadcaster's CDN refuses our player: open its official live page instead.</summary>
    Fallback,
}

/// <summary>A retry decision: what to show, the try number, the wait, and the journal entry to write (if any).</summary>
public sealed record RetryPlan(RetryKind Kind, int Tries, int DelaySeconds, string? JournalKind);

/// <summary>What one watchdog tick (every second) found.</summary>
public enum WatchResult
{
    /// <summary>Nothing to do.</summary>
    None,
    /// <summary>The planned retry time has come: play the channel again.</summary>
    RetryNow,
    /// <summary>The first picture arrived: hide loading, reconnect and splash screens.</summary>
    Started,
    /// <summary>The picture moves on.</summary>
    Progress,
    /// <summary>Nothing after 8 s: the live does not start.</summary>
    NeverStarted,
    /// <summary>Stuck for 15 s after it started: the picture is frozen for good.</summary>
    Frozen,
    /// <summary>A real freeze (≥ 3 s), counted once per episode: the quality may step down.</summary>
    Freeze,
}

/// <summary>
/// Health of the stream being played: failures, back-off between retries, freeze detection.
/// Pure logic (no player, no clock of its own) so every rule is unit-tested; MainWindow applies the results.
/// </summary>
public sealed class PlaybackHealth
{
    /// <summary>Tries before the channel is reported down.</summary>
    public const int MaxTries = 5;
    static readonly int[] Backoff = [0, 2, 5, 15, 30];

    long _lastTime = -1;
    DateTime _lastProgress;
    bool _inFreeze;

    /// <summary>Failed starts in a row on this channel.</summary>
    public int Failures { get; private set; }

    /// <summary>When the next try is due, if one is planned.</summary>
    public DateTime? RetryAt { get; private set; }

    /// <summary>The picture has moved at least once since the (re)start.</summary>
    public bool HasPicture => _lastTime > 0;

    /// <summary>Cuts (second failure in a row) since Telly started, for the Diagnostic screen.</summary>
    public int Cuts { get; private set; }

    /// <summary>A channel (re)starts. A new channel also forgets past failures.</summary>
    public void Start(DateTime now, bool newChannel)
    {
        RetryAt = null;
        _lastTime = -1;
        _lastProgress = now;
        if (!newChannel) return;
        Failures = 0;
        _inFreeze = false;
    }

    /// <summary>Forces the try counter (test screens and "Reconnexion" previews).</summary>
    public void SetFailures(int failures) => Failures = Math.Max(0, failures);

    /// <summary>Records a failure and plans what comes next; null when a retry is already planned.</summary>
    public RetryPlan? Fail(DateTime now, bool online, bool canFallback)
    {
        if (RetryAt is not null) return null;
        Failures++;
        var journal = Failures switch { 1 => "stall", 2 => "reconnect", MaxTries + 1 => "unavailable", _ => null };
        if (Failures == 2) Cuts++;
        var delay = Backoff[Math.Min(Failures - 1, Backoff.Length - 1)];

        if (Failures >= 2 && canFallback && online) return new(RetryKind.Fallback, Failures, 0, journal);
        if (!online) return Plan(RetryKind.Offline, Failures, 30, journal, now);
        if (Failures > MaxTries) return Plan(RetryKind.Unavailable, MaxTries, 60, journal, now);
        return Plan(Failures >= 2 ? RetryKind.Reconnecting : RetryKind.Retry, Failures, delay, journal, now);
    }

    RetryPlan Plan(RetryKind kind, int tries, int delay, string? journal, DateTime now)
    {
        RetryAt = now.AddSeconds(delay);
        return new(kind, tries, delay, journal);
    }

    /// <summary>
    /// One watchdog tick. <paramref name="playerTime"/> is the player's position in ms, or null when the
    /// picture is not ours to watch (web page, nothing playing).
    /// </summary>
    public WatchResult Tick(DateTime now, bool paused, long? playerTime)
    {
        if (RetryAt is DateTime at) return now >= at ? WatchResult.RetryNow : WatchResult.None;
        if (paused) { _lastProgress = now; return WatchResult.None; } // a paused radio is not a frozen stream
        if (playerTime is not long t) return WatchResult.None;

        if (t > 0 && t != _lastTime)
        {
            var started = _lastTime <= 0;
            if (started) Failures = 0;
            _lastTime = t;
            _lastProgress = now;
            _inFreeze = false;
            return started ? WatchResult.Started : WatchResult.Progress;
        }
        var stuck = now - _lastProgress;
        if (stuck > TimeSpan.FromSeconds(_lastTime <= 0 ? 8 : 15)) return _lastTime <= 0 ? WatchResult.NeverStarted : WatchResult.Frozen;
        if (_lastTime > 0 && !_inFreeze && stuck > TimeSpan.FromSeconds(3))
        {
            _inFreeze = true;
            return WatchResult.Freeze;
        }
        return WatchResult.None;
    }
}
