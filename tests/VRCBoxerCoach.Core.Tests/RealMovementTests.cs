using VRCBoxerCoach.Core.Body;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Sessions;

namespace VRCBoxerCoach.Core.Tests;

/// <summary>
/// Clips of the owner's parity session, Part 3 (D45, tests/fixtures/README.md): shadowboxing with walking rests,
/// then waving, sitting down and standing still. Trackers on the left foot (1), right foot (2) and hips (7).
/// </summary>
public sealed class RealMovementTests
{
    private const long Second = 1_000_000;

    private static string Folder(string clip) => Path.Combine(AppContext.BaseDirectory, "fixtures", clip);

    private static async Task<SessionInfo> Load(string clip) =>
        await SessionFile.LoadAsync(Path.Combine(Folder(clip), SessionFile.FileName));

    private static List<RecordedFrame> Frames(string clip)
    {
        using FileStream stream = File.OpenRead(Path.Combine(Folder(clip), PoseFile.FileName));
        return [.. PoseFile.Read(stream)];
    }

    [Fact]
    public async Task Shadowboxing_gives_a_round_for_each_stretch_of_boxing()
    {
        List<Round> rounds = RoundDetection.RunFolder(Folder("part3-boxing"), await Load("part3-boxing"));

        // The first round, the walking rest, and the second round up to where the clip ends.
        Assert.Equal(2, rounds.Count);
        Assert.All(rounds, r => Assert.Equal(RoundSource.Movement, r.Source));
        Assert.InRange(rounds[0].StartMicroseconds, 3 * Second, 7 * Second);
        Assert.InRange(rounds[0].EndMicroseconds, 39 * Second, 43 * Second);
        Assert.InRange(rounds[1].StartMicroseconds, 70 * Second, 74 * Second);
        Assert.InRange(rounds[1].EndMicroseconds, 120 * Second, 124 * Second);
    }

    [Fact]
    public async Task Waving_sitting_and_standing_are_not_boxing()
    {
        SessionInfo session = await Load("part3-not-boxing");

        Assert.Empty(RoundDetection.RunFolder(Folder("part3-not-boxing"), session));
        Assert.Null(Replay(session, Frames("part3-not-boxing")));
    }

    [Fact]
    public async Task The_live_check_starts_recording_a_few_seconds_into_boxing()
    {
        // In the clip, boxing starts at about 5 s.
        double? started = Replay(await Load("part3-boxing"), Frames("part3-boxing"));

        Assert.NotNull(started);
        Assert.InRange(started.Value, 10, 20);
    }

    [Theory]
    [InlineData("part3-boxing")]
    [InlineData("part3-not-boxing")]
    public async Task The_trackers_are_the_feet_and_hips(string clip)
    {
        BodySetup setup = Assert.Single(Calibration.RunFolder(Folder(clip), await Load(clip)));

        Assert.NotNull(setup.StandingMicroseconds);
        Assert.Equal(BodyPart.LeftFoot, setup.Trackers[1]);
        Assert.Equal(BodyPart.RightFoot, setup.Trackers[2]);
        Assert.Equal(BodyPart.Hips, setup.Trackers[7]);
    }

    [Fact]
    public async Task While_boxing_the_hands_are_up_in_front_and_the_left_foot_leads()
    {
        SessionInfo session = await Load("part3-boxing");
        List<RecordedFrame> frames = Frames("part3-boxing");
        var model = new BodyModel(session.Devices, Calibration.Find(session, frames));

        var poses = frames.Where(f => f.Info.TimeMicroseconds is >= 5 * Second and <= 40 * Second).Select(model.Pose).ToList();
        float Median(BodyPoint point, Func<PointPose, float> axis) =>
            poses.Where(p => p[point] is not null).Select(p => axis(p[point]!.Value)).Order().ElementAt(poses.Count / 2);

        // Body frame: +X right, +Y up, −Z forward, from the hips tracker.
        Assert.InRange(Median(BodyPoint.LeftHand, p => p.Position.Z), -0.6f, -0.1f);
        Assert.InRange(Median(BodyPoint.RightHand, p => p.Position.Z), -0.6f, -0.1f);
        Assert.InRange(Median(BodyPoint.LeftHand, p => p.Position.Y), 0.3f, 0.8f);
        Assert.InRange(Median(BodyPoint.Head, p => p.Position.Y), 0.5f, 0.9f);
        Assert.True(Median(BodyPoint.LeftFoot, p => p.Position.Z) < Median(BodyPoint.RightFoot, p => p.Position.Z) - 0.2f);
        Assert.True(Median(BodyPoint.LeftHand, p => p.Position.X) < Median(BodyPoint.RightHand, p => p.Position.X));
    }

    /// <summary>Runs the live boxing check over the clip as the app would: 10 times a second. Returns when it first holds, in seconds.</summary>
    private static double? Replay(SessionInfo session, List<RecordedFrame> frames)
    {
        var activity = new BoxingActivity();
        List<long> moves = RoundDetection.FastMoves(session.Devices, frames, out _);
        long nextSample = 0;
        foreach (RecordedFrame frame in frames)
        {
            long time = frame.Info.TimeMicroseconds;
            if (time < nextSample) continue;
            nextSample = (time / RoundDetection.SampleMicroseconds + 1) * RoundDetection.SampleMicroseconds;
            bool fastMoveNow = moves.BinarySearch(time) >= 0;
            activity.Add(time / 1e6, fastMoveNow ? BoxingActivity.FastHandSpeed : 0);
            if (activity.IsBoxing) return time / 1e6;
        }
        return null;
    }
}
