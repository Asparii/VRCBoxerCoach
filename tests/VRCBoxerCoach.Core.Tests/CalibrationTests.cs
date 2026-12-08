using System.Numerics;
using VRCBoxerCoach.Core.Body;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

public sealed class CalibrationTests
{
    private const long Second = 1_000_000;
    private static readonly Vector3 Head = new(0, 1.65f, 0);

    private static SessionEvent Osc(double seconds, string name, string value) => new((long)(seconds * Second), name, value);

    private static Quaternion Turned(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);

    [Fact]
    public void A_calibration_is_TrackingType_going_from_2_to_full_body_without_an_avatar_change()
    {
        SessionEvent[] events =
        [
            Osc(0, VRChatOscState.TrackingType, "6"),
            Osc(30, VRChatOscState.TrackingType, "2"),
            Osc(30, VRChatOscState.TrackingType, "6"),  // calibrated
            Osc(60, VRChatOscState.AvatarChange, "avtr_00000000-0000-0000-0000-000000000001"),
            Osc(60, VRChatOscState.TrackingType, "2"),
            Osc(61, VRChatOscState.TrackingType, "6"),  // a new avatar, not a calibration
            Osc(90, VRChatOscState.TrackingType, "2"),
            Osc(90, VRChatOscState.TrackingType, "4"),  // calibrated with fewer trackers
            Osc(120, VRChatOscState.TrackingType, "3"), // not full-body tracking
        ];

        Assert.Equal([0, 30 * Second, 90 * Second], Calibration.CalibrationTimes(events));
    }

    [Fact]
    public void Trackers_get_their_body_part_from_height_and_side()
    {
        Vector3[] trackers =
        [
            new(-0.12f, 0.10f, 0), new(0.12f, 0.10f, 0),    // feet
            new(-0.12f, 0.50f, 0), new(0.12f, 0.50f, 0),    // knees
            new(0.05f, 0.95f, 0.05f),                       // hips, a little off the middle
            new(0, 1.30f, -0.1f),                           // chest
            new(-0.30f, 1.10f, 0), new(0.30f, 1.10f, 0),    // elbows
        ];

        Assert.Equal(
            [BodyPart.LeftFoot, BodyPart.RightFoot, BodyPart.LeftKnee, BodyPart.RightKnee, BodyPart.Hips, BodyPart.Chest,
             BodyPart.LeftElbow, BodyPart.RightElbow],
            Calibration.Assign(Head, 0, trackers));
    }

    [Fact]
    public void Left_and_right_follow_the_way_the_headset_faces()
    {
        // Facing 90° to the left (along −X), the right-hand side is −Z.
        Vector3[] trackers = [new(0, 0.1f, -0.12f), new(0, 0.1f, 0.12f)];

        Assert.Equal([BodyPart.RightFoot, BodyPart.LeftFoot], Calibration.Assign(Head, MathF.PI / 2, trackers));
    }

    [Fact]
    public void Two_trackers_on_one_body_part_leave_the_worse_fit_unknown()
    {
        // Hips height runs from 42% to 70% of the headset's: 0.61 is nearer the middle than 0.48.
        Vector3[] trackers = [new(0, 1.00f, 0), new(0, 0.80f, 0.05f)];

        Assert.Equal([BodyPart.Hips, BodyPart.Unknown], Calibration.Assign(Head, 0, trackers));
    }

