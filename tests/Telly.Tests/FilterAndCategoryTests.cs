namespace Telly.Tests;

public class FilterAndCategoryTests
{
    [Theory]
    [InlineData("TF1", "General", "TF1.fr", true)]
    [InlineData("Réunion La 1ère", "General", "Reunion1ere.re", false)]   // outre-mer by country code
    [InlineData("Disney Junior", "Kids", null, false)]
    [InlineData("Gulli", "General", null, false)]
    [InlineData("BFM Lyon", "News", null, false)]                         // other region
    [InlineData("BFM Grand Lille", "News", null, true)]                   // regional, kept
    [InlineData("Pluto TV Télé-réalité", "Entertainment", null, false)]
    [InlineData("KTO", "Religious", null, false)]
    public void Import_filter(string name, string group, string? tvgId, bool keep) =>
        Assert.Equal(keep, ImportFilter.Keep(name, group, tvgId));

    [Theory]
    [InlineData("News", "x", false, "Info")]
    [InlineData("Sports", "x", false, "Info")]
    [InlineData("Movies;Series", "x", false, "Films & séries")]
    [InlineData("Music", "x", false, "Films & séries")]
    [InlineData("General", "x", false, Categories.Tnt)]
    [InlineData(null, "x", true, "Radio")]
    public void Group_titles_map_to_the_five_pills(string? group, string name, bool audio, string expected) =>
        Assert.Equal(expected, Categories.FromGroup(group, name, audio));

    [Fact]
    public void There_are_exactly_five_pills() => Assert.Equal(5, Categories.All.Length);
}
