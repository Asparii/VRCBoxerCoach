namespace VRCBoxerCoach.Core.Updates;

/// <summary>
/// The two update channels. The names must match the channels in release.config.cjs.
/// </summary>
public static class UpdateChannel
{
    public const string Stable = "stable";
    public const string Beta = "beta";

    /// <summary>
    /// Returns "beta" or "stable". Anything else counts as stable, including Velopack's
    /// "win" when the app isn't installed.
    /// </summary>
    public static string Normalize(string? channel) =>
        string.Equals(channel?.Trim(), Beta, StringComparison.OrdinalIgnoreCase) ? Beta : Stable;

    /// <summary>The name users see: "Main" or "Beta".</summary>
    public static string DisplayName(string? channel) =>
        Normalize(channel) == Beta ? "Beta" : "Main";
}
