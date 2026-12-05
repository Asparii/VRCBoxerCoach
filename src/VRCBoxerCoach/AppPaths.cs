using System.IO;

namespace VRCBoxerCoach;

/// <summary>
/// Where user data lives: outside the install folder, so updates never touch it.
/// </summary>
public static class AppPaths
{
    public static string DataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VRCBoxerCoach.Data");

    public static string SettingsPath { get; } = Path.Combine(DataFolder, "settings.json");

    /// <summary>One folder per recorded session.</summary>
    public static string SessionsFolder { get; } = Path.Combine(DataFolder, "sessions");
}
