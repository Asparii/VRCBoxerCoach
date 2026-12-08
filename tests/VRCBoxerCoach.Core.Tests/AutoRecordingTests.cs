using VRCBoxerCoach.Core.Sessions;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

public sealed class AutoRecordingTests
{
    private const string BoxingWorld = VRChatLogReader.BoxingWorldId;
    private const string OtherWorld = "wrld_00000000-0000-0000-0000-000000000001";
    private const double Timeout = AutoRecording.IdleTimeoutSeconds;

    /// <summary>The user boxing in the boxing world, with the default settings, not recording.</summary>
    private static AutoRecordingInput Boxing(double now) =>
        new(Enabled: true, RecordInAnyWorld: false, VRChatRunning: true, WorldId: BoxingWorld,
            IsRecording: false, IsBoxing: true, LastBoxingSeconds: now, NowSeconds: now);

    /// <summary>Not boxing since <paramref name="lastBoxing"/>.</summary>
    private static AutoRecordingInput Idle(double now, double? lastBoxing) =>
        Boxing(now) with { IsBoxing = false, LastBoxingSeconds = lastBoxing };

    private static AutoRecording RecordingByItself(double startedAt, string world = BoxingWorld)
    {
        var auto = new AutoRecording();
        auto.Started(automatic: true, world, startedAt);
        return auto;
    }

    [Fact]
    public void Starts_when_the_user_boxes_in_the_boxing_world()
    {
        Assert.Equal(AutoRecordingAction.Start, new AutoRecording().Decide(Boxing(100)));
    }

    [Fact]
    public void Does_not_start_without_boxing()
    {
        Assert.Equal(AutoRecordingAction.None, new AutoRecording().Decide(Idle(100, null)));
    }

    [Fact]
    public void Does_not_start_when_the_setting_is_off()
    {
        Assert.Equal(AutoRecordingAction.None, new AutoRecording().Decide(Boxing(100) with { Enabled = false }));
    }

    [Fact]
    public void Does_not_start_when_VRChat_is_not_running_in_VR()
    {
        Assert.Equal(AutoRecordingAction.None, new AutoRecording().Decide(Boxing(100) with { VRChatRunning = false }));
    }

    [Fact]
    public void Does_not_start_while_already_recording()
    {
        var auto = new AutoRecording();
        auto.Started(automatic: false, BoxingWorld, 50);

        Assert.Equal(AutoRecordingAction.None, auto.Decide(Boxing(100) with { IsRecording = true }));
    }

    [Theory]
    [InlineData(OtherWorld, false, AutoRecordingAction.None)]
    [InlineData(OtherWorld, true, AutoRecordingAction.Start)]
    [InlineData(null, true, AutoRecordingAction.None)]
    public void Other_worlds_need_the_any_world_setting(string? world, bool anyWorld, AutoRecordingAction expected)
    {
        var input = Boxing(100) with { WorldId = world, RecordInAnyWorld = anyWorld };

        Assert.Equal(expected, new AutoRecording().Decide(input));
    }

    [Fact]
    public void Keeps_recording_while_the_user_boxes_now_and_then()
    {
        AutoRecording auto = RecordingByItself(100);

        var input = Idle(100 + Timeout + 60, lastBoxing: 100 + 70) with { IsRecording = true };

        Assert.Equal(AutoRecordingAction.None, auto.Decide(input));
        Assert.Null(auto.StopReason);
    }

    [Fact]
    public void Stops_after_3_minutes_without_boxing()
    {
        AutoRecording auto = RecordingByItself(100);

        Assert.Equal(AutoRecordingAction.None, auto.Decide(Idle(200 + Timeout - 1, 200) with { IsRecording = true }));
        Assert.Equal(AutoRecordingAction.Stop, auto.Decide(Idle(200 + Timeout, 200) with { IsRecording = true }));
        Assert.Equal("No boxing for 3 minutes.", auto.StopReason);
    }

    [Fact]
    public void Counts_the_idle_time_from_the_start_if_boxing_was_never_seen()
    {
        AutoRecording auto = RecordingByItself(100);

        Assert.Equal(AutoRecordingAction.Stop, auto.Decide(Idle(100 + Timeout, null) with { IsRecording = true }));
    }

    [Fact]
    public void Stops_when_the_user_leaves_the_world()
    {
        AutoRecording auto = RecordingByItself(100);

        Assert.Equal(AutoRecordingAction.Stop, auto.Decide(Boxing(110) with { IsRecording = true, WorldId = null }));
        Assert.Equal("You left the world.", auto.StopReason);
    }

    [Fact]
    public void Stops_when_the_user_goes_to_another_world_even_with_the_any_world_setting()
    {
        AutoRecording auto = RecordingByItself(100, OtherWorld);

        var input = Boxing(110) with { IsRecording = true, RecordInAnyWorld = true, WorldId = BoxingWorld };

        Assert.Equal(AutoRecordingAction.Stop, auto.Decide(input));
        Assert.Equal("You left the world.", auto.StopReason);
    }

