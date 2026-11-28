namespace Telly.Tests;

public class RowNavigatorTests
{
    // Favoris (2), Info (3), TNT (2), Radio (1): the same shape as the Accueil.
    readonly Dictionary<string, List<Channel>> _rows = new()
    {
        [Categories.Fav] = [TestSetup.Tv("bfmtv", 13, "Info"), TestSetup.Tv("lequipe", 21, "Info")],
        ["Info"] = [TestSetup.Tv("bfmtv", 13, "Info"), TestSetup.Tv("cnews", 14, "Info"), TestSetup.Tv("lequipe", 21, "Info")],
        [Categories.Tnt] = [TestSetup.Tv("france2", 2), TestSetup.Tv("arte", 7)],
        ["Radio"] = [TestSetup.Tv("fip", 103, "Radio")],
    };
    string? _playing;

    RowNavigator Nav() => new(() => [.. _rows.Keys], c => _rows.TryGetValue(c, out var l) ? l : [], () => _playing);

    [Fact]
    public void Right_and_left_wrap_round_inside_a_row()
    {
        var n = Nav();
        n.Cat = "Info";
        n.MoveFocus(-1);
        Assert.Equal("lequipe", n.Focused?.Id);
        n.MoveFocus(+1);
        Assert.Equal("bfmtv", n.Focused?.Id);
        n.Cat = "Films & séries"; // empty: nothing to move to
        n.MoveFocus(1);
        Assert.Null(n.Focused);
    }

    [Fact]
    public void Accueil_rows_do_not_wrap_and_remember_their_focus()
    {
        var n = Nav();
        Assert.False(n.MoveRow(-1));                 // already on the first row
        Assert.True(n.MoveRow(+1));                  // Favoris → Info
        n.MoveFocus(+2);                             // lequipe
        Assert.True(n.MoveRow(+1));                  // → TNT
        Assert.Equal(0, n.Focus);
        n.MoveFocus(+1);                             // arte
        Assert.True(n.MoveRow(+1));
        Assert.False(n.MoveRow(+1));                 // already on the last row
        Assert.True(n.MoveRow(-1));
        Assert.Equal("arte", n.Focused?.Id);         // TNT remembered arte
        Assert.True(n.MoveRow(-1));
        Assert.Equal("lequipe", n.Focused?.Id);      // Info remembered L'Équipe
    }

    [Fact]
    public void The_big_hero_shows_on_the_first_row_and_when_the_accueil_opens()
    {
        var n = Nav();
        Assert.False(n.Compact);
        n.MoveRow(+1);
        Assert.True(n.Compact);
        n.MoveRow(+1);
        n.MoveRow(-1);
        Assert.True(n.Compact);                      // still scrolled
        n.MoveRow(-1);
        Assert.False(n.Compact);                     // back on top
        n.MoveRow(+2);
        n.OpenHome();
        Assert.False(n.Compact);                     // reopening shows the big hero on the current row
        Assert.Equal(2, n.Row);
    }

    [Fact]
    public void Strip_categories_wrap_round_and_land_on_the_channel_playing()
    {
        var n = Nav();
        _playing = "cnews";
        n.MoveCat(-1);
        Assert.Equal("Radio", n.Cat);
        n.MoveCat(-2);
        Assert.Equal("Info", n.Cat);
        Assert.Equal("cnews", n.Focused?.Id);
        n.MoveCat(+1);
        Assert.Equal(0, n.Focus);                    // cnews is not in TNT: first channel
    }

    [Fact]
    public void A_pill_selects_its_category()
    {
        var n = Nav();
        _playing = "arte";
        n.Select(Categories.Tnt);
        Assert.Equal("arte", n.Focused?.Id);
        n.Select(Categories.Tnt);
        Assert.Equal(1, n.Focus);
    }

    [Fact]
    public void Click_chooses_then_watches()
    {
        var n = Nav();
        Assert.False(n.Choose("Info", "cnews"));     // another row: chosen
        Assert.Equal(("Info", "cnews"), (n.Cat, n.Focused?.Id));
        Assert.True(n.Choose("Info", "cnews"));      // the chosen one: watch it
        Assert.False(n.Choose("Info", "unknown"));
        n.MoveRow(-1);
        Assert.Equal(0, n.Focus);
        n.MoveRow(+1);
        Assert.Equal("cnews", n.Focused?.Id);        // remembered when the click changed row
    }

