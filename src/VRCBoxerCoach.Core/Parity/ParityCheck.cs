using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Parity;

/// <summary>
/// Compares a recording with what VRChat showed in the parity world (DESIGN.md §7.4).
/// It lines up the clocks, then measures the scale, the hand offsets, which bone each tracker
/// moves, and the latency. In VRChat's play area, its head is exactly the headset times the scale.
/// </summary>
public static class ParityCheck
{
    public const string ReportFileName = "parity-report.md";

    /// <summary>A tracker counts as pinned to a bone when their angle typically varies by less than this.</summary>
    public const double PinnedDegrees = 5;

    private const double BinSeconds = 1;
    private const int MinLinesPerBin = 10;
    private const float StandingHeight = 1.0f;  // metres; the scale is measured while the headset is higher
    private const double NewScale = 0.005;      // a scale change of 0.5%, for 2 seconds in a row, starts a new setup
    private const double MinSetupSeconds = 5;
    // Around a calibration or avatar change the avatar's hands can be up to 1 m off the controllers,
    // from about 2 s before VRChat's OSC event to 2 s after it, so those seconds are left out.
    private const double BeforeChangeSeconds = 2;
    private const double AfterChangeSeconds = 3;
    private const int MaxLagMilliseconds = 500;
    private const int RefineMilliseconds = 50;
    private const int MovementStep = 5;         // VRChat frames
    private const float ErrorCap = 0.1f;        // metres; frames where VRChat froze count no more than this
    private const int MinSamples = 50;
    private const int MaxSamples = 3000;        // per fit; plenty for a median
    private const double GapSeconds = 0.1;
    private const double MarkerSeconds = 2;
    private const float MarkerHandsApart = 0.3f;

    private static readonly ParityPoint[] Bones =
        [.. Enum.GetValues<ParityPoint>().Where(p => p >= ParityPoint.Hips)];

    /// <summary>
    /// Checks a session folder that has parity lines, and writes parity-report.md there.
    /// Returns the report's path, or null if the folder has no parity lines.
    /// </summary>
    public static string? RunFolder(string folder, SessionInfo session)
    {
        string linesPath = Path.Combine(folder, ParityLog.FileName);
        if (!File.Exists(linesPath)) return null;

        List<ParityLine> lines;
        using (StreamReader reader = File.OpenText(linesPath)) lines = ParityLog.Read(reader);
        if (lines.Count == 0) return null;

        ParityResult result;
        using (FileStream poses = File.OpenRead(Path.Combine(folder, PoseFile.FileName)))
            result = Analyse(session, PoseFile.Read(poses), lines);

        string path = Path.Combine(folder, ReportFileName);
        File.WriteAllText(path, ParityReport.ToMarkdown(result, session));
        return path;
    }

