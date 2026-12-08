using System.Numerics;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Sessions;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

public sealed class RoundDetectionTests
{
    private const long Second = 1_000_000;

    // The world's state for a USA-mode match with 1-minute rounds (DESIGN.md Appendix A): ring started, both corners ready.
    private const int Ready = 1 | 8 | 1024 | 16 | 32;
    private const int Fighting = Ready | 64;
    private const int Resting = Fighting | 256;
    private const int Finished = Fighting | 128;

    private static readonly TrackedDevice[] Devices =
    [
        new(0, DeviceKind.Headset, Hand.None, "Headset", "lighthouse"),
        new(1, DeviceKind.Controller, Hand.Left, "Left", "lighthouse"),
        new(2, DeviceKind.Controller, Hand.Right, "Right", "lighthouse"),
    ];

    private static SessionEvent At(double seconds, string name, string value) => new((long)(seconds * Second), name, value);

    private static SessionEvent State(double seconds, int state) => At(seconds, BoxingWorldReader.RingStateName, state.ToString());

    private static SessionEvent MatchEnd(double seconds) => At(seconds, BoxingWorldReader.MatchEndName, BoxingWorldReader.Result);

    /// <summary>Fast moves once a second from <paramref name="from"/> to <paramref name="to"/>, in microseconds.</summary>
    private static IEnumerable<long> EverySecond(int from, int to) => Enumerable.Range(from, to - from + 1).Select(s => s * Second);

    private static (long Start, long End) Period(double start, double end) => ((long)(start * Second), (long)(end * Second));

    private static Round Movement(double start, double end) => new((long)(start * Second), (long)(end * Second), RoundSource.Movement);

    private static Round World(double start, double end) => new((long)(start * Second), (long)(end * Second), RoundSource.World);

    [Fact]
    public void A_stretch_of_steady_punching_is_one_work_period()
    {
        Assert.Equal([Period(10, 70)], RoundDetection.WorkPeriods([.. EverySecond(10, 70)]));
    }

    [Fact]
    public void A_rest_splits_the_work_periods()
    {
        long[] moves = [.. EverySecond(10, 70), .. EverySecond(100, 160)];

        Assert.Equal([Period(10, 70), Period(100, 160)], RoundDetection.WorkPeriods(moves));
    }

    [Fact]
    public void A_short_pause_inside_a_round_does_not_split_it()
    {
        long[] moves = [.. EverySecond(10, 40), .. EverySecond(48, 70)];

        Assert.Equal([Period(10, 70)], RoundDetection.WorkPeriods(moves));
    }

    [Fact]
    public void Too_few_or_too_spread_out_moves_are_not_work()
    {
        Assert.Empty(RoundDetection.WorkPeriods([.. EverySecond(10, 18)]));
        Assert.Empty(RoundDetection.WorkPeriods([.. Enumerable.Range(0, 30).Select(i => i * 5 * Second / 2)]));
    }

    [Fact]
    public void Fast_moves_come_from_the_controllers_sampled_10_times_a_second()
    {
        // 90 frames a second for 3 s.
        var frames = new List<RecordedFrame>();
        for (int frame = 0; frame < 270; frame++)
        {
            long time = frame * Second / 90;
            float left = time is >= 500_000 and < 800_000 ? 5 : 1;     // one fast swing: 0.5–0.8 s
            float right = time is >= 1_550_000 and < 1_580_000 ? 5 : 1; // between two samples
            float head = 6;                                             // the headset doesn't count
            frames.Add(Frame(time, (0, head, true), (1, left, true), (2, right, true)));
        }
        frames.Add(Frame(3_000_000, (1, 9, false))); // an invalid pose doesn't count

        List<long> moves = RoundDetection.FastMoves(Devices, frames, out long last);

        long move = Assert.Single(moves);
        Assert.InRange(move, 500_000, 600_000);
        Assert.Equal(3_000_000, last);
    }

