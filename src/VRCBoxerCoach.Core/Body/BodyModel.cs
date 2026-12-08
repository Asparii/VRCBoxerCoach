using System.Numerics;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Core.Body;

/// <summary>The points the body model has: the headset, the controllers and each tracker with its body part (D44).</summary>
public enum BodyPoint { Head, LeftHand, RightHand, Hips, Chest, LeftFoot, RightFoot, LeftKnee, RightKnee, LeftElbow, RightElbow }

/// <summary>A point's pose in the body frame: metres, right-handed, +X to the body's right, +Y up, −Z forward.</summary>
public readonly record struct PointPose(Vector3 Position, Quaternion Rotation, Vector3 Velocity);

/// <summary>The body in one frame (DESIGN.md §10.1 step 3).</summary>
/// <param name="Origin">The body frame's origin in SteamVR's standing space: the hips tracker, or the floor under the headset.</param>
/// <param name="Yaw">Which way the body faces, as <see cref="Calibration.Yaw"/> gives it.</param>
public sealed class BodyPose(long timeMicroseconds, Vector3 origin, float yaw, PointPose?[] points)
{
    public long TimeMicroseconds { get; } = timeMicroseconds;
    public Vector3 Origin { get; } = origin;
    public float Yaw { get; } = yaw;

    /// <summary>Null when the point isn't tracked in this frame, or no tracker is on that body part.</summary>
    public PointPose? this[BodyPoint point] => points[(int)point];
}

/// <summary>
/// The body model (DESIGN.md §8, D44): only the tracked points, in the body frame. The body frame's origin is the
/// hips tracker, or the floor under the headset without one; it faces where the body faces (the hips tracker,
/// lined up with the headset while standing, or else the headset); and up is vertical. VRChat's estimated joints
/// aren't modelled. Positions are real-world: the avatar's scale isn't applied.
/// </summary>
public sealed class BodyModel(IReadOnlyList<TrackedDevice> devices, IReadOnlyList<BodySetup> setups)
{
    private static readonly int PointCount = Enum.GetValues<BodyPoint>().Length;

    public BodyPose Pose(RecordedFrame frame)
    {
        long time = frame.Info.TimeMicroseconds;
        BodySetup? setup = setups.LastOrDefault(s => s.FromMicroseconds <= time) ?? setups.FirstOrDefault();

        var world = new DevicePose?[PointCount];
        foreach (RecordedPose recorded in frame.Poses)
        {
            if (!recorded.Pose.IsValid || PointOf(recorded.DeviceIndex, setup) is not { } point) continue;
            world[(int)point] = recorded.Pose;
        }

        Vector3 origin;
        float yaw;
        if (world[(int)BodyPoint.Hips] is { } hips)
        {
            origin = hips.Position;
            yaw = Calibration.WrapAngle(Calibration.Yaw(hips.Rotation) + (setup?.HipsYawOffset ?? 0));
        }
        else if (world[(int)BodyPoint.Head] is { } head)
        {
            origin = head.Position with { Y = 0 };
            yaw = Calibration.Yaw(head.Rotation);
        }
        else
        {
            return new BodyPose(time, default, 0, new PointPose?[PointCount]);
        }

        Quaternion toBody = Quaternion.Inverse(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
        var points = new PointPose?[PointCount];
        for (int i = 0; i < PointCount; i++)
        {
            if (world[i] is not { } pose) continue;
            points[i] = new PointPose(
                Vector3.Transform(pose.Position - origin, toBody),
                Quaternion.Normalize(toBody * pose.Rotation),
                Vector3.Transform(pose.Velocity, toBody));
        }
        return new BodyPose(time, origin, yaw, points);
    }

    private BodyPoint? PointOf(int deviceIndex, BodySetup? setup)
    {
        TrackedDevice? device = devices.FirstOrDefault(d => d.Index == deviceIndex);
        return device?.Kind switch
        {
            DeviceKind.Headset => BodyPoint.Head,
            DeviceKind.Controller => device.Hand switch
            {
                Hand.Left => BodyPoint.LeftHand,
                Hand.Right => BodyPoint.RightHand,
                _ => null,
            },
            DeviceKind.Tracker when setup is not null && setup.Trackers.TryGetValue(deviceIndex, out BodyPart part) => part switch
            {
                BodyPart.Hips => BodyPoint.Hips,
                BodyPart.Chest => BodyPoint.Chest,
                BodyPart.LeftFoot => BodyPoint.LeftFoot,
                BodyPart.RightFoot => BodyPoint.RightFoot,
                BodyPart.LeftKnee => BodyPoint.LeftKnee,
                BodyPart.RightKnee => BodyPoint.RightKnee,
                BodyPart.LeftElbow => BodyPoint.LeftElbow,
                BodyPart.RightElbow => BodyPoint.RightElbow,
                _ => null,
            },
            _ => null,
        };
    }
}
