namespace VRCBoxerCoach.Core.Settings;

/// <summary>
/// The user's settings, saved as settings.json in the data folder.
/// </summary>
public sealed class AppSettings
{
    /// <summary>"stable" (shown as Main) or "beta".</summary>
    public string UpdateChannel { get; set; } = Updates.UpdateChannel.Stable;

    /// <summary>Record by itself when the user boxes (DESIGN.md §9.1, D42).</summary>
    public bool AutomaticRecording { get; set; } = true;

    /// <summary>Record by itself in any world, not just the boxing world (D42).</summary>
    public bool RecordInAnyWorld { get; set; }

    /// <summary>VRChat's Player Height setting in centimetres, copied by the user, or null (D36, D42). For the avatar's scale (DESIGN.md §8).</summary>
    public double? PlayerHeightCm { get; set; }
}
