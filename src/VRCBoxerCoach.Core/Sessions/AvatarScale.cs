using System.Globalization;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Sessions;

/// <param name="StartMicroseconds">On the recording's clock.</param>
/// <param name="AvatarEyeHeight">From OSC <c>/avatar/eyeheight</c>, in metres.</param>
/// <param name="Scale">How much bigger the avatar is than the user in VRChat: <i>s</i> in DESIGN.md §8.</param>
public readonly record struct ScaleStretch(long StartMicroseconds, long EndMicroseconds, double AvatarEyeHeight, double Scale)
{
    public long LengthMicroseconds => EndMicroseconds - StartMicroseconds;
}

/// <summary>
/// The avatar's scale <i>s</i> (DESIGN.md §8, U4): the avatar's eye height ÷ the player's eye height in VRChat.
/// The player's eye height depends only on VRChat's Player Height setting, which the user copies into Settings (D36).
/// </summary>
public static class AvatarScale
{
    public const double ShortestPlayerHeightCm = 100;
    public const double TallestPlayerHeightCm = 250;

    /// <summary>An avatar change passes through other eye heights for a few seconds while the avatar loads.</summary>
    public const long ShortestStretchMicroseconds = 10_000_000;

    // Eye heights closer than this are the same (OSC sends floats).
    private const double SameEyeHeight = 0.0005;

    public static bool IsValidPlayerHeight(double centimetres) =>
        centimetres is >= ShortestPlayerHeightCm and <= TallestPlayerHeightCm;

    /// <summary>
    /// The eye height VRChat uses for the player, in metres: 0.9525 × Player Height − 21 mm,
    /// measured at 160, 180 and 200 cm to 1 mm (docs/parity-report.md).
    /// </summary>
    public static double PlayerEyeHeight(double playerHeightCm) => 0.9525 * playerHeightCm / 100 - 0.021;

    public static double Scale(double avatarEyeHeight, double playerHeightCm) => avatarEyeHeight / PlayerEyeHeight(playerHeightCm);

    /// <summary>One stretch for each avatar eye height in the recording, in time order.</summary>
    public static List<ScaleStretch> Stretches(IReadOnlyList<SessionEvent> events, double playerHeightCm, long endMicroseconds)
    {
        var stretches = new List<ScaleStretch>();
        long start = 0;
        double? eyeHeight = null;

        foreach (SessionEvent e in events.Where(e => e.Name == VRChatOscState.EyeHeight).OrderBy(e => e.TimeMicroseconds))
        {
            if (!double.TryParse(e.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                !double.IsFinite(value) || value <= 0)
            {
                continue;
            }
            if (eyeHeight is { } current)
            {
                if (Math.Abs(value - current) < SameEyeHeight) continue;
                Add(start, e.TimeMicroseconds, current);
            }
            start = e.TimeMicroseconds;
            eyeHeight = value;
        }
        if (eyeHeight is { } last) Add(start, Math.Max(start, endMicroseconds), last);
        return stretches;

        void Add(long from, long to, double eye) => stretches.Add(new ScaleStretch(from, to, eye, Scale(eye, playerHeightCm)));
    }

    /// <summary>For the Status tab, for example "Avatar scale 0.95, then 0.50." Stretches under 10 s are left out.</summary>
    public static string? Describe(IReadOnlyList<ScaleStretch> stretches)
    {
        var scales = new List<double>();
        foreach (ScaleStretch stretch in stretches)
        {
            if (stretch.LengthMicroseconds < ShortestStretchMicroseconds) continue;
            if (scales.Count > 0 && Math.Abs(scales[^1] - stretch.Scale) < 0.005) continue;
            scales.Add(stretch.Scale);
        }
        if (scales.Count == 0) return null;

        return "Avatar scale " + string.Join(", then ", scales.Select(s => s.ToString("0.00", CultureInfo.InvariantCulture))) + ".";
    }
}
