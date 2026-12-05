using System.Globalization;

namespace VRCBoxerCoach.Core.VRChat;

/// <summary>
/// The VRChat values the app follows over OSC (DESIGN.md §7.2), kept as text so they can be saved as session events.
/// </summary>
public sealed class VRChatOscState
{
    public const string AvatarChange = "/avatar/change";
    public const string EyeHeight = "/avatar/eyeheight";
    public const string TrackingType = "/avatar/parameters/TrackingType";
    public const string Seated = "/avatar/parameters/Seated";
    public const string InStation = "/avatar/parameters/InStation";
    public const string Afk = "/avatar/parameters/AFK";
    public const string VRMode = "/avatar/parameters/VRMode";

    public static readonly IReadOnlyList<string> Addresses =
        [AvatarChange, EyeHeight, TrackingType, Seated, InStation, Afk, VRMode];

    private readonly Dictionary<string, string> _values = [];

    /// <summary>The latest value of each address heard so far.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    public static bool IsFollowed(string address) => Addresses.Contains(address);

    /// <summary>Stores a value. Returns its text if it's a followed address and the value changed, otherwise null.</summary>
    public string? Set(string address, object? value)
    {
        if (!IsFollowed(address) || ToText(value) is not { } text) return null;
        if (_values.TryGetValue(address, out string? old) && old == text) return null;

        _values[address] = text;
        return text;
    }

    public void Clear() => _values.Clear();

    /// <summary>What VRChat is tracking, in plain English, or null if it isn't known yet.</summary>
    public string? TrackingDescription
    {
        get
        {
            if (_values.GetValueOrDefault(VRMode) == "0") return "Desktop mode";

            // TrackingType values from VRChat's avatar parameter docs.
            return _values.GetValueOrDefault(TrackingType) switch
            {
                "0" or "1" or "2" => "Avatar loading",
                "3" => "Head and hands tracking",
                "4" => "Head, hands and hip tracking",
                "5" => "Head, hands and feet tracking",
                "6" => "Full body tracking",
                _ => null,
            };
        }
    }

    public bool IsAfk => _values.GetValueOrDefault(Afk) == "true";

    /// <summary>
    /// OSC messages carry int and float, but values read through OSCQuery arrive as long and double.
    /// Both are written the same way, so the same value never looks like a change.
    /// </summary>
    public static string? ToText(object? value) => value switch
    {
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        float f => f.ToString(CultureInfo.InvariantCulture),
        double d => ((float)d).ToString(CultureInfo.InvariantCulture),
        string s => s,
        _ => null,
    };
}
