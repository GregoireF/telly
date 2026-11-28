namespace Telly.Tests;

public class LaunchOptionsTests
{
    static LaunchOptions Parse(params string[] args) => LaunchOptions.Parse(args, path => path.EndsWith(".m3u", StringComparison.Ordinal));

    [Fact]
    public void A_plain_start_has_no_option()
    {
        var o = Parse();
        Assert.False(o.Setup || o.NoSetup || o.Home || o.Topmost);
        Assert.Null(o.Channel ?? (object?)o.Window ?? o.Open ?? (object?)o.UninstallKeepingData);
        Assert.Empty(o.Keys);
        Assert.Empty(o.Imports);
    }

    [Fact]
    public void The_demo_recording_options_are_read()
    {
        var o = Parse("--no-setup", "--topmost", "--home", "--channel", "2", "--window", "1600x900", "--keys", "wait8000 Right  Enter");
        Assert.True(o.NoSetup && o.Topmost && o.Home);
        Assert.Equal(2, o.Channel);
        Assert.Equal((1600, 900), o.Window);
        Assert.Equal(["wait8000", "Right", "Enter"], o.Keys);
    }

    [Theory]
    [InlineData(new string[0], "auto")]
    [InlineData(new[] { "--engine", "mpv" }, "mpv")]
    [InlineData(new[] { "--engine", "vlc" }, "vlc")]
    [InlineData(new[] { "--engine", "gstreamer" }, "auto")]
    public void The_engine_is_chosen_by_family_unless_one_is_forced(string[] args, string engine) => Assert.Equal(engine, Parse(args).Engine);

    [Theory]
    [InlineData("keep", true)]
    [InlineData("erase", false)]
    public void The_uninstall_hook_says_what_to_do_with_the_data(string answer, bool keep) =>
        Assert.Equal(keep, Parse("--uninstall", answer).UninstallKeepingData);

    [Fact]
    public void Malformed_options_are_ignored_rather_than_guessed()
    {
        var o = Parse("--channel", "two", "--window", "big", "--uninstall", "maybe", "--keys");
        Assert.Null(o.Channel);
        Assert.Null(o.Window);
        Assert.Null(o.UninstallKeepingData);
        Assert.Empty(o.Keys);
    }

    [Fact]
    public void Playlists_and_links_are_imported_and_other_words_are_not() =>
        Assert.Equal(["C:\\tv.m3u", "https://x/list.m3u8"], Parse("C:\\tv.m3u", "https://x/list.m3u8", "hello", "--open", "settings:aide").Imports);

    [Theory]
    [InlineData("wait1500", 1500)]
    [InlineData("Down", null)]
    [InlineData("waitlong", null)]
    public void Wait_steps_are_told_from_keys(string step, int? ms) => Assert.Equal(ms, LaunchOptions.WaitMilliseconds(step));
}
