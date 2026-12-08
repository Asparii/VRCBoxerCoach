using System.Globalization;
using System.Numerics;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Body;

/// <summary>The body parts the app tells trackers apart by (DESIGN.md §8). VRChat pins a tracker to the bone nearest it.</summary>
public enum BodyPart { Unknown, Hips, Chest, LeftFoot, RightFoot, LeftKnee, RightKnee, LeftElbow, RightElbow }

/// <summary>One calibration: which tracker is which body part, until the next calibration.</summary>
/// <param name="FromMicroseconds">When it starts: the recording's start, or a calibration in the recording.</param>
/// <param name="StandingMicroseconds">The moment the user stood still that the body parts come from, or null if there wasn't one.</param>
/// <param name="Trackers">Each tracker's body part, by SteamVR device number.</param>
/// <param name="HipsYawOffset">Added to the hips tracker's facing to give the body's, in radians: they faced the same way while standing.</param>
public sealed record BodySetup(long FromMicroseconds, long? StandingMicroseconds, IReadOnlyDictionary<int, BodyPart> Trackers, float HipsYawOffset);

/// <summary>
/// Works out which tracker is which body part from the recording itself (DESIGN.md §8, D40): from where they sit
/// while the user stands still and upright, by their height under the headset and how far left or right of it.
/// It's worked out again after each calibration inside the recording.
/// </summary>
public static class Calibration
{
    public const long SampleMicroseconds = 100_000;

    /// <summary>Standing still means the headset and every tracker slower than this for <see cref="StillMicroseconds"/>.</summary>
    public const float StillSpeed = 0.15f;

    public const long StillMicroseconds = 1_000_000;

    /// <summary>
    /// The user stands still in VRChat's calibration pose just before calibrating, so the search for a calibration
    /// inside the recording starts this long before it. Trackers stay where they are when VRChat calibrates.
    /// </summary>
    public const long BeforeCalibrationMicroseconds = 5_000_000;

    /// <summary>Upright means the headset at least this share of its usual standing height (the 95th percentile).</summary>
    public const float Upright = 0.9f;

    /// <summary>Further left or right of the headset than this, a tracker between hip and head height is an elbow.</summary>
    public const float ElbowSideways = 0.2f;

    // Tracker height ÷ headset height while standing. An adult's eyes are at about 94% of their height,
    // the hips about 53%, the chest about 72%, the knees about 28% and the ankles about 5%.
    private const float FootBelow = 0.2f;
    private const float KneeBelow = 0.42f;
    private const float HipsBelow = 0.7f;
    private const float ChestBelow = 0.92f;

    /// <summary>The recording's start, and each calibration in it: OSC <c>TrackingType</c> going from 2 to 4, 5 or 6 without an avatar change (U1).</summary>
    public static List<long> CalibrationTimes(IReadOnlyList<SessionEvent> events)
    {
        const long sameMoment = 2_000_000;
        var avatarChanges = events.Where(e => e.Name == VRChatOscState.AvatarChange).Select(e => e.TimeMicroseconds).ToList();

        var times = new List<long> { 0 };
        string? last = null;
        foreach (SessionEvent e in events.Where(e => e.Name == VRChatOscState.TrackingType).OrderBy(e => e.TimeMicroseconds))
        {
            bool calibrated = last == "2" && e.Value is "4" or "5" or "6";
            last = e.Value;
            if (!calibrated || e.TimeMicroseconds <= 0) continue;
            if (avatarChanges.Any(change => Math.Abs(change - e.TimeMicroseconds) <= sameMoment)) continue;
            if (e.TimeMicroseconds > times[^1]) times.Add(e.TimeMicroseconds);
        }
        return times;
    }

    public static List<BodySetup> RunFolder(string folder, SessionInfo session)
    {
        using FileStream poses = File.OpenRead(Path.Combine(folder, PoseFile.FileName));
        return Find(session, PoseFile.Read(poses));
    }

    public static List<BodySetup> Find(SessionInfo session, IEnumerable<RecordedFrame> frames)
    {
        List<long> starts = CalibrationTimes(session.Events);
        int headset = session.Devices.FirstOrDefault(d => d.Kind == DeviceKind.Headset)?.Index ?? -1;
        int[] trackers = [.. session.Devices.Where(d => d.Kind == DeviceKind.Tracker).Select(d => d.Index).Order()];
        if (headset < 0 || trackers.Length == 0)
        {
            return [.. starts.Select(start => new BodySetup(start, null, new Dictionary<int, BodyPart>(), 0))];
        }

        List<Sample> samples = SampleFrames(frames, headset, trackers);
        float standingHeight = Percentile95(samples.Where(s => s.HeadValid).Select(s => s.Head.Y));

        var setups = new List<BodySetup>();
        for (int i = 0; i < starts.Count; i++)
        {
            long from = starts[i];
            long to = i + 1 < starts.Count ? starts[i + 1] : long.MaxValue;
            setups.Add(SetUp(from, to, samples, trackers, standingHeight));
        }
        return setups;
    }

