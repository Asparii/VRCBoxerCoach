using System.Globalization;

namespace VRCBoxerCoach.Core.VRChat;

/// <summary>
/// Splits a VRChat log line into its time and its message:
/// <c>2026.12.08 23:16:12 Debug      -  [RingState] stage=…</c>.
/// </summary>
public static class VRChatLogLine
{
    private const string TimeFormat = "yyyy.MM.dd HH:mm:ss";
    private const string Separator = " -  ";

    /// <summary>
    /// True if the line starts with VRChat's time and level. The time is the PC's local time, in whole seconds.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<char> line, out DateTime time, out ReadOnlySpan<char> message)
    {
        time = default;
        message = default;
        if (line.Length < TimeFormat.Length + 1 || line[TimeFormat.Length] != ' ' ||
            !DateTime.TryParseExact(line[..TimeFormat.Length], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
        {
            return false;
        }

        // Then the level, such as "Debug", padded with spaces, and " -  ".
        ReadOnlySpan<char> rest = line[(TimeFormat.Length + 1)..];
        int separator = rest.IndexOf(Separator);
        if (separator <= 0) return false;

        ReadOnlySpan<char> level = rest[..separator].TrimEnd(' ');
        if (level.Length == 0) return false;
        foreach (char c in level)
        {
            if (!char.IsAsciiLetter(c)) return false;
        }

        message = rest[(separator + Separator.Length)..].TrimEnd();
        return true;
    }
}