    public static ParityResult Analyse(SessionInfo session, IEnumerable<RecordedFrame> frames, IReadOnlyList<ParityLine> lines)
    {
        Dictionary<int, DeviceTrack> tracks = ReadTracks(session, frames);
        TrackedDevice? headset = session.Devices.FirstOrDefault(d => d.Kind == DeviceKind.Headset);
        if (headset is null || !tracks.TryGetValue(headset.Index, out DeviceTrack? hmd) || hmd.Count == 0)
            return new ParityResult { Problem = "The recording has no headset poses." };

        // VRChat's frame clock starts again if VRChat does, so only the longest run is checked.
        List<ParityLine> run = LongestRun(lines);
        if (run.Count == 0) return new ParityResult { Problem = "There are no parity lines." };
        VRChatFrames vr = new(run, session.StartedAt, hmd.Time(0), hmd.Time(hmd.Count - 1), out double clockSpread);
        if (vr.Count == 0) return new ParityResult { Problem = "None of the parity lines are from while the app was recording." };

        var result = new ParityResult
        {
            Lines = vr.Count,
            OtherLines = lines.Count - run.Count,
            FirstSeconds = vr.Times[0],
            LastSeconds = vr.Times[^1],
            FramesPerSecond = FramesPerSecond(vr),
            Gaps = CountGaps(vr),
            MissingPoints = [.. Bones.Where(p => Enumerable.Range(0, vr.Count).Count(i => vr.Line(i).Poses[(int)p].IsMissing) > vr.Count / 2)],
            ClockSpreadMs = clockSpread * 1000,
            Markers = FindMarkers(hmd, Controller(session, tracks, Hand.Left), Controller(session, tracks, Hand.Right)),
        };

        // A rough scale first (it hardly depends on timing), then the latency from movement,
        // then the scale again at that latency, and the latency from positions.
        int? roughLag = FindLag(vr, hmd, BinScales(vr, Ratios(vr, hmd, 0)), MovementStep, -MaxLagMilliseconds, MaxLagMilliseconds);
        int? lagMs = roughLag is { } rough
            ? FindLag(vr, hmd, BinScales(vr, Ratios(vr, hmd, rough / 1000.0)), 0, rough - RefineMilliseconds, rough + RefineMilliseconds)
            : null;
        if (lagMs is null)
            return result with { Problem = "The headset was never high enough, long enough, to measure the scale." };

        double lag = lagMs.Value / 1000.0;
        double[] ratios = Ratios(vr, hmd, lag);
        var setups = new List<ParitySetup>();
        Dictionary<string, string> avatarNames = [];
        foreach ((int first, int end) in FindSetups(vr, BinScales(vr, ratios), session.Events))
        {
            setups.Add(MeasureSetup(session, tracks, hmd, vr, ratios, first, end, lag, avatarNames));
        }

        return result with { LagMs = lagMs, Setups = setups };
    }

    private static Dictionary<int, DeviceTrack> ReadTracks(SessionInfo session, IEnumerable<RecordedFrame> frames)
    {
        var tracks = new Dictionary<int, DeviceTrack>();
        foreach (TrackedDevice device in session.Devices) tracks.TryAdd(device.Index, new DeviceTrack());

        foreach (RecordedFrame frame in frames)
        {
            double time = frame.Info.TimeMicroseconds / 1e6;
            foreach (RecordedPose pose in frame.Poses)
            {
                if (pose.Pose.IsValid && tracks.TryGetValue(pose.DeviceIndex, out DeviceTrack? track)) track.Add(time, pose.Pose);
            }
        }
        return tracks;
    }

    private static DeviceTrack? Controller(SessionInfo session, Dictionary<int, DeviceTrack> tracks, Hand hand) =>
        session.Devices.FirstOrDefault(d => d.Kind == DeviceKind.Controller && d.Hand == hand) is { } device
            ? tracks[device.Index]
            : null;

    private static List<ParityLine> LongestRun(IReadOnlyList<ParityLine> lines)
    {
        int bestStart = 0, bestLength = 0, start = 0;
        for (int i = 1; i <= lines.Count; i++)
        {
            if (i < lines.Count && lines[i].Milliseconds >= lines[i - 1].Milliseconds) continue;
            if (i - start > bestLength) (bestStart, bestLength) = (start, i - start);
            start = i;
        }
        return [.. lines.Skip(bestStart).Take(bestLength)];
    }

    private static double FramesPerSecond(VRChatFrames vr)
    {
        if (vr.Count < 2) return 0;
        double median = Median(Enumerable.Range(1, vr.Count - 1).Select(i => vr.Times[i] - vr.Times[i - 1]));
        return median > 0 ? 1 / median : 0;
    }

    private static int CountGaps(VRChatFrames vr) =>
        Enumerable.Range(1, Math.Max(0, vr.Count - 1)).Count(i => vr.Times[i] - vr.Times[i - 1] > GapSeconds);

    /// <summary>For each VRChat frame: its head's height over the headset's, or NaN if it can't be measured.</summary>
    private static double[] Ratios(VRChatFrames vr, DeviceTrack hmd, double lag)
    {
        var ratios = new double[vr.Count];
        for (int i = 0; i < vr.Count; i++)
        {
            ratios[i] = hmd.TryGet(vr.Times[i] - lag, out Vector3 headset, out _) && headset.Y > StandingHeight
                ? vr.Head[i].Y / headset.Y
                : double.NaN;
        }
        return ratios;
    }

