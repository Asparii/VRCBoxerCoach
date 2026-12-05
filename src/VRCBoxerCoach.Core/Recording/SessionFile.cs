using System.Text.Json;
using System.Text.Json.Serialization;

namespace VRCBoxerCoach.Core.Recording;

/// <summary>
/// Reads and writes session.json.
/// </summary>
public static class SessionFile
{
    public const string FileName = "session.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Throws if the file is damaged or was written by a newer version of the app.</summary>
    public static async Task<SessionInfo> LoadAsync(string path)
    {
        string json = await File.ReadAllTextAsync(path);
        SessionInfo info = JsonSerializer.Deserialize<SessionInfo>(json, Options)
            ?? throw new InvalidDataException("session.json is empty.");

        if (info.FormatVersion > SessionInfo.CurrentFormatVersion)
            throw new NotSupportedException($"This session was saved by a newer version of the app (format {info.FormatVersion}).");

        return info;
    }

    public static async Task SaveAsync(string path, SessionInfo info)
    {
        // Write a temporary file and then swap it in, so a crash can't leave a half-written file.
        string temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(info, Options));
        File.Move(temp, path, overwrite: true);
    }
}