    /// <summary>Each tracker's body part, from where it sits while the user stands (D40). Floor is at height 0.</summary>
    /// <param name="headYaw">Which way the headset faces, as <see cref="Yaw"/> gives it.</param>
    public static BodyPart[] Assign(Vector3 head, float headYaw, IReadOnlyList<Vector3> trackers)
    {
        var right = new Vector3(MathF.Cos(headYaw), 0, -MathF.Sin(headYaw));
        var parts = new BodyPart[trackers.Count];
        var fit = new float[trackers.Count]; // how far from the middle of its band: the closer one wins a clash
        for (int i = 0; i < trackers.Count; i++)
        {
            float height = head.Y > 0 ? trackers[i].Y / head.Y : float.NaN;
            float sideways = Vector3.Dot(trackers[i] - head, right);
            bool left = sideways < 0;
            (parts[i], fit[i]) = height switch
            {
                < 0 or float.NaN => (BodyPart.Unknown, 0f),
                < FootBelow => (left ? BodyPart.LeftFoot : BodyPart.RightFoot, MathF.Abs(height - FootBelow / 2)),
                < KneeBelow => (left ? BodyPart.LeftKnee : BodyPart.RightKnee, MathF.Abs(height - (FootBelow + KneeBelow) / 2)),
                < ChestBelow when MathF.Abs(sideways) >= ElbowSideways =>
                    (left ? BodyPart.LeftElbow : BodyPart.RightElbow, MathF.Abs(height - (KneeBelow + ChestBelow) / 2)),
                < HipsBelow => (BodyPart.Hips, MathF.Abs(height - (KneeBelow + HipsBelow) / 2)),
                < ChestBelow => (BodyPart.Chest, MathF.Abs(height - (HipsBelow + ChestBelow) / 2)),
                _ => (BodyPart.Unknown, 0f),
            };
        }

        // Two trackers can't be the same body part: the one nearer the middle of the band keeps it.
        for (int i = 0; i < parts.Length; i++)
        {
            for (int j = 0; j < parts.Length; j++)
            {
                if (i == j || parts[i] == BodyPart.Unknown || parts[i] != parts[j]) continue;
                if (fit[j] < fit[i] || fit[j] == fit[i] && j < i) parts[i] = BodyPart.Unknown;
            }
        }
        return parts;
    }

    /// <summary>
    /// Which way a pose faces, in radians about the vertical: 0 is SteamVR's forward (−Z), and it grows turning left.
    /// </summary>
    public static float Yaw(Quaternion rotation)
    {
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        return MathF.Atan2(-forward.X, -forward.Z);
    }

    /// <summary>For the Status tab's Trackers line, for example "Hips, left foot, right foot." Null without trackers.</summary>
    public static string? Describe(IReadOnlyList<BodySetup> setups)
    {
        if (setups.All(s => s.Trackers.Count == 0)) return null;

        var text = new List<string>();
        string? previous = null;
        foreach (BodySetup setup in setups)
        {
            string parts = DescribeParts(setup);
            if (parts == previous) continue;
            text.Add(previous is null ? parts : $"after the calibration at {Clock(setup.FromMicroseconds)}, {parts}");
            previous = parts;
        }
        string joined = string.Join("; ", text);
        return char.ToUpperInvariant(joined[0]) + joined[1..] + ".";
    }

    private static string DescribeParts(BodySetup setup)
    {
        if (setup.StandingMicroseconds is null) return "not worked out, because you didn't stand still for a second";

        var known = setup.Trackers.Values.Where(p => p != BodyPart.Unknown).Order().Select(Name).ToList();
        int unknown = setup.Trackers.Values.Count(p => p == BodyPart.Unknown);
        if (unknown > 0) known.Add(unknown == 1 ? "1 not worked out" : $"{unknown} not worked out");
        return known.Count == 0 ? "none" : string.Join(", ", known);
    }

    public static string Name(BodyPart part) => part switch
    {
        BodyPart.Hips => "hips",
        BodyPart.Chest => "chest",
        BodyPart.LeftFoot => "left foot",
        BodyPart.RightFoot => "right foot",
        BodyPart.LeftKnee => "left knee",
        BodyPart.RightKnee => "right knee",
        BodyPart.LeftElbow => "left elbow",
        BodyPart.RightElbow => "right elbow",
        _ => "not worked out",
    };