    /// <summary>For each VRChat frame: the median ratio over its 1-second bin, or NaN if the bin has too few.</summary>
    private static double[] BinScales(VRChatFrames vr, double[] ratios)
    {
        var scales = new double[vr.Count];
        foreach ((int first, int end) in Bins(vr))
        {
            var measured = new List<double>();
            for (int i = first; i < end; i++)
            {
                if (!double.IsNaN(ratios[i])) measured.Add(ratios[i]);
            }
            Array.Fill(scales, measured.Count >= MinLinesPerBin ? Median(measured) : double.NaN, first, end - first);
        }
        return scales;
    }

    private static IEnumerable<(int First, int End)> Bins(VRChatFrames vr)
    {
        int first = 0;
        while (first < vr.Count)
        {
            double bin = Math.Floor(vr.Times[first] / BinSeconds);
            int end = first + 1;
            while (end < vr.Count && Math.Floor(vr.Times[end] / BinSeconds) == bin) end++;
            yield return (first, end);
            first = end;
        }
    }

    /// <summary>
    /// The latency in milliseconds: how much later VRChat shows a headset pose than the app records it.
    /// Found by moving VRChat's frames in time until its head best matches the headset times the scale.
    /// </summary>
    /// <param name="step">
    /// 0 compares positions. More compares movement over that many frames, which a small error in the scale
    /// doesn't affect, but VRChat's head isn't an exact delayed copy, so positions give the final answer.
    /// </param>
    private static int? FindLag(VRChatFrames vr, DeviceTrack hmd, double[] scales, int step, int fromMs, int toMs)
    {
        // Only frames that have headset poses at every lag tried, so each lag is judged on the same frames.
        double from = hmd.Time(0) + toMs / 1000.0;
        double to = hmd.Time(hmd.Count - 1) + fromMs / 1000.0;
        int[] used = [.. Enumerable.Range(step, Math.Max(0, vr.Count - step))
            .Where(i => !double.IsNaN(scales[i]) && vr.Times[i - step] > from && vr.Times[i] < to)];
        if (used.Length < MinSamples) return null;

        double Error(int lagMs)
        {
            double lag = lagMs / 1000.0, sum = 0;
            int count = 0;
            foreach (int i in used)
            {
                if (!hmd.TryGet(vr.Times[i] - lag, out Vector3 headset, out _)) continue;
                Vector3 head = vr.Head[i];
                if (step > 0)
                {
                    if (!hmd.TryGet(vr.Times[i - step] - lag, out Vector3 before, out _)) continue;
                    headset -= before;
                    head -= vr.Head[i - step];
                }
                sum += Math.Min(Vector3.Distance(head, (float)scales[i] * headset), ErrorCap);
                count++;
            }
            return count > 0 ? sum / count : double.MaxValue;
        }

        int best = 0;
        double bestError = double.MaxValue;
        for (int lag = fromMs; lag <= toMs; lag += 5) Try(lag);
        int coarse = best;
        for (int lag = coarse - 4; lag <= coarse + 4; lag++) Try(lag);
        return best;

        void Try(int lag)
        {
            double error = Error(lag);
            if (error < bestError) (best, bestError) = (lag, error);
        }
    }

