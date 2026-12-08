using System.Globalization;
using System.Numerics;
using System.Text;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Core.Parity;

/// <summary>Writes the parity check's findings as parity-report.md (D32).</summary>
public static class ParityReport
{
    public static string ToMarkdown(ParityResult result, SessionInfo session)
    {
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(FormattableString.Invariant(line));

        Line($"# Parity check");
        Line($"");
        Line($"VRCBoxerCoach {session.AppVersion} compared this recording with what VRChat showed in the parity world (DESIGN.md §7.4). Times are from the start of the recording.");
        Line($"");
        TimeSpan length = (session.EndedAt ?? session.StartedAt) - session.StartedAt;
        Line($"- Recording: {session.StartedAt:yyyy-MM-dd HH:mm:ss}, {Clock(length.TotalSeconds)} long.");
        if (result.Lines > 0)
        {
            Line($"- Parity lines: {result.Lines:N0}, from {Clock(result.FirstSeconds)} to {Clock(result.LastSeconds)}. VRChat ran at {result.FramesPerSecond:0} fps, with {Count(result.Gaps, "pause", "pauses")} over 0.1 s (such as loading an avatar).");
            if (result.OtherLines > 0)
                Line($"- VRChat restarted during the recording, so {result.OtherLines:N0} lines from its other run were left out.");
            Line($"- Bones this avatar doesn't have: {(result.MissingPoints.Count == 0 ? "none" : string.Join(", ", result.MissingPoints.Select(Describe)))}.");
        }
        Line($"");

        if (result.Problem is { } problem)
        {
            Line($"The check couldn't finish: {problem}");
            return text.ToString();
        }

        Line($"## Timing");
        Line($"");
        if (result.ClockSpreadMs >= 0)
            Line($"- Clock: the log's clock pins down VRChat's frame clock to within {result.ClockSpreadMs:0} ms.");
        else
            Line($"- Clock: the log's clock and VRChat's frame clock disagree by {-result.ClockSpreadMs:0} ms (1 ms is rounding).");
        Line($"- Latency: {result.LagMs} ms. VRChat's head matches the headset pose the app recorded {result.LagMs} ms earlier. A negative number means VRChat is ahead, as it would be if it uses predicted poses (U7).");
        Line($"");

        Line($"## Hands-up markers");
        Line($"");
        if (result.Markers.Count == 0)
            Line($"None found.");
        else
            Line($"{Count(result.Markers.Count, "marker", "markers")}, at {string.Join(", ", result.Markers.Select(Clock))}.");
        Line($"");

        Line($"## Setups");
        Line($"");
        Line($"A setup is a stretch with one scale and no avatar change or calibration; the seconds around each change are left out. VRChat's head is the headset's position times the scale *s*. \"Eye height ÷ s\" is the eye height VRChat uses for the player (U4). That holds when VRChat measures by Player Height; measuring by arm span also lifts the play area, which shows up here as a large head error.");
        Line($"");
        Line($"| Setup | Time | Avatar | Scale s | Avatar eye height (OSC) | Eye height ÷ s | Head error, median / 95% |");
        Line($"|---|---|---|---|---|---|---|");
        for (int i = 0; i < result.Setups.Count; i++)
        {
            ParitySetup setup = result.Setups[i];
            string eye = setup.AvatarEyeHeight is { } e ? FormattableString.Invariant($"{e:0.000} m") : "—";
            string player = setup.AvatarEyeHeight is { } h ? FormattableString.Invariant($"{h / setup.Scale:0.000} m") : "—";
            Line($"| {i + 1} | {Clock(setup.StartSeconds)}–{Clock(setup.EndSeconds)} | {setup.Avatar ?? "—"} | {setup.Scale:0.0000} | {eye} | {player} | {setup.HeadErrorMedianMm:0.0} / {setup.HeadErrorP95Mm:0.0} mm |");
        }
        Line($"");
        Line($"In the tables below, offsets are in the device's own axes (x right, y up, z forward), in real-world millimetres. \"Varies by\" is the 95th percentile; timing noise adds a little while moving fast. A tracker's bone is the one that turns with it. It counts as pinned if their angle typically (median) varies by less than {ParityCheck.PinnedDegrees:0}°, and by less than half as much as with the next bone.");

        Dictionary<int, string> names = DeviceNames(session.Devices);
        for (int i = 0; i < result.Setups.Count; i++)
        {
            ParitySetup setup = result.Setups[i];
            Line($"");
            Line($"### Setup {i + 1} ({Clock(setup.StartSeconds)}–{Clock(setup.EndSeconds)})");
            Line($"");
            Line($"| Device | VRChat point | Offset x, y, z | Turned | Varies by |");
            Line($"|---|---|---|---|---|");
            foreach (OffsetFit fit in setup.Fits)
            {
                string point = Describe(fit.Point);
                bool tracker = fit.Point is not (ParityPoint.LeftHand or ParityPoint.RightHand or ParityPoint.LeftHandTracking or ParityPoint.RightHandTracking);
                if (tracker)
                {
                    if (!fit.IsPinned) point = $"not pinned (closest: {point})";
                    if (fit.NextBest is { } next)
                        point += FormattableString.Invariant($" (typically {fit.MedianDegrees:0.0}°; next: {Describe(next.Point)}, {next.MedianDegrees:0.0}°)");
                }
                Vector3 p = fit.PositionMm;
                Line($"| {names.GetValueOrDefault(fit.DeviceIndex, "Device")} | {point} | {p.X:0}, {p.Y:0}, {p.Z:0} mm | {Turn(fit.Rotation)} | {fit.SpreadMm:0} mm, {fit.SpreadDegrees:0.0}° |");
            }
        }
        Line($"");

        Line($"## Estimated joints");
        Line($"");
        Line($"Not compared yet: that needs the app's body model, which comes in M4 (DESIGN.md §17). `{ParityLog.FileName}` stays in this folder, so the check can run again then.");
        return text.ToString();
    }