    [Fact]
    public void The_world_gives_each_round_of_a_match_the_user_does_not_own()
    {
        SessionEvent[] events =
        [
            At(0, BoxingWorldReader.RingName, "1 blue"),
            At(0, BoxingWorldReader.RingOwnerName, "false"),
            State(10, Ready),
            State(20, Fighting),
            State(80, Resting),
            State(111, Fighting),
            State(171, Finished),
            MatchEnd(171),
        ];

        Assert.Equal([World(20, 80), World(111, 171)], RoundDetection.WorldRounds(events, 300 * Second));
    }

    [Fact]
    public void A_recording_that_starts_or_ends_during_a_round_keeps_that_round()
    {
        // The values when recording starts are saved at time 0, in any order.
        SessionEvent[] events =
        [
            State(0, Fighting),
            At(0, BoxingWorldReader.RingName, "1 blue"),
            State(40, Resting),
            State(70, Fighting),
        ];

        Assert.Equal([World(0, 40), World(70, 100)], RoundDetection.WorldRounds(events, 100 * Second));
    }

    [Fact]
    public void Leaving_the_corner_or_a_reset_ends_the_round()
    {
        SessionEvent[] events =
        [
            At(0, BoxingWorldReader.RingName, "1 blue"),
            State(10, Fighting),
            At(30, BoxingWorldReader.RingName, ""),
            At(40, BoxingWorldReader.RingName, "1 blue"),
            State(50, Ready),
            State(60, Fighting),
            At(70, BoxingWorldReader.MatchEndName, BoxingWorldReader.Reset),
            State(71, Ready),
        ];

        Assert.Equal([World(10, 30), World(60, 70)], RoundDetection.WorldRounds(events, 100 * Second));
    }

    [Fact]
    public void Moving_to_another_corner_ends_the_round()
    {
        SessionEvent[] events =
        [
            At(0, BoxingWorldReader.RingName, "1 blue"),
            State(10, Fighting),
            At(30, BoxingWorldReader.RingName, "2 red"),
            State(30, Fighting),
        ];

        Assert.Equal([World(10, 30), World(30, 50)], RoundDetection.WorldRounds(events, 50 * Second));
    }

    [Fact]
    public void Without_world_lines_the_rounds_come_from_movement()
    {
        List<Round> rounds = RoundDetection.Combine([Period(10, 70), Period(100, 160)], [], 200 * Second);

        Assert.Equal([Movement(10, 70), Movement(100, 160)], rounds);
    }

    [Fact]
    public void Movement_shorter_than_10_seconds_is_not_a_round()
    {
        List<Round> rounds = RoundDetection.Combine([Period(10, 19), Period(100, 160)], [], 200 * Second);

        Assert.Equal([Movement(100, 160)], rounds);
    }

    [Fact]
    public void A_ring_owners_last_round_ends_at_the_match_end_line()
    {
        // They stopped punching 3 s before the end.
        SessionEvent[] events = [At(0, BoxingWorldReader.RingOwnerName, "true"), MatchEnd(163)];

        List<Round> rounds = RoundDetection.Combine([Period(10, 70), Period(100, 160)], events, 300 * Second);

        Assert.Equal([Movement(10, 70), Movement(100, 163)], rounds);
    }

    [Fact]
    public void A_ring_owners_round_going_on_at_the_match_end_is_cut_there()
    {
        SessionEvent[] events = [MatchEnd(150)];

        List<Round> rounds = RoundDetection.Combine([Period(100, 175)], events, 300 * Second);

        Assert.Equal([Movement(100, 150), Movement(150, 175)], rounds);
    }

    [Fact]
    public void A_match_reset_during_a_rest_does_not_stretch_the_last_round()
    {
        SessionEvent[] events = [At(185, BoxingWorldReader.MatchEndName, BoxingWorldReader.Reset)];

        List<Round> rounds = RoundDetection.Combine([Period(100, 160)], events, 300 * Second);

        Assert.Equal([Movement(100, 160)], rounds);
    }