    /// <summary>
    /// Splits the recording into setups: stretches with one scale and no avatar change or calibration.
    /// Returns ranges of VRChat frames.
    /// </summary>
    private static List<(int First, int End)> FindSetups(VRChatFrames vr, double[] scales, IEnumerable<SessionEvent> events)
    {
        double[] changes =
        [
            .. events
                .Where(e => e.TimeMicroseconds > 0 && e.Name is VRChatOscState.AvatarChange or VRChatOscState.EyeHeight or VRChatOscState.TrackingType)
                .Select(e => e.TimeMicroseconds / 1e6),
        ];

        var setups = new List<(int First, int End)>();
        var setupScales = new List<double>();
        int first = -1, end = -1;
        // A second whose scale is off the setup's. During fast moves one second can be 0.3% off each way,
        // so the setup only ends if the next measured second is off the same way too.
        (int First, int End, double Scale)? odd = null;
        foreach ((int binFirst, int binEnd) in Bins(vr))
        {
            double start = Math.Floor(vr.Times[binFirst] / BinSeconds) * BinSeconds;
            if (changes.Any(t => t - BeforeChangeSeconds < start + BinSeconds && t + AfterChangeSeconds > start))
            {
                Close();
                continue;
            }
            double scale = scales[binFirst];
            if (double.IsNaN(scale)) continue; // e.g. crouching: it doesn't end the setup

            double reference = first >= 0 ? Median(setupScales) : double.NaN;
            if (first >= 0 && Math.Abs(scale - reference) > reference * NewScale)
            {
                if (odd is not { } before)
                {
                    odd = (binFirst, binEnd, scale);
                    continue;
                }
                if (Math.Sign(before.Scale - reference) == Math.Sign(scale - reference))
                {
                    // The scale changed: a new setup starts at the first odd second.
                    Close();
                    first = before.First;
                    setupScales.Add(before.Scale);
                }
            }
            odd = null;
            if (first < 0) first = binFirst;
            end = binEnd;
            setupScales.Add(scale);
        }
        Close();
        return setups;

        void Close()
        {
            if (first >= 0 && vr.Times[end - 1] - vr.Times[first] >= MinSetupSeconds) setups.Add((first, end));
            first = -1;
            odd = null;
            setupScales.Clear();
        }
    }

    private static ParitySetup MeasureSetup(
        SessionInfo session, Dictionary<int, DeviceTrack> tracks, DeviceTrack hmd, VRChatFrames vr,
        double[] ratios, int first, int end, double lag, Dictionary<string, string> avatarNames)
    {
        double scale = Median(Enumerable.Range(first, end - first).Select(i => ratios[i]).Where(r => !double.IsNaN(r)));

        var headErrors = new List<double>();
        for (int i = first; i < end; i++)
        {
            if (hmd.TryGet(vr.Times[i] - lag, out Vector3 headset, out _))
                headErrors.Add(Vector3.Distance(vr.Head[i] / (float)scale, headset) * 1000);
        }

        var fits = new List<OffsetFit>();
        foreach (TrackedDevice device in TrackedDevice.InDisplayOrder(session.Devices))
        {
            DeviceTrack track = tracks[device.Index];
            if (device.Kind == DeviceKind.Controller && device.Hand != Hand.None)
            {
                bool left = device.Hand == Hand.Left;
                ParityPoint[] points = left
                    ? [ParityPoint.LeftHandTracking, ParityPoint.LeftHand]
                    : [ParityPoint.RightHandTracking, ParityPoint.RightHand];
                foreach (ParityPoint point in points)
                {
                    if (FitOffset(vr, first, end, track, device.Index, point, scale, lag) is { } fit) fits.Add(fit);
                }
            }
            else if (device.Kind == DeviceKind.Tracker)
            {
                // The bone that turns with the tracker is the one VRChat pinned it to.
                List<OffsetFit> byTurn = [.. Bones
                    .Select(bone => FitOffset(vr, first, end, track, device.Index, bone, scale, lag))
                    .OfType<OffsetFit>()
                    .OrderBy(fit => fit.MedianDegrees)];
                if (byTurn.Count > 0) fits.Add(byTurn[0] with { NextBest = byTurn.Count > 1 ? byTurn[1] : null });
            }
        }

        double startSeconds = vr.Times[first];
        return new ParitySetup(
            startSeconds,
            vr.Times[end - 1],
            scale,
            LastEventBefore(session, VRChatOscState.EyeHeight, startSeconds) is { } eye
                && double.TryParse(eye, NumberStyles.Float, CultureInfo.InvariantCulture, out double eyeHeight)
                ? eyeHeight
                : null,
            LastEventBefore(session, VRChatOscState.AvatarChange, startSeconds) is { } avatar ? AvatarName(avatar, avatarNames) : null,
            headErrors.Count > 0 ? Median(headErrors) : double.NaN,
            headErrors.Count > 0 ? Percentile(headErrors, 0.95) : double.NaN,
            fits);
    }