    [Fact]
    public void The_focus_follows_the_channel_playing_except_while_browsing()
    {
        var n = Nav();
        var arte = _rows[Categories.Tnt][1];
        n.Follow(arte, browsing: true);
        Assert.Equal(Categories.Fav, n.Cat);
        n.Follow(arte, browsing: false);
        Assert.Equal((Categories.Tnt, "arte"), (n.Cat, n.Focused?.Id));
        n.Follow(_rows["Info"][1], browsing: false);  // cnews: into its own category
        Assert.Equal(("Info", "cnews"), (n.Cat, n.Focused?.Id));
        n.Cat = "Info";
        n.Follow(_rows["Info"][0], browsing: false);  // already in the row: just the focus
        Assert.Equal(0, n.Focus);
        Assert.Throws<ArgumentNullException>(() => n.Follow(null!, false));
    }

    [Fact]
    public void A_favourite_playing_keeps_the_viewer_in_favoris()
    {
        var n = Nav();
        var cnews = TestSetup.Tv("cnews-fav", 14, "Info");
        if (!Favorites.Contains(cnews)) Favorites.Toggle(cnews);
        try
        {
            n.Follow(cnews, browsing: false);             // a favourite missing from this row: stay in Favoris
            Assert.Equal(Categories.Fav, n.Cat);
            Assert.Equal(0, n.Focus);
        }
        finally { Favorites.Toggle(cnews); }
    }

    [Fact]
    public void Shrinking_and_empty_categories_stay_safe()
    {
        var n = Nav();
        n.Cat = "Info";
        n.Focus = 2;
        _rows["Info"].RemoveAt(2);
        n.Clamp();
        Assert.Equal(1, n.Focus);

        n.Cat = "Films & séries";
        n.EnsureNotEmpty();
        Assert.Equal(Categories.Fav, n.Cat);
        n.EnsureNotEmpty();                          // already fine: unchanged
        Assert.Equal(Categories.Fav, n.Cat);

        var empty = new RowNavigator(() => [], _ => [], () => null) { Cat = "Info" };
        empty.MoveCat(1);
        empty.EnsureNotEmpty();
        Assert.Equal("Info", empty.Cat);
        Assert.Equal(0, empty.Remembered("Info"));
    }
}

public class LineupTests : IDisposable
{
    readonly List<Channel> _all =
    [
        TestSetup.Tv("france2", 2), TestSetup.Tv("arte", 7), TestSetup.Tv("w9", 9),
        TestSetup.Tv("bfmtv", 13, "Info"), new Channel { Id = "off", Number = 99, Category = "Info", Unavailable = true },
        new Channel { Id = "nocat", Number = 30 },
    ];

    public LineupTests() => Reset();

    public void Dispose()
    {
        Reset();
        GC.SuppressFinalize(this);
    }

    static void Reset()
    {
        Prefs.Current.Hidden.Clear();
        Prefs.Current.Order.Clear();
    }

    [Fact]
    public void Channels_without_category_go_to_tnt_by_number()
    {
        Assert.Equal(["france2", "arte", "w9", "nocat"], Lineup.For(_all, Categories.Tnt).Select(c => c.Id));
        Assert.Equal(["bfmtv"], Lineup.For(_all, "Info").Select(c => c.Id)); // the unavailable one is hidden
    }

    [Fact]
    public void Hidden_channels_and_custom_order_from_mes_chaines()
    {
        Prefs.Current.Hidden.Add("arte");
        Prefs.Current.Order[Categories.Tnt] = ["w9", "france2"];
        Assert.Equal(["w9", "france2", "nocat"], Lineup.For(_all, Categories.Tnt).Select(c => c.Id));
    }

    [Fact]
    public void Back_to_tv_never_lands_on_a_radio()
    {
        var radio = new Channel { Id = "franceinfo-radio", Number = 101, Kind = "radio", Category = "Radio" };
        List<Channel> all = [radio, .. _all];
        Assert.Equal("arte", Lineup.TvToReturnTo(all, "arte")?.Id);
        Assert.Equal("france2", Lineup.TvToReturnTo(all, "franceinfo-radio")?.Id); // Telly opened on a radio
        Assert.Equal("france2", Lineup.TvToReturnTo(all, null)?.Id);
        Assert.Equal("france2", Lineup.TvToReturnTo(all, "off")?.Id);              // an unavailable channel
        Assert.Null(Lineup.TvToReturnTo([radio], "x"));
        Settings.LastTvChannel = "arte";
        Assert.Equal("arte", Settings.LastTvChannel);
    }

    [Fact]
    public void Favoris_keeps_the_viewers_order_and_is_always_visible()
    {
        var fav = Lineup.For(_all, Categories.Fav).Select(c => c.Id).ToList();
        Assert.Equal(Favorites.Ids.Where(id => _all.Any(c => c.Id == id && !c.Unavailable)), fav);
        Assert.Equal([Categories.Fav, "Info", Categories.Tnt], Lineup.Visible(_all));
        Assert.Equal([Categories.Fav], Lineup.Visible([]));
    }
}