    private static Dictionary<int, string> DeviceNames(IEnumerable<TrackedDevice> devices)
    {
        var names = new Dictionary<int, string>();
        int trackers = 0;
        foreach (TrackedDevice device in TrackedDevice.InDisplayOrder(devices))
        {
            string name = device.Kind == DeviceKind.Tracker ? $"Tracker {++trackers}" : device.Name;
            names.TryAdd(device.Index, device.Model.Length > 0 ? $"{name} ({device.Model})" : name);
        }
        return names;
    }

    /// <summary>For example "left upper arm", or "left hand tracking point" for VRChat's tracking data.</summary>
    private static string Describe(ParityPoint point)
    {
        var words = new StringBuilder();
        foreach (char c in point.ToString())
        {
            if (char.IsUpper(c) && words.Length > 0) words.Append(' ');
            words.Append(char.ToLowerInvariant(c));
        }
        string text = words.ToString();
        return text.EndsWith(" tracking") ? text + " point"
            : point is ParityPoint.LeftHand or ParityPoint.RightHand ? text + " bone"
            : text;
    }

    /// <summary>A rotation as an angle about an axis, in the device's axes.</summary>
    private static string Turn(Quaternion q)
    {
        if (q.W < 0) q = -q;
        double degrees = 2 * Math.Acos(Math.Min(1, q.W)) * 180 / Math.PI;
        if (degrees < 0.5) return "none";

        Vector3 axis = Vector3.Normalize(new Vector3(q.X, q.Y, q.Z));
        return FormattableString.Invariant($"{degrees:0}° about ({axis.X:0.00}, {axis.Y:0.00}, {axis.Z:0.00})");
    }

    private static string Count(int count, string one, string many) =>
        count == 1 ? $"1 {one}" : string.Create(CultureInfo.InvariantCulture, $"{count:N0} {many}");

    private static string Clock(double seconds)
    {
        string sign = seconds < 0 ? "−" : "";
        TimeSpan time = TimeSpan.FromSeconds(Math.Abs(seconds));
        return sign + (time.TotalHours >= 1
            ? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : time.ToString(@"m\:ss", CultureInfo.InvariantCulture));
    }
}
