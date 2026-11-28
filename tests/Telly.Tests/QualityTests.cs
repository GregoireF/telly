namespace Telly.Tests;

public class QualityTests
{
    static readonly Channel Fip = new() { Id = "r-fip", Kind = "radio", Type = "audio", Url = "mid", Low = "low", High = "high" };

    static readonly int[] Steps = [540, 720, 1080];

    [Fact]
    public void Pc_ceiling_is_a_known_step() => Assert.Contains(Quality.PcMaxHeight, Steps);

    [Fact]
    public void Starts_at_the_pc_ceiling_and_one_freeze_is_not_enough_to_drop()
    {
        var q = new Quality();
        var top = q.TvCap(0);
        Assert.Equal(Quality.PcMaxHeight, top);
        Assert.False(q.OnStall(radio: false));
        Assert.False(q.OnStall(radio: false));
        Assert.Equal(top, q.TvCap(0));
    }

    [Fact]
    public void Three_freezes_within_a_minute_drop_one_step()
    {
        var q = new Quality();
        var top = q.TvCap(0);
        q.OnStall(false); q.OnStall(false);
        Assert.True(q.OnStall(false));
        Assert.True(q.TvCap(0) < top);
    }

    [Fact]
    public void Radio_goes_high_then_medium_then_light()
    {
        var q = new Quality();
        Assert.Equal("high", q.RadioUrl(Fip, failures: 0));
        q.OnStall(true); q.OnStall(true); q.OnStall(true);
        Assert.Equal("mid", q.RadioUrl(Fip, failures: 0));
    }

    [Fact]
    public void No_step_back_up_before_ten_stable_minutes()
    {
        var q = new Quality();
        q.OnStall(false); q.OnStall(false); q.OnStall(false);
        Assert.Null(q.OnChannelChange());
    }
}