    private static string? LastEventBefore(SessionInfo session, string name, double seconds) =>
        session.Events.LastOrDefault(e => e.Name == name && e.TimeMicroseconds / 1e6 <= seconds)?.Value;

    /// <summary>Avatars are called A, B, C… so the report doesn't hold their IDs.</summary>
    private static string AvatarName(string id, Dictionary<string, string> names)
    {
        if (!names.TryGetValue(id, out string? name))
        {
            name = ((char)('A' + names.Count % 26)).ToString();
            names[id] = name;
        }
        return name;
    }

    /// <summary>Where a VRChat point sits in a device's own axes, in real-world units, and how much that varies.</summary>
    private static OffsetFit? FitOffset(
        VRChatFrames vr, int first, int end, DeviceTrack device, int deviceIndex, ParityPoint point, double scale, double lag)
    {
        var positions = new List<Vector3>();
        var rotations = new List<Quaternion>();
        int step = Math.Max(1, (end - first) / MaxSamples);
        for (int i = first; i < end; i += step)
        {
            ParityPose pose = vr.Local(i, point);
            if (pose.IsMissing || !device.TryGet(vr.Times[i] - lag, out Vector3 position, out Quaternion rotation)) continue;

            Quaternion back = Quaternion.Inverse(rotation);
            positions.Add(Vector3.Transform(pose.Position / (float)scale - position, back));
            rotations.Add(Quaternion.Normalize(back * pose.Rotation));
        }
        if (positions.Count < MinSamples) return null;

        var offset = new Vector3(Median(positions.Select(p => p.X)), Median(positions.Select(p => p.Y)), Median(positions.Select(p => p.Z)));

        // q and −q are the same rotation, so put them all on one side before taking the median.
        Quaternion reference = rotations[0];
        for (int i = 0; i < rotations.Count; i++)
        {
            if (Quaternion.Dot(rotations[i], reference) < 0) rotations[i] = -rotations[i];
        }
        Quaternion turn = Quaternion.Normalize(new Quaternion(
            Median(rotations.Select(q => q.X)), Median(rotations.Select(q => q.Y)),
            Median(rotations.Select(q => q.Z)), Median(rotations.Select(q => q.W))));

        double[] angles = [.. rotations.Select(q => PoseMath.AngleDegrees(q, turn))];
        return new OffsetFit(
            deviceIndex,
            point,
            offset * 1000,
            turn,
            Percentile(positions.Select(p => (double)Vector3.Distance(p, offset) * 1000), 0.95),
            Percentile(angles, 0.95),
            Median(angles));
    }

    /// <summary>Times when both controllers were held up above the headset, close together (the hands-up marker).</summary>
    private static List<double> FindMarkers(DeviceTrack hmd, DeviceTrack? left, DeviceTrack? right)
    {
        var markers = new List<double>();
        if (left is null || right is null) return markers;

        double? upSince = null;
        for (int i = 0; i < hmd.Count; i++)
        {
            double time = hmd.Time(i);
            float head = hmd.Position(i).Y;
            bool up = left.TryGet(time, out Vector3 l, out _) && right.TryGet(time, out Vector3 r, out _)
                && l.Y > head && r.Y > head && Vector3.Distance(l, r) < MarkerHandsApart;

            if (!up)
            {
                upSince = null;
                continue;
            }
            upSince ??= time;
            if (time - upSince >= MarkerSeconds && (markers.Count == 0 || markers[^1] != upSince)) markers.Add(upSince.Value);
        }
        return markers;
    }

