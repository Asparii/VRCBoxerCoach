using System.Text.Json;
using VRCBoxerCoach.Core.Sessions;
using VRCBoxerCoach.Core.Updates;

namespace VRCBoxerCoach.Core.Settings;

/// <summary>
/// Reads and writes settings.json.
/// </summary>
public static class SettingsFile
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>
    /// Returns the saved settings, or null if nothing has been saved yet.
    /// Throws if the file exists but can't be read.
    /// </summary>
    public static async Task<AppSettings?> LoadAsync(string path)
    {
        if (!File.Exists(path)) return null;

        string json = await File.ReadAllTextAsync(path);
        AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
        if (settings is null) return null;

        settings.UpdateChannel = UpdateChannel.Normalize(settings.UpdateChannel);
        if (settings.PlayerHeightCm is { } height && !AvatarScale.IsValidPlayerHeight(height)) settings.PlayerHeightCm = null;
        return settings;
    }

    public static async Task SaveAsync(string path, AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write a temporary file and then swap it in, so a crash can't leave a half-written file.
        string temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }
}
