namespace VRCBoxerCoach.Core.Settings;

/// <summary>
/// The user's settings, saved as settings.json in the data folder.
/// </summary>
public sealed class AppSettings
{
    /// <summary>"stable" (shown as Main) or "beta".</summary>
    public string UpdateChannel { get; set; } = Updates.UpdateChannel.Stable;
}