    private static string Clock(long microseconds)
    {
        var time = TimeSpan.FromMicroseconds(microseconds);
        return string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalMinutes}:{time.Seconds:00}");
    }

    private sealed class Sample(long time, Vector3 head, Quaternion headRotation, bool headValid, Vector3[] trackers,
                                Quaternion[] trackerRotations, bool still)
    {
        public long Time { get; } = time;
        public Vector3 Head { get; } = head;
        public Quaternion HeadRotation { get; } = headRotation;
        public bool HeadValid { get; } = headValid;
        public Vector3[] Trackers { get; } = trackers;
        public Quaternion[] TrackerRotations { get; } = trackerRotations;

        /// <summary>The headset and every tracker are tracked and slower than <see cref="StillSpeed"/>.</summary>
        public bool Still { get; } = still;
    }

    private static List<Sample> SampleFrames(IEnumerable<RecordedFrame> frames, int headset, int[] trackers)
    {
        var samples = new List<Sample>();
        long nextSample = long.MinValue;
        foreach (RecordedFrame frame in frames)
        {
            long time = frame.Info.TimeMicroseconds;
            if (time < nextSample) continue;
            nextSample = (time / SampleMicroseconds + 1) * SampleMicroseconds;

            DevicePose? head = null;
            var positions = new Vector3[trackers.Length];
            var rotations = new Quaternion[trackers.Length];
            bool still = true;
            var seen = new bool[trackers.Length];
            foreach (RecordedPose recorded in frame.Poses)
            {
                DevicePose pose = recorded.Pose;
                if (recorded.DeviceIndex == headset)
                {
                    head = pose;
                    continue;
                }
                int t = Array.IndexOf(trackers, recorded.DeviceIndex);
                if (t < 0) continue;
                seen[t] = pose.IsValid;
                positions[t] = pose.Position;
                rotations[t] = pose.Rotation;
                still &= pose.IsValid && pose.Velocity.Length() < StillSpeed;
            }
            bool headValid = head is { IsValid: true };
            still &= headValid && head!.Value.Velocity.Length() < StillSpeed && seen.All(s => s);
            samples.Add(new Sample(time, head?.Position ?? default, head?.Rotation ?? Quaternion.Identity, headValid,
                                   positions, rotations, still));
        }
        return samples;
    }

    private static BodySetup SetUp(long from, long to, List<Sample> samples, int[] trackers, float standingHeight)
    {
        long searchFrom = from - (from > 0 ? BeforeCalibrationMicroseconds : 0);
        List<Sample> standing = [.. samples.Where(s => s.Time >= searchFrom && s.Time < to && s.Still && s.Head.Y >= Upright * standingHeight)];

        // The first second the user stood still and upright; its middle sample gives the body parts.
        int needed = (int)(StillMicroseconds / SampleMicroseconds);
        Sample? middle = null;
        for (int i = needed - 1; i < standing.Count && middle is null; i++)
        {
            if (standing[i].Time - standing[i - needed + 1].Time <= (needed - 1) * SampleMicroseconds + SampleMicroseconds / 2)
                middle = standing[i - needed / 2];
        }
        if (middle is null) return new BodySetup(from, null, trackers.ToDictionary(t => t, _ => BodyPart.Unknown), 0);

        BodyPart[] parts = Assign(middle.Head, Yaw(middle.HeadRotation), middle.Trackers);
        var byDevice = new Dictionary<int, BodyPart>();
        float hipsOffset = 0;
        for (int t = 0; t < trackers.Length; t++)
        {
            byDevice[trackers[t]] = parts[t];
            if (parts[t] != BodyPart.Hips) continue;

            // The headset can look aside at any one moment, so the hips tracker is lined up with where it faces
            // on average while the user stands still.
            int hips = t;
            hipsOffset = MeanAngle(standing.Select(s => Yaw(s.HeadRotation) - Yaw(s.TrackerRotations[hips])));
        }
        return new BodySetup(from, middle.Time, byDevice, hipsOffset);
    }

    private static float MeanAngle(IEnumerable<float> radians)
    {
        double sin = 0, cos = 0;
        foreach (float angle in radians)
        {
            sin += Math.Sin(angle);
            cos += Math.Cos(angle);
        }
        return (float)Math.Atan2(sin, cos);
    }

    private static float Percentile95(IEnumerable<float> values)
    {
        float[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? 0 : sorted[(int)(0.95 * (sorted.Length - 1))];
    }

    internal static float WrapAngle(float radians)
    {
        while (radians > MathF.PI) radians -= 2 * MathF.PI;
        while (radians < -MathF.PI) radians += 2 * MathF.PI;
        return radians;
    }
}