    private static float Median(IEnumerable<float> values) => (float)Median(values.Select(v => (double)v));

    private static double Median(IEnumerable<double> values) => Percentile(values, 0.5);

    private static double Percentile(IEnumerable<double> values, double fraction)
    {
        double[] sorted = [.. values.Order()];
        if (sorted.Length == 0) return double.NaN;
        double position = fraction * (sorted.Length - 1);
        int below = (int)Math.Floor(position);
        int above = Math.Min(below + 1, sorted.Length - 1);
        return sorted[below] + (sorted[above] - sorted[below]) * (position - below);
    }

    /// <summary>VRChat's frames on the recording's clock, with the head in the play area's coordinates.</summary>
    private sealed class VRChatFrames
    {
        private readonly List<ParityLine> _lines;

        /// <summary>Keeps the frames between <paramref name="from"/> and <paramref name="to"/> seconds into the recording.</summary>
        /// <param name="clockSpread">
        /// How well the log's clock pins down VRChat's frame clock, in seconds. Negative if they disagree.
        /// </param>
        public VRChatFrames(List<ParityLine> lines, DateTimeOffset recordingStart, double from, double to, out double clockSpread)
        {

            // The log's clock only has whole seconds, but each line was written within its second,
            // so every line narrows down when VRChat's frame clock started.
            double earliest = double.MinValue, latest = double.MaxValue;
            foreach (ParityLine line in lines)
            {
                double logged = (new DateTimeOffset(line.LogTime, recordingStart.Offset) - recordingStart).TotalSeconds;
                double frameClock = line.Milliseconds / 1000.0;
                earliest = Math.Max(earliest, logged - frameClock);
                latest = Math.Min(latest, logged + 1 - frameClock);
            }
            clockSpread = latest - earliest;
            double clockStart = (earliest + latest) / 2;

            _lines = [.. lines.Where(l =>
            {
                double time = clockStart + l.Milliseconds / 1000.0;
                return time >= from && time <= to;
            })];
            Times = [.. _lines.Select(l => clockStart + l.Milliseconds / 1000.0)];
            Head = [.. Enumerable.Range(0, _lines.Count).Select(i => Local(i, ParityPoint.HeadTracking).Position)];
        }

        public int Count => _lines.Count;

        public ParityLine Line(int frame) => _lines[frame];

        /// <summary>Seconds since the recording started.</summary>
        public double[] Times { get; }

        public Vector3[] Head { get; }

        /// <summary>A point relative to the play area, so thumbstick movement and turning drop out.</summary>
        public ParityPose Local(int frame, ParityPoint point)
        {
            ParityPose pose = _lines[frame].Poses[(int)point];
            if (pose.IsMissing) return pose;

            ParityPose origin = _lines[frame].Poses[(int)ParityPoint.Origin];
            Quaternion back = Quaternion.Inverse(Quaternion.Normalize(origin.Rotation));
            return new ParityPose(
                Vector3.Transform(pose.Position - origin.Position, back),
                Quaternion.Normalize(back * pose.Rotation));
        }
    }

    /// <summary>One device's valid SteamVR poses over time, in Unity coordinates.</summary>
    private sealed class DeviceTrack
    {
        private readonly List<double> _times = [];
        private readonly List<Vector3> _positions = [];
        private readonly List<Quaternion> _rotations = [];

        public int Count => _times.Count;

        public double Time(int i) => _times[i];

        public Vector3 Position(int i) => _positions[i];

        public void Add(double time, DevicePose pose)
        {
            (Vector3 position, Quaternion rotation) = PoseMath.ToUnity(pose.Position, pose.Rotation);
            _times.Add(time);
            _positions.Add(position);
            _rotations.Add(rotation);
        }

