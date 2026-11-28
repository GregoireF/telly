namespace Telly.Tests;

public class PlaybackHealthTests
{
    static readonly DateTime T0 = new(2026, 11, 26, 20, 0, 0, DateTimeKind.Utc);
    static DateTime At(double seconds) => T0.AddSeconds(seconds);

    [Fact]
    public void First_failure_retries_at_once_quietly_and_is_journaled_as_a_stall()
    {
        var h = new PlaybackHealth();
        h.Start(T0, newChannel: true);
        var plan = h.Fail(T0, online: true, canFallback: false);
        Assert.Equal(new RetryPlan(RetryKind.Retry, 1, 0, "stall"), plan);
        Assert.Equal(T0, h.RetryAt);
        Assert.Null(h.Fail(T0, true, false)); // a retry is already planned: the second report is ignored
    }

    [Fact]
    public void Retries_back_off_then_the_channel_is_reported_down_once_a_minute()
    {
        var h = new PlaybackHealth();
        var plans = new List<RetryPlan>();
        for (int i = 0; i < 7; i++)
        {
            h.Start(At(i * 100), newChannel: false); // each retry restarts the stream
            plans.Add(h.Fail(At(i * 100), true, false)!);
        }
        Assert.Equal([0, 2, 5, 15, 30, 60, 60], plans.Select(p => p.DelaySeconds));
        Assert.Equal([RetryKind.Retry, RetryKind.Reconnecting, RetryKind.Reconnecting, RetryKind.Reconnecting, RetryKind.Reconnecting, RetryKind.Unavailable, RetryKind.Unavailable], plans.Select(p => p.Kind));
        Assert.Equal(["stall", "reconnect", null, null, null, "unavailable", null], plans.Select(p => p.JournalKind));
        Assert.Equal(PlaybackHealth.MaxTries, plans[^1].Tries);
        Assert.Equal(1, h.Cuts);
    }

    [Fact]
    public void Offline_waits_30_seconds()
    {
        var h = new PlaybackHealth();
        var plan = h.Fail(T0, online: false, canFallback: true);
        Assert.Equal(RetryKind.Offline, plan!.Kind);
        Assert.Equal(At(30), h.RetryAt);
    }

    [Fact]
    public void Second_failure_opens_the_official_page_when_there_is_one()
    {
        var h = new PlaybackHealth();
        Assert.Equal(RetryKind.Retry, h.Fail(T0, true, canFallback: true)!.Kind);
        h.Start(At(1), newChannel: false);
        var plan = h.Fail(At(1), true, canFallback: true);
        Assert.Equal(RetryKind.Fallback, plan!.Kind);
        Assert.Null(h.RetryAt); // the page takes over: no retry planned
    }

    [Fact]
    public void A_new_channel_forgets_past_failures_but_a_retry_does_not()
    {
        var h = new PlaybackHealth();
        h.Fail(T0, true, false);
        h.Start(At(1), newChannel: false);
        Assert.Equal(1, h.Failures);
        h.Start(At(2), newChannel: true);
        Assert.Equal(0, h.Failures);
        h.SetFailures(-3);
        Assert.Equal(0, h.Failures);
    }

    [Fact]
    public void Watchdog_sees_the_start_the_progress_and_the_planned_retry()
    {
        var h = new PlaybackHealth();
        h.Start(T0, true);
        h.SetFailures(2);
        Assert.Equal(WatchResult.None, h.Tick(At(1), false, null));      // a web page: not ours to watch
        Assert.Equal(WatchResult.None, h.Tick(At(1), false, 0));         // nothing decoded yet
        Assert.Equal(WatchResult.Started, h.Tick(At(2), false, 400));
        Assert.True(h.HasPicture);
        Assert.Equal(0, h.Failures);                                     // the first picture clears the failures
        Assert.Equal(WatchResult.Progress, h.Tick(At(3), false, 1400));

        h.Fail(At(4), true, false);
        Assert.Equal(WatchResult.None, h.Tick(At(3.5), false, 1400));
        Assert.Equal(WatchResult.RetryNow, h.Tick(At(4), false, 1400));
    }

    [Fact]
    public void Never_started_after_8_seconds()
    {
        var h = new PlaybackHealth();
        h.Start(T0, true);
        Assert.Equal(WatchResult.None, h.Tick(At(8), false, 0));
        Assert.Equal(WatchResult.NeverStarted, h.Tick(At(8.5), false, 0));
    }

    [Fact]
    public void A_freeze_is_counted_once_then_frozen_for_good_after_15_seconds()
    {
        var h = new PlaybackHealth();
        h.Start(T0, true);
        h.Tick(At(1), false, 1000);
        Assert.Equal(WatchResult.None, h.Tick(At(3.5), false, 1000));
        Assert.Equal(WatchResult.Freeze, h.Tick(At(4.5), false, 1000));
        Assert.Equal(WatchResult.None, h.Tick(At(6), false, 1000));     // same episode: not counted again
        Assert.Equal(WatchResult.Frozen, h.Tick(At(16.5), false, 1000));
        Assert.Equal(WatchResult.Progress, h.Tick(At(17), false, 2000));
        Assert.Equal(WatchResult.Freeze, h.Tick(At(21), false, 2000));  // a new episode is counted again
    }

    [Fact]
    public void A_paused_radio_is_never_frozen()
    {
        var h = new PlaybackHealth();
        h.Start(T0, true);
        h.Tick(At(1), false, 1000);
        for (int s = 2; s < 60; s++) Assert.Equal(WatchResult.None, h.Tick(At(s), true, 1000));
        Assert.Equal(WatchResult.None, h.Tick(At(60.5), false, 1000));
    }
}

public class NumberEntryTests
{
    static readonly List<Channel> Tv = [TestSetup.Tv("tf1", 1), TestSetup.Tv("bfm", 13), TestSetup.Tv("cnews", 14), TestSetup.Tv("t18", 18), TestSetup.Tv("france2", 2)];

    [Fact]
    public void One_digit_may_become_a_longer_number_so_telly_waits()
    {
        var m = NumberEntry.Match(Tv, "1");
        Assert.Equal("tf1", m.Exact?.Id);
        Assert.Equal([13, 14, 18], m.Longer.Select(c => c.Number));
        Assert.Equal(NumberEntry.LongWait, m.Wait);
    }

    [Fact]
    public void A_complete_number_opens_quickly()
    {
        var m = NumberEntry.Match(Tv, "13");
        Assert.Equal("bfm", m.Exact?.Id);
        Assert.Empty(m.Longer);
        Assert.Equal(NumberEntry.QuickWait, m.Wait);
        Assert.Equal("bfm", NumberEntry.Resolve(Tv, "13")?.Id);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("")]
    [InlineData("-1")]
    public void Unknown_numbers_open_nothing(string digits)
    {
        Assert.Null(NumberEntry.Match(Tv, digits).Exact);
        Assert.Null(NumberEntry.Resolve(Tv, digits));
    }

    [Fact]
    public void Any_sequence_of_channels_is_accepted()
    {
        Assert.Equal("france2", NumberEntry.Match(Tv.Where(c => c.Number < 10), "2").Exact?.Id);
        Assert.Throws<ArgumentNullException>(() => NumberEntry.Match(null!, "1"));
    }
}
