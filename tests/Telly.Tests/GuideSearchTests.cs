namespace Telly.Tests;

public class GuideSearchTests
{
    static readonly DateTimeOffset Now = new(2026, 11, 27, 20, 0, 0, TimeSpan.FromHours(1));
    static readonly Channel Equipe = TestSetup.Tv("lequipe", 21, "Info");
    static readonly Channel France2 = TestSetup.Tv("france2", 2, "Chaînes TNT");
    static readonly Channel Bfm = TestSetup.Tv("bfmtv", 13, "Info");

    static Epg.Show Show(string title, int fromMinutes, int toMinutes, string? sub = null) =>
        new(title, sub, Now.AddMinutes(fromMinutes), Now.AddMinutes(toMinutes));

    static readonly (Channel, Epg.Show)[] Guide =
    [
        (France2, Show("Journal de 20h", -10, 40)),
        (Bfm, Show("Météo", 30, 35, "Météo-France")),
        (Equipe, Show("Football", 45, 150, "Ligue des champions")),
        (Equipe, Show("L'Équipe du soir", -30, 30)),
        (France2, Show("Football : Coupe de France", 60 * 20, 60 * 22)),
        (Bfm, Show("Football hier", -200, -100)),
        (France2, Show("Football dans trois jours", 60 * 72, 60 * 74)),
    ];

    static List<GuideSearch.Hit> Find(string q) => GuideSearch.Find(q, Guide, Now);

    [Fact]
    public void Shows_on_now_come_first_then_the_next_ones_by_start_time() =>
        Assert.Equal(["Football", "Football : Coupe de France"], Find("foot").Select(h => h.Show.Title));

    [Fact]
    public void Accents_and_capitals_do_not_matter() => Assert.Equal("Météo", Assert.Single(Find("METEO")).Show.Title);

    [Fact]
    public void Every_word_must_match_in_the_title_or_the_subtitle()
    {
        Assert.Equal("Football", Assert.Single(Find("foot champions")).Show.Title);
        Assert.Empty(Find("foot tennis"));
    }

    [Fact]
    public void Past_shows_and_shows_more_than_two_days_away_are_left_out() =>
        Assert.DoesNotContain(Find("football"), h => h.Show.Title is "Football hier" or "Football dans trois jours");

    [Fact]
    public void A_series_repeated_on_a_channel_appears_once_at_its_next_episode()
    {
        (Channel, Epg.Show)[] repeats = [(France2, Show("Foot 2 rue", 60, 80, "Épisode 1")), (France2, Show("Foot 2 rue", 90, 110, "Épisode 2")), (Bfm, Show("Foot 2 rue", 70, 90))];
        var hits = GuideSearch.Find("foot", repeats, Now);
        Assert.Equal([(2, 60), (13, 70)], hits.Select(h => (h.Channel.Number, (int)(h.Show.Start - Now).TotalMinutes)));
    }

    [Fact]
    public void A_show_on_now_is_flagged() => Assert.True(Assert.Single(Find("equipe du soir")).OnNow);

    [Theory]
    [InlineData("", 0)]
    [InlineData("   ", 0)]
    [InlineData("'", 0)]
    public void An_empty_query_finds_nothing(string q, int count) => Assert.Equal(count, Find(q).Count);

    [Theory]
    [InlineData("Météo-France", "meteo france")]
    [InlineData("  L'Équipe   du SOIR ", "l equipe du soir")]
    [InlineData("13h15, le dimanche", "13h15 le dimanche")]
    public void Normalize_keeps_only_lower_case_letters_and_digits(string s, string expected) =>
        Assert.Equal(expected, GuideSearch.Normalize(s));
}