    [Fact]
    public void The_worlds_rounds_win_over_movement_during_its_match()
    {
        SessionEvent[] events =
        [
            At(0, BoxingWorldReader.RingName, "1 blue"),
            State(20, Fighting),
            State(80, Resting),
            State(111, Fighting),
            State(171, Finished),
            MatchEnd(171),
        ];
        (long, long)[] periods =
        [
            Period(0, 15),    // warming up before the match: kept
            Period(16, 85),   // the first round, as movement saw it: the world's wins, the 4 s before it is dropped
            Period(90, 100),  // shadow-boxing in the rest: dropped
            Period(113, 175), // the second round
            Period(200, 260), // after the match: kept
        ];

        List<Round> rounds = RoundDetection.Combine(periods, events, 300 * Second);

        Assert.Equal([Movement(0, 15), World(20, 80), World(111, 171), Movement(200, 260)], rounds);
    }

    [Fact]
    public void Matches_with_and_without_world_lines_in_one_recording()
    {
        SessionEvent[] events =
        [
            At(0, BoxingWorldReader.RingName, "1 blue"),
            At(0, BoxingWorldReader.RingOwnerName, "true"),
            MatchEnd(100),                                   // as the ring's owner: no state lines
            At(150, BoxingWorldReader.RingOwnerName, "false"), // someone else took the ring over
            State(200, Fighting),
            State(260, Finished),
            MatchEnd(260),
        ];

        List<Round> rounds = RoundDetection.Combine([Period(30, 95), Period(205, 258)], events, 300 * Second);

        Assert.Equal([Movement(30, 100), World(200, 260)], rounds);
    }

    [Fact]
    public void Find_reads_the_movement_from_the_poses()
    {
        var session = new SessionInfo
        {
            StartedAt = new DateTimeOffset(2026, 12, 9, 20, 0, 0, TimeSpan.FromHours(10)),
            Devices = [.. Devices],
        };
        session.EndedAt = session.StartedAt.AddSeconds(90);

        // A punch every second from 10 s to 60 s, each 0.2 s long.
        var frames = new List<RecordedFrame>();
        for (int frame = 0; frame < 90 * 90; frame++)
        {
            long time = frame * Second / 90;
            bool punching = time >= 10 * Second && time <= 60 * Second + 200_000 && time % Second < 200_000;
            frames.Add(Frame(time, (0, 0.5f, true), (1, punching ? 6 : 0.5f, true), (2, 0.5f, true)));
        }

        Round round = Assert.Single(RoundDetection.Find(session, frames));

        Assert.Equal(RoundSource.Movement, round.Source);
        Assert.InRange(round.StartMicroseconds, 10 * Second, 10 * Second + 100_000);
        Assert.InRange(round.EndMicroseconds, 60 * Second, 60 * Second + 100_000);
    }

    [Fact]
    public void Describe_lists_the_rounds_with_clock_times()
    {
        var startedAt = new DateTimeOffset(2026, 12, 8, 23, 34, 0, TimeSpan.FromHours(10));

        string text = RoundDetection.Describe([World(34, 94), Movement(125.4, 185)], startedAt);

        Assert.Equal(
            "2 rounds in the last recording:\n" +
            "1. 23:34:34–23:35:34 (1:00), from the world\n" +
            "2. 23:36:05–23:37:05 (1:00), from your movement",
            text);
        Assert.Equal("No rounds found in the last recording.", RoundDetection.Describe([], startedAt));
        Assert.StartsWith("1 round in the last recording:", RoundDetection.Describe([World(0, 60)], startedAt));
    }

    private static RecordedFrame Frame(long time, params (int Device, float Speed, bool Valid)[] poses)
    {
        ulong mask = 0;
        var recorded = new List<RecordedPose>();
        foreach ((int device, float speed, bool valid) in poses)
        {
            mask |= 1UL << device;
            var pose = new DevicePose(Vector3.Zero, Quaternion.Identity, new Vector3(speed, 0, 0), default, 200, valid, true);
            recorded.Add(new RecordedPose(device, pose));
        }
        return new RecordedFrame(new FrameInfo(time, (ulong)time, 0, mask), recorded);
    }
}