    [Fact]
    public void A_tracker_above_the_headset_or_below_the_floor_is_unknown()
    {
        Assert.Equal([BodyPart.Unknown, BodyPart.Unknown], Calibration.Assign(Head, 0, [new(0, 1.7f, 0), new(0, -0.1f, 0)]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(-120)]
    public void Yaw_is_the_turn_about_the_vertical(float degrees)
    {
        Quaternion tilted = Turned(degrees) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.3f);

        Assert.Equal(degrees * MathF.PI / 180, Calibration.Yaw(tilted), 0.0001f);
    }

    [Fact]
    public void Find_reads_the_body_parts_while_the_user_stands_still()
    {
        SessionInfo session = Session();
        // Moving for 2 s, then standing still. The hips tracker faces 30° to the right of the headset.
        List<RecordedFrame> frames = Frames(4, time => time < 2 * Second ? 1f : 0.01f, hipsTurn: -30);

        BodySetup setup = Assert.Single(Calibration.Find(session, frames));

        Assert.InRange(setup.StandingMicroseconds!.Value, 2 * Second, 3 * Second);
        Assert.Equal(BodyPart.LeftFoot, setup.Trackers[1]);
        Assert.Equal(BodyPart.RightFoot, setup.Trackers[2]);
        Assert.Equal(BodyPart.Hips, setup.Trackers[7]);
        Assert.Equal(30 * MathF.PI / 180, setup.HipsYawOffset, 0.001f);
        Assert.Equal("Hips, left foot, right foot.", Calibration.Describe([setup]));
    }

    [Fact]
    public void Without_a_still_moment_the_body_parts_are_unknown()
    {
        BodySetup setup = Assert.Single(Calibration.Find(Session(), Frames(4, _ => 1f, hipsTurn: 0)));

        Assert.Null(setup.StandingMicroseconds);
        Assert.All(setup.Trackers.Values, part => Assert.Equal(BodyPart.Unknown, part));
        Assert.Equal("Not worked out, because you didn't stand still for a second.", Calibration.Describe([setup]));
    }

    [Fact]
    public void Without_trackers_there_is_nothing_to_say()
    {
        SessionInfo session = Session();
        session.Devices.RemoveAll(d => d.Kind == DeviceKind.Tracker);

        BodySetup setup = Assert.Single(Calibration.Find(session, Frames(4, _ => 0f, hipsTurn: 0)));

        Assert.Empty(setup.Trackers);
        Assert.Null(Calibration.Describe([setup]));
    }

    [Fact]
    public void Describe_says_when_a_calibration_changed_the_body_parts()
    {
        var first = new Dictionary<int, BodyPart> { [1] = BodyPart.LeftFoot, [2] = BodyPart.RightFoot };
        var second = new Dictionary<int, BodyPart> { [1] = BodyPart.LeftFoot, [2] = BodyPart.Unknown };
        BodySetup[] setups = [new(0, 0, first, 0), new(60 * Second, 62 * Second, first, 0), new(238 * Second, 240 * Second, second, 0)];

        Assert.Equal("Left foot, right foot; after the calibration at 3:58, left foot, 1 not worked out.", Calibration.Describe(setups));
    }

    internal static SessionInfo Session() => new()
    {
        Devices =
        [
            new(0, DeviceKind.Headset, Hand.None, "Headset", "lighthouse"),
            new(4, DeviceKind.Controller, Hand.Left, "Left", "lighthouse"),
            new(3, DeviceKind.Controller, Hand.Right, "Right", "lighthouse"),
            new(1, DeviceKind.Tracker, Hand.None, "Tracker", "lighthouse"),
            new(2, DeviceKind.Tracker, Hand.None, "Tracker", "lighthouse"),
            new(7, DeviceKind.Tracker, Hand.None, "Tracker", "lighthouse"),
        ],
    };

    /// <summary>
    /// 90 frames a second of a user facing −Z: headset at 1.65 m, feet trackers (1, 2), hips tracker (7) turned
    /// <paramref name="hipsTurn"/> degrees, everything moving at <paramref name="speed"/>.
    /// </summary>
    internal static List<RecordedFrame> Frames(double seconds, Func<long, float> speed, float hipsTurn)
    {
        var frames = new List<RecordedFrame>();
        for (int i = 0; i < seconds * 90; i++)
        {
            long time = i * Second / 90;
            var velocity = new Vector3(speed(time), 0, 0);
            RecordedPose Pose(int device, Vector3 position, Quaternion rotation) =>
                new(device, new DevicePose(position, rotation, velocity, default, 200, true, true));
            frames.Add(new RecordedFrame(new FrameInfo(time, (ulong)i, 0, 0b1001_1111), [
                Pose(0, Head, Quaternion.Identity),
                Pose(1, new Vector3(-0.12f, 0.1f, 0), Quaternion.Identity),
                Pose(2, new Vector3(0.12f, 0.1f, 0), Quaternion.Identity),
                Pose(3, new Vector3(0.2f, 1.2f, -0.3f), Quaternion.Identity),
                Pose(4, new Vector3(-0.2f, 1.2f, -0.3f), Quaternion.Identity),
                Pose(7, new Vector3(0.1f, 0.95f, 0), Turned(hipsTurn)),
            ]));
        }
        return frames;
    }
}
