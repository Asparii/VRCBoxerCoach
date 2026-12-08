using System.Numerics;
using VRCBoxerCoach.Core.Body;
using VRCBoxerCoach.Core.Recording;

namespace VRCBoxerCoach.Core.Tests;

public sealed class BodyModelTests
{
    private static readonly Dictionary<int, BodyPart> Parts = new()
    {
        [1] = BodyPart.LeftFoot, [2] = BodyPart.RightFoot, [7] = BodyPart.Hips,
    };

    private static Quaternion Turned(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);

    private static RecordedFrame Frame(params (int Device, Vector3 Position, Quaternion Rotation)[] poses) =>
        new(new FrameInfo(0, 0, 0, 0), [.. poses.Select(p => new RecordedPose(p.Device,
            new DevicePose(p.Position, p.Rotation, new Vector3(0, 0, -2), default, 200, true, true)))]);

    [Fact]
    public void The_body_frame_sits_on_the_hips_tracker_and_faces_where_the_body_faces()
    {
        // The hips tracker is turned 30° to the right of the body (offset +30°), and the body turned 90° left.
        var setup = new BodySetup(0, 0, Parts, 30 * MathF.PI / 180);
        var model = new BodyModel(CalibrationTests.Session().Devices, [setup]);
        var hips = new Vector3(1, 1, 1);

        BodyPose pose = model.Pose(Frame(
            (7, hips, Turned(60)),
            (0, hips + new Vector3(0, 0.7f, 0), Turned(90)),
            (4, hips + new Vector3(-0.4f, 0.5f, 0.1f), Turned(90)), // left hand: 40 cm in front (facing −X), 10 cm to the left (+Z)
            (1, hips + new Vector3(0, -0.9f, 0.12f), Quaternion.Identity)));

        Assert.Equal(hips, pose.Origin);
        Assert.Equal(MathF.PI / 2, pose.Yaw, 0.0001f);
        AssertNear(new Vector3(0, 0.7f, 0), pose[BodyPoint.Head]!.Value.Position);
        AssertNear(new Vector3(-0.1f, 0.5f, -0.4f), pose[BodyPoint.LeftHand]!.Value.Position);
        AssertNear(new Vector3(-0.12f, -0.9f, 0), pose[BodyPoint.LeftFoot]!.Value.Position);
        Assert.Equal(0, Calibration.Yaw(pose[BodyPoint.Head]!.Value.Rotation), 0.0001f);
        AssertNear(new Vector3(0, 0, -2), Vector3.Transform(pose[BodyPoint.Head]!.Value.Velocity, Turned(90)));
        Assert.Null(pose[BodyPoint.RightHand]);
        Assert.Null(pose[BodyPoint.Chest]);
    }

    [Fact]
    public void Without_a_hips_tracker_the_body_frame_is_on_the_floor_under_the_headset()
    {
        var setup = new BodySetup(0, 0, new Dictionary<int, BodyPart> { [1] = BodyPart.Unknown }, 0);
        var model = new BodyModel(CalibrationTests.Session().Devices, [setup]);

        BodyPose pose = model.Pose(Frame((0, new Vector3(2, 1.6f, 3), Turned(-45)), (1, new Vector3(2, 0.1f, 3), Quaternion.Identity)));

        Assert.Equal(new Vector3(2, 0, 3), pose.Origin);
        Assert.Equal(-MathF.PI / 4, pose.Yaw, 0.0001f);
        AssertNear(new Vector3(0, 1.6f, 0), pose[BodyPoint.Head]!.Value.Position);
        Assert.Null(pose[BodyPoint.LeftFoot]); // a tracker whose body part isn't known isn't placed
    }

    [Fact]
    public void Each_frame_uses_the_calibration_before_it()
    {
        var before = new BodySetup(0, 0, new Dictionary<int, BodyPart> { [1] = BodyPart.LeftFoot }, 0);
        var after = new BodySetup(10_000_000, 10_000_000, new Dictionary<int, BodyPart> { [1] = BodyPart.LeftKnee }, 0);
        var model = new BodyModel(CalibrationTests.Session().Devices, [before, after]);
        RecordedFrame frame = Frame((0, new Vector3(0, 1.6f, 0), Quaternion.Identity), (1, new Vector3(0, 0.5f, 0), Quaternion.Identity));

        Assert.NotNull(model.Pose(frame with { Info = frame.Info with { TimeMicroseconds = 5_000_000 } })[BodyPoint.LeftFoot]);
        Assert.NotNull(model.Pose(frame with { Info = frame.Info with { TimeMicroseconds = 15_000_000 } })[BodyPoint.LeftKnee]);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 0.0001f, $"Expected {expected}, got {actual}.");
}
