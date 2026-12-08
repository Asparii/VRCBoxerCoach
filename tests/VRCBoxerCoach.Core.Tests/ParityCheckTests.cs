using System.Globalization;
using System.Numerics;
using VRCBoxerCoach.Core.Parity;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

/// <summary>
/// A made-up session: the app's SteamVR poses and the parity world's lines for the same 40 seconds,
/// made with a known scale, latency, hand offset and tracker. The check must find them again.
/// </summary>
public class ParityCheckTests
{
    private const double Seconds = 40;
    private const double CalibratedAt = 20;          // TrackingType dips here, and the scale changes
    private const double BlipAt = 30;                // for one second the scale is 0.7% off, as fast moves can make it
    private const double Lag = 0.04;                 // VRChat shows each SteamVR pose 40 ms later
    private const double VRChatClockAtStart = 1000.1234;

    private static readonly DateTimeOffset Start = new(2026, 12, 8, 13, 0, 0, 250, TimeSpan.FromHours(10));
    private static readonly Vector3 HandTrackingOffset = new(0, -0.015f, -0.1f);
    private static readonly Quaternion HandTrackingTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2);
    private static readonly Vector3 HandBoneOffset = new(0.03f, 0.04f, -0.16f);
    private static readonly Quaternion HandBoneTurn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.6f, -0.3f, -0.75f)), 2.6f);
    private static readonly Vector3 HipOffset = new(-0.06f, -0.08f, -0.14f);
    private static readonly Quaternion HipTurn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, -0.4f, 0.9f)), 1.27f);
    private static readonly Vector3 PlayAreaPosition = new(5, 0.5f, -3);
    private static readonly Quaternion PlayAreaTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);

    private static readonly ParityResult Result = ParityCheck.Analyse(Session(), Frames(), Lines());

    [Fact]
    public void Finds_the_latency_and_lines_up_the_clocks()
    {
        Assert.Null(Result.Problem);
        Assert.InRange(Result.LagMs!.Value, 39, 41);
        Assert.InRange(Result.ClockSpreadMs, -1, 2);
        Assert.InRange(Result.FramesPerSecond, 89, 91);
        Assert.Equal(0, Result.Gaps);
        Assert.Equal([ParityPoint.UpperChest], Result.MissingPoints);
    }

    [Fact]
    public void Splits_at_the_calibration_and_measures_each_scale()
    {
        Assert.Equal(2, Result.Setups.Count);
        Assert.InRange(Result.Setups[0].Scale, 0.899, 0.901);
        Assert.InRange(Result.Setups[1].Scale, 0.799, 0.801);
        // The seconds around the calibration are left out: from 2 s before it to 3 s after it ends.
        Assert.InRange(Result.Setups[0].EndSeconds, 17, CalibratedAt - 2);
        Assert.InRange(Result.Setups[1].StartSeconds, CalibratedAt + 0.2 + 3, 24.1);
        Assert.Equal(1.6, Result.Setups[0].AvatarEyeHeight);
        Assert.InRange(Result.Setups[1].HeadErrorMedianMm, 0, 1);
    }

    [Fact]
    public void A_one_second_blip_in_the_scale_does_not_split_a_setup()
    {
        Assert.Equal(2, Result.Setups.Count);
        Assert.InRange(Result.Setups[1].EndSeconds, Seconds - 1, Seconds);
    }

    [Fact]
    public void Measures_the_hand_offsets_in_the_controllers_axes()
    {
        foreach (ParitySetup setup in Result.Setups)
        {
            OffsetFit tracking = setup.Fits.Single(f => f.DeviceIndex == 1 && f.Point == ParityPoint.LeftHandTracking);
            OffsetFit bone = setup.Fits.Single(f => f.DeviceIndex == 2 && f.Point == ParityPoint.RightHand);

            AssertClose(HandTrackingOffset * 1000, tracking.PositionMm, 2);
            Assert.InRange(PoseMath.AngleDegrees(HandTrackingTurn, tracking.Rotation), 0, 0.5);
            AssertClose(HandBoneOffset * 1000, bone.PositionMm, 2);
            Assert.InRange(PoseMath.AngleDegrees(HandBoneTurn, bone.Rotation), 0, 0.5);
        }
    }

    [Fact]
    public void Finds_the_bone_the_tracker_is_pinned_to()
    {
        foreach (ParitySetup setup in Result.Setups)
        {
            OffsetFit tracker = setup.Fits.Single(f => f.DeviceIndex == 3);

            Assert.Equal(ParityPoint.Hips, tracker.Point);
            Assert.True(tracker.IsPinned);
            AssertClose(HipOffset * 1000, tracker.PositionMm, 2);
        }
    }

    [Fact]
    public void Finds_the_hands_up_marker()
    {
        double marker = Assert.Single(Result.Markers);
        Assert.InRange(marker, 9.99, 10.05);
    }

    [Fact]
    public void The_report_has_the_numbers()
    {
        string report = ParityReport.ToMarkdown(Result, Session());

        Assert.Contains("- Latency: 40 ms.", report);
        Assert.Contains("| 1 | 0:00–0:17 | — | 0.9000 | 1.600 m | 1.778 m |", report);
        Assert.Contains("with 0 pauses over 0.1 s", report);
        Assert.Contains("1 marker, at 0:10.", report);
        Assert.Contains("| Tracker 1 (Tracker) | hips (typically", report);
    }

    [Fact]
    public void Without_a_headset_it_says_why()
    {
        SessionInfo session = Session();
        session.Devices.RemoveAll(d => d.Kind == DeviceKind.Headset);

        ParityResult result = ParityCheck.Analyse(session, Frames(), Lines());

        Assert.NotNull(result.Problem);
        Assert.Contains("couldn't finish", ParityReport.ToMarkdown(result, session));
    }

    private static double ScaleAt(double time) =>
        time < CalibratedAt ? 0.9
        : time >= BlipAt && time < BlipAt + 1 ? 0.8 * 1.007
        : 0.8;

    private static SessionInfo Session() => new()
    {
        AppVersion = "test",
        StartedAt = Start,
        EndedAt = Start.AddSeconds(Seconds),
        Devices =
        [
            new TrackedDevice(0, DeviceKind.Headset, Hand.None, "Headset", "lighthouse"),
            new TrackedDevice(1, DeviceKind.Controller, Hand.Left, "Left", "lighthouse"),
            new TrackedDevice(2, DeviceKind.Controller, Hand.Right, "Right", "lighthouse"),
            new TrackedDevice(3, DeviceKind.Tracker, Hand.None, "Tracker", "lighthouse"),
        ],
        Events =
        [
            new SessionEvent(0, VRChatOscState.EyeHeight, "1.6"),
            new SessionEvent(0, VRChatOscState.TrackingType, "6"),
            new SessionEvent((long)(CalibratedAt * 1e6), VRChatOscState.TrackingType, "2"),
            new SessionEvent((long)((CalibratedAt + 0.2) * 1e6), VRChatOscState.TrackingType, "6"),
        ],
    };

    /// <summary>Headset, left controller, right controller and tracker, in SteamVR's coordinates.</summary>
    private static (Vector3 Position, Quaternion Rotation)[] SteamVRPoses(double time)
    {
        float t = (float)time;
        bool handsUp = t is >= 10 and < 13;
        return
        [
            (new Vector3(0.1f * MathF.Sin(t), 1.7f + 0.05f * MathF.Sin(2.3f * t), 0.2f * MathF.Cos(1.3f * t)),
                Quaternion.CreateFromYawPitchRoll(0.3f * MathF.Sin(0.5f * t), 0.1f * MathF.Sin(0.9f * t), 0)),
            (handsUp ? new Vector3(-0.05f, 2, -0.1f) : new Vector3(-0.2f + 0.1f * MathF.Sin(1.1f * t), 1.3f + 0.1f * MathF.Cos(0.8f * t), -0.3f),
                Quaternion.CreateFromYawPitchRoll(0.4f * MathF.Sin(0.7f * t), 0.5f * MathF.Cos(0.6f * t), 0.3f * MathF.Sin(t))),
            (handsUp ? new Vector3(0.05f, 2, -0.1f) : new Vector3(0.2f + 0.1f * MathF.Cos(0.9f * t), 1.3f + 0.1f * MathF.Sin(1.2f * t), -0.3f),
                Quaternion.CreateFromYawPitchRoll(-0.4f * MathF.Sin(0.8f * t), 0.5f * MathF.Sin(0.5f * t), -0.3f * MathF.Cos(t))),
            (new Vector3(0.05f * MathF.Sin(0.7f * t), 1, 0.03f * MathF.Cos(0.9f * t)),
                Quaternion.CreateFromYawPitchRoll(0.5f * MathF.Sin(0.4f * t), 0.2f * MathF.Sin(0.3f * t), 0)),
        ];
    }

    private static List<RecordedFrame> Frames()
    {
        var frames = new List<RecordedFrame>();
        for (int i = 0; i <= Seconds * 100; i++)
        {
            RecordedPose[] poses =
            [
                .. SteamVRPoses(i / 100.0).Select((p, device) =>
                    new RecordedPose(device, new DevicePose(p.Position, p.Rotation, default, default, 200, true, true))),
            ];
            frames.Add(new RecordedFrame(new FrameInfo(i * 10_000, (ulong)i, 0, 0b1111), poses));
        }
        return frames;
    }

    /// <summary>
    /// What the parity world logs at about 90 fps: the SteamVR poses from 40 ms earlier, scaled, in a moved and turned play area.
    /// The frames drift against the log's whole seconds, as real ones do, so the clock can be pinned down.
    /// </summary>
    private static List<ParityLine> Lines()
    {
        var lines = new List<ParityLine>();
        for (int frame = 0; 0.05 + frame / 89.7 < Seconds; frame++)
        {
            double time = 0.05 + frame / 89.7;
            float s = (float)ScaleAt(time);
            var steamVR = SteamVRPoses(time - Lag).Select(p => PoseMath.ToUnity(p.Position, p.Rotation)).ToArray();

            // Bones that follow nothing, then the ones that do.
            var local = new ParityPose[ParityLog.PointCount];
            for (int i = 0; i < local.Length; i++) local[i] = new ParityPose(new Vector3(0, 0.5f + i * 0.02f, 0) * s, Quaternion.Identity);
            local[(int)ParityPoint.HeadTracking] = new ParityPose(steamVR[0].Position * s, steamVR[0].Rotation);
            local[(int)ParityPoint.LeftHandTracking] = Attached(steamVR[1], HandTrackingOffset, HandTrackingTurn, s);
            local[(int)ParityPoint.RightHandTracking] = Attached(steamVR[2], HandTrackingOffset, HandTrackingTurn, s);
            local[(int)ParityPoint.LeftHand] = Attached(steamVR[1], HandBoneOffset, HandBoneTurn, s);
            local[(int)ParityPoint.RightHand] = Attached(steamVR[2], HandBoneOffset, HandBoneTurn, s);
            local[(int)ParityPoint.Hips] = Attached(steamVR[3], HipOffset, HipTurn, s);

            var numbers = new List<long> { 30000 + frame, (long)Math.Round((VRChatClockAtStart + time) * 1000) };
            for (int i = 0; i < local.Length; i++)
            {
                ParityPose world = i switch
                {
                    (int)ParityPoint.Origin => new ParityPose(PlayAreaPosition, PlayAreaTurn),
                    (int)ParityPoint.UpperChest => new ParityPose(Vector3.Zero, Quaternion.Identity), // the avatar has none
                    _ => new ParityPose(PlayAreaPosition + Vector3.Transform(local[i].Position, PlayAreaTurn), PlayAreaTurn * local[i].Rotation),
                };
                Vector3 p = world.Position * 1000;
                Quaternion q = world.Rotation * 10000;
                numbers.AddRange([(long)MathF.Round(p.X), (long)MathF.Round(p.Y), (long)MathF.Round(p.Z),
                    (long)MathF.Round(q.X), (long)MathF.Round(q.Y), (long)MathF.Round(q.Z), (long)MathF.Round(q.W)]);
            }

            // The log's clock has whole seconds only.
            DateTime wall = Start.AddSeconds(time).DateTime;
            string logTime = new DateTime(wall.Ticks - wall.Ticks % TimeSpan.TicksPerSecond).ToString("yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture);
            Assert.True(ParityLog.TryParse($"{logTime} Debug      -  [BFPARITY] v2 {string.Join(' ', numbers)}", out ParityLine? line));
            lines.Add(line!);
        }
        return lines;
    }

    private static ParityPose Attached((Vector3 Position, Quaternion Rotation) device, Vector3 offset, Quaternion turn, float scale) =>
        new((device.Position + Vector3.Transform(offset, device.Rotation)) * scale, device.Rotation * turn);

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, got {actual}.");
}
