namespace Telly;

/// <summary>
/// Where the viewer is among the categories (rows) and channels: Accueil rows, bottom strip and Guide share it.
/// The Accueil scrolls Google TV style: ▲ ▼ change row without wrapping and each row remembers its focus;
/// the strip and the Guide wrap round. Pure logic, unit-tested; OverlayWindow draws it.
/// </summary>
/// <param name="rows">The visible categories, in order.</param>
/// <param name="channels">The channels of a category, as shown.</param>
/// <param name="playingId">The channel playing now, if any.</param>
public sealed class RowNavigator(Func<IReadOnlyList<string>> rows, Func<string, IReadOnlyList<Channel>> channels, Func<string?> playingId)
{
    readonly Dictionary<string, int> _remembered = [];

    /// <summary>The current category.</summary>
    public string Cat { get; set; } = Categories.Fav;

    /// <summary>Index of the focused channel in the current category.</summary>
    public int Focus { get; set; }

    /// <summary>True once the viewer went down the Accueil; the first row (or reopening) brings the big hero back.</summary>
    public bool Scrolled { get; private set; }

    /// <summary>The Accueil shows its compact header (small preview, one line) instead of the big hero.</summary>
    public bool Compact => Scrolled && Row > 0;

    /// <summary>Index of the current category among the rows.</summary>
    public int Row => Math.Max(0, IndexOf(rows(), Cat));

    /// <summary>The focused channel, if the category has any.</summary>
    public Channel? Focused
    {
        get
        {
            var l = channels(Cat);
            return l.Count == 0 ? null : l[Math.Clamp(Focus, 0, l.Count - 1)];
        }
    }

    /// <summary>The Accueil opens on its big hero.</summary>
    public void OpenHome() => Scrolled = false;

    /// <summary>◀ ▶: previous / next channel of the category, wrapping round.</summary>
    public void MoveFocus(int delta)
    {
        var n = channels(Cat).Count;
        if (n == 0) return;
        Focus = ((Focus + delta) % n + n) % n;
    }

    /// <summary>Accueil ▲ ▼: previous / next row, without wrapping. Returns false at the first or last row.</summary>
    public bool MoveRow(int delta)
    {
        var r = rows();
        var i = IndexOf(r, Cat);
        var j = Math.Clamp(i + delta, 0, r.Count - 1);
        if (j == i) return false;
        _remembered[Cat] = Focus;
        if (delta > 0) Scrolled = true;
        Cat = r[j];
        Focus = Remembered(Cat);
        if (j == 0) Scrolled = false;
        return true;
    }

    /// <summary>Strip and Guide: previous / next category, wrapping round, focus on the channel playing.</summary>
    public void MoveCat(int delta)
    {
        var r = rows();
        if (r.Count == 0) return;
        var i = IndexOf(r, Cat);
        Cat = r[((i + delta) % r.Count + r.Count) % r.Count];
        Focus = PlayingIndexOrFirst(Cat);
    }

    /// <summary>A category pill was clicked.</summary>
    public void Select(string cat)
    {
        if (cat != Cat) _remembered[Cat] = Focus;
        Cat = cat;
        Focus = PlayingIndexOrFirst(cat);
    }

    /// <summary>
    /// A tile was clicked: the first click chooses it (in any row), a click on the chosen one watches it.
    /// Returns true when the tile should be watched.
    /// </summary>
    public bool Choose(string cat, string channelId)
    {
        var i = IndexOf(channels(cat), channelId);
        if (i < 0) return false;
        if (cat == Cat && i == Focus) return true;
        if (cat != Cat) { _remembered[Cat] = Focus; Cat = cat; }
        Focus = i;
        return false;
    }

    /// <summary>
    /// A channel started playing. While the viewer browses a screen with a preview (Accueil, Guide), the focus stays
    /// where it is; elsewhere it follows the channel, into its own category if needed.
    /// </summary>
    public void Follow(Channel c, bool browsing)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (browsing) return;
        var i = IndexOf(channels(Cat), c.Id);
        if (i < 0)
        {
            if (!(Cat == Categories.Fav && Favorites.Contains(c))) Cat = c.Category ?? Categories.Tnt;
            i = Math.Max(0, IndexOf(channels(Cat), c.Id));
        }
        Focus = i;
    }

    /// <summary>Keeps the focus inside the category after it shrank (favourite removed, channel hidden).</summary>
    public void Clamp() => Focus = Math.Min(Focus, Math.Max(0, channels(Cat).Count - 1));

    /// <summary>Falls back to the first category that has channels when the current one is empty.</summary>
    public void EnsureNotEmpty()
    {
        if (channels(Cat).Count > 0) return;
        foreach (var c in Categories.All)
            if (channels(c).Count > 0) { Cat = c; Focus = 0; return; }
    }

    /// <summary>Where the focus was last time in this row, else on the channel playing, else the first one.</summary>
    public int Remembered(string cat)
    {
        var n = channels(cat).Count;
        return _remembered.TryGetValue(cat, out var i) ? Math.Clamp(i, 0, Math.Max(0, n - 1)) : PlayingIndexOrFirst(cat);
    }

    int PlayingIndexOrFirst(string cat) => playingId() is { } id ? Math.Max(0, IndexOf(channels(cat), id)) : 0;

    static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }

    static int IndexOf(IReadOnlyList<Channel> list, string id)
    {
        for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return i;
        return -1;
    }
}
