using System.Numerics;

namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// One device's pose in one frame, in SteamVR's standing space: metres, right-handed, −Z forward.
/// </summary>
/// <param name="TrackingResult">SteamVR's tracking result code, for example 200 = running OK.</param>
public readonly record struct DevicePose(
    Vector3 Position,
    Quaternion Rotation,
    Vector3 Velocity,
    Vector3 AngularVelocity,
    short TrackingResult,
    bool IsValid,
    bool IsConnected);

/// <summary>When a frame was captured and which devices it contains.</summary>
/// <param name="TimeMicroseconds">Time since the recording started.</param>
/// <param name="VsyncFrame">SteamVR's display frame counter.</param>
/// <param name="DeviceMask">Bit n is set when device n's pose is in the frame.</param>
public readonly record struct FrameInfo(long TimeMicroseconds, ulong VsyncFrame, float SecondsSinceVsync, ulong DeviceMask);

/// <summary>A frame read back from a recording.</summary>
public sealed record RecordedFrame(FrameInfo Info, IReadOnlyList<RecordedPose> Poses);

public readonly record struct RecordedPose(int DeviceIndex, DevicePose Pose);
