using System.Globalization;
using System.Numerics;

namespace VRCBoxerCoach.Core.Parity;

/// <summary>The points the parity world logs, in the order of a <c>[BFPARITY] v2</c> line (tools/parity-world/README.md).</summary>
public enum ParityPoint
{
    Origin, HeadTracking, LeftHandTracking, RightHandTracking,
    Hips, Spine, Chest, UpperChest, Neck, Head,
    LeftShoulder, RightShoulder, LeftUpperArm, RightUpperArm, LeftLowerArm, RightLowerArm, LeftHand, RightHand,
    LeftUpperLeg, RightUpperLeg, LeftLowerLeg, RightLowerLeg, LeftFoot, RightFoot,
}

/// <summary>A pose in VRChat's world: metres, Unity coordinates.</summary>
public readonly record struct ParityPose(Vector3 Position, Quaternion Rotation)
{
    /// <summary>The parity world writes this when the avatar has no such bone.</summary>
    public bool IsMissing => Position == Vector3.Zero && Rotation == Quaternion.Identity;
}

/// <summary>One VRChat frame from the parity world.</summary>
/// <param name="LogTime">The log's clock time, in whole seconds, in the PC's local time.</param>
/// <param name="Milliseconds">VRChat's own frame clock (Unity's <c>realtimeSinceStartup</c>).</param>
/// <param name="Poses">One per <see cref="ParityPoint"/>.</param>
public sealed record ParityLine(DateTime LogTime, long Frame, long Milliseconds, ParityPose[] Poses);

/// <summary>
/// Finds and reads the parity world's lines in VRChat's log (DESIGN.md §7.4).
/// A line only counts if it is exactly VRChat's time and level, the marker and numbers,
/// so nothing else from the log (such as a player's name) is ever copied.
/// </summary>
public static class ParityLog
{
    /// <summary>The parity lines of a recording, saved in its session folder (D32).</summary>
    public const string FileName = "parity-log.txt";

    public static readonly int PointCount = Enum.GetValues<ParityPoint>().Length;

    private const string Marker = "[BFPARITY] v2 ";
    private const string TimeFormat = "yyyy.MM.dd HH:mm:ss";
    private static readonly int NumberCount = 2 + PointCount * 7;

    /// <summary>True if the line is a parity line. Doesn't allocate.</summary>
    public static bool IsParityLine(ReadOnlySpan<char> line)
    {
        Span<int> numbers = stackalloc int[NumberCount];
        return TryReadNumbers(line, numbers, out _);
    }

    public static bool TryParse(ReadOnlySpan<char> line, out ParityLine? parsed)
    {
        parsed = null;
        Span<int> numbers = stackalloc int[NumberCount];
        if (!TryReadNumbers(line, numbers, out DateTime time)) return false;

        var poses = new ParityPose[PointCount];
        for (int i = 0; i < poses.Length; i++)
        {
            ReadOnlySpan<int> n = numbers.Slice(2 + i * 7, 7);
            poses[i] = new ParityPose(
                new Vector3(n[0], n[1], n[2]) / 1000f,
                new Quaternion(n[3] / 10000f, n[4] / 10000f, n[5] / 10000f, n[6] / 10000f));
        }
        parsed = new ParityLine(time, numbers[0], numbers[1], poses);
        return true;
    }

    /// <summary>Reads every parity line, skipping anything else.</summary>
    public static List<ParityLine> Read(TextReader reader)
    {
        var lines = new List<ParityLine>();
        while (reader.ReadLine() is { } text)
        {
            if (TryParse(text, out ParityLine? line)) lines.Add(line!);
        }
        return lines;
    }

    // "2026.12.08 13:31:25 Debug      -  [BFPARITY] v2 <frame> <ms> <24 poses × 7 numbers>"
    private static bool TryReadNumbers(ReadOnlySpan<char> line, Span<int> numbers, out DateTime time)
    {
        time = default;
        line = line.TrimEnd();
        if (line.Length < TimeFormat.Length ||
            !DateTime.TryParseExact(line[..TimeFormat.Length], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
        {
            return false;
        }

        int marker = line.IndexOf(Marker);
        if (marker < 0) return false;

        // Between the time and the marker there's only VRChat's level: " Debug      -  ".
        ReadOnlySpan<char> level = line[TimeFormat.Length..marker];
        if (!level.StartsWith(" ") || !level.EndsWith(" -  ")) return false;
        ReadOnlySpan<char> word = level[1..^4].TrimEnd(' ');
        if (word.Length == 0) return false;
        foreach (char c in word)
        {
            if (!char.IsAsciiLetter(c)) return false;
        }

        ReadOnlySpan<char> rest = line[(marker + Marker.Length)..];
        for (int i = 0; i < numbers.Length; i++)
        {
            int end = rest.IndexOf(' ');
            ReadOnlySpan<char> number = end < 0 ? rest : rest[..end];
            if (number.Length == 0 || number.ContainsAnyExcept("-0123456789") ||
                !int.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }

            bool last = i == numbers.Length - 1;
            if (last != end < 0) return false; // too few or too many numbers
            if (!last) rest = rest[(end + 1)..];
        }
        return true;
    }
}