        /// <summary>The pose at a time between two samples. False outside the recording or across lost tracking.</summary>
        public bool TryGet(double time, out Vector3 position, out Quaternion rotation)
        {
            int i = CollectionsMarshal.AsSpan(_times).BinarySearch(time);
            if (i >= 0)
            {
                (position, rotation) = (_positions[i], _rotations[i]);
                return true;
            }

            i = ~i; // the first sample after the time
            if (i == 0 || i == _times.Count || _times[i] - _times[i - 1] > GapSeconds)
            {
                (position, rotation) = (default, default);
                return false;
            }

            float t = (float)((time - _times[i - 1]) / (_times[i] - _times[i - 1]));
            position = Vector3.Lerp(_positions[i - 1], _positions[i], t);
            rotation = Quaternion.Slerp(_rotations[i - 1], _rotations[i], t);
            return true;
        }
    }
}

/// <summary>What the parity check found (DESIGN.md §7.4).</summary>
public sealed record ParityResult
{
    /// <summary>Why the check couldn't finish, or null.</summary>
    public string? Problem { get; init; }

    /// <summary>VRChat frames checked.</summary>
    public int Lines { get; init; }

    /// <summary>Lines left out because VRChat restarted during the recording.</summary>
    public int OtherLines { get; init; }

    /// <summary>When the parity lines start and end, in seconds since the recording started.</summary>
    public double FirstSeconds { get; init; }

    public double LastSeconds { get; init; }

    public double FramesPerSecond { get; init; }

    /// <summary>Pauses in VRChat's frames over 0.1 s, such as loading an avatar.</summary>
    public int Gaps { get; init; }

    /// <summary>Bones the avatar doesn't have.</summary>
    public IReadOnlyList<ParityPoint> MissingPoints { get; init; } = [];

    /// <summary>How closely the log's clock pins down VRChat's frame clock. Negative if they disagree.</summary>
    public double ClockSpreadMs { get; init; }

    /// <summary>How much later VRChat shows a headset pose than the app records it.</summary>
    public int? LagMs { get; init; }

    public IReadOnlyList<ParitySetup> Setups { get; init; } = [];

    /// <summary>Hands-up markers, in seconds since the recording started.</summary>
    public IReadOnlyList<double> Markers { get; init; } = [];
}

/// <summary>A stretch of the recording with one scale and one calibration.</summary>
/// <param name="Scale">VRChat's world size over real size: its head is the headset's position times this.</param>
/// <param name="AvatarEyeHeight">From OSC, in metres, if OSC was on.</param>
/// <param name="Avatar">"A", "B" and so on, in the order the avatars appear.</param>
/// <param name="HeadErrorMedianMm">VRChat's head against the headset times the scale, in real-world millimetres.</param>
public sealed record ParitySetup(
    double StartSeconds,
    double EndSeconds,
    double Scale,
    double? AvatarEyeHeight,
    string? Avatar,
    double HeadErrorMedianMm,
    double HeadErrorP95Mm,
    IReadOnlyList<OffsetFit> Fits);

/// <summary>Where a VRChat point sits relative to a SteamVR device, in the device's own axes.</summary>
/// <param name="PositionMm">Real-world millimetres: x right, y up, z forward.</param>
/// <param name="SpreadMm">How much the position varied (95th percentile).</param>
/// <param name="SpreadDegrees">How much the turn varied (95th percentile).</param>
/// <param name="MedianDegrees">How much the turn typically varied (median).</param>
public sealed record OffsetFit(
    int DeviceIndex,
    ParityPoint Point,
    Vector3 PositionMm,
    Quaternion Rotation,
    double SpreadMm,
    double SpreadDegrees,
    double MedianDegrees)
{
    /// <summary>For a tracker: the bone that turned with it second best.</summary>
    public OffsetFit? NextBest { get; init; }

    /// <summary>
    /// For a tracker: VRChat pinned it to this bone. It turned with it, and clearly better than with any other bone,
    /// which rules out stretches where the whole avatar was still, such as calibration.
    /// The median is used because VRChat may animate the legs while the player moves with the thumbstick.
    /// </summary>
    public bool IsPinned =>
        MedianDegrees < ParityCheck.PinnedDegrees && (NextBest is null || NextBest.MedianDegrees > 2 * MedianDegrees);
}