    [Fact]
    public void Stops_when_VRChat_closes()
    {
        AutoRecording auto = RecordingByItself(100);

        Assert.Equal(AutoRecordingAction.Stop, auto.Decide(Boxing(110) with { IsRecording = true, VRChatRunning = false }));
        Assert.Equal("VRChat closed.", auto.StopReason);
    }

    [Fact]
    public void Leaves_a_recording_started_with_the_Start_button_alone()
    {
        var auto = new AutoRecording();
        auto.Started(automatic: false, BoxingWorld, 100);

        var input = Idle(100 + Timeout * 2, null) with { IsRecording = true, WorldId = OtherWorld, VRChatRunning = false };

        Assert.Equal(AutoRecordingAction.None, auto.Decide(input));
        Assert.False(auto.IsAutomatic);
    }

    [Fact]
    public void After_Stop_waits_while_the_user_keeps_boxing()
    {
        AutoRecording auto = RecordingByItself(100);
        auto.Stopped(pause: true, BoxingWorld, 200);

        Assert.True(auto.IsPaused);
        Assert.False(auto.IsAutomatic);
        // Still boxing well after the timeout: the timeout counts from the last boxing.
        Assert.Equal(AutoRecordingAction.None, auto.Decide(Boxing(200 + Timeout + 10)));
        Assert.True(auto.IsPaused);
    }

    [Fact]
    public void After_Stop_starts_again_once_the_user_has_been_idle_for_3_minutes()
    {
        AutoRecording auto = RecordingByItself(100);
        auto.Stopped(pause: true, BoxingWorld, 200);

        Assert.Equal(AutoRecordingAction.None, auto.Decide(Idle(200 + 30 + Timeout - 1, lastBoxing: 230)));
        Assert.True(auto.IsPaused);

        Assert.Equal(AutoRecordingAction.None, auto.Decide(Idle(200 + 30 + Timeout, lastBoxing: 230)));
        Assert.False(auto.IsPaused);

        Assert.Equal(AutoRecordingAction.Start, auto.Decide(Boxing(600)));
    }

    [Fact]
    public void After_Stop_the_idle_time_counts_from_the_Stop_if_boxing_was_before_it()
    {
        var auto = new AutoRecording();
        auto.Started(automatic: false, BoxingWorld, 100);
        auto.Stopped(pause: true, BoxingWorld, 200);

        Assert.Equal(AutoRecordingAction.None, auto.Decide(Idle(200 + Timeout - 1, lastBoxing: 150)));
        Assert.True(auto.IsPaused);
        Assert.Equal(AutoRecordingAction.None, auto.Decide(Idle(200 + Timeout, lastBoxing: 150)));
        Assert.False(auto.IsPaused);
    }

    [Fact]
    public void After_Stop_starts_again_in_another_world()
    {
        AutoRecording auto = RecordingByItself(100, OtherWorld);
        auto.Stopped(pause: true, OtherWorld, 200);

        Assert.Equal(AutoRecordingAction.Start, auto.Decide(Boxing(210)));
        Assert.False(auto.IsPaused);
    }

    [Fact]
    public void Stopping_by_itself_does_not_pause()
    {
        AutoRecording auto = RecordingByItself(100);
        auto.Stopped(pause: false, BoxingWorld, 200);

        Assert.False(auto.IsPaused);
        Assert.False(auto.IsAutomatic);
        Assert.Equal(AutoRecordingAction.Start, auto.Decide(Boxing(210)));
    }

    [Fact]
    public void Starting_clears_the_pause()
    {
        var auto = new AutoRecording();
        auto.Stopped(pause: true, BoxingWorld, 100);
        auto.Started(automatic: false, BoxingWorld, 110);

        Assert.False(auto.IsPaused);
    }

    [Fact]
    public void Watches_the_controllers_only_while_it_could_start_or_stop_a_recording()
    {
        var auto = new AutoRecording();
        AutoRecordingInput waiting = Idle(100, null);

        Assert.True(auto.ShouldWatch(waiting));
        Assert.False(auto.ShouldWatch(waiting with { Enabled = false }));
        Assert.False(auto.ShouldWatch(waiting with { VRChatRunning = false }));
        Assert.False(auto.ShouldWatch(waiting with { WorldId = OtherWorld }));
        Assert.True(auto.ShouldWatch(waiting with { WorldId = OtherWorld, RecordInAnyWorld = true }));

        auto.Started(automatic: false, BoxingWorld, 100);
        Assert.False(auto.ShouldWatch(waiting with { IsRecording = true }));

        auto.Started(automatic: true, BoxingWorld, 100);
        Assert.True(auto.ShouldWatch(waiting with { IsRecording = true, Enabled = false, WorldId = null }));
    }
}
