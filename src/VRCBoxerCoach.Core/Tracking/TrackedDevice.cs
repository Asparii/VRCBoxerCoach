using System.Text.Json.Serialization;

namespace VRCBoxerCoach.Core.Tracking;

public enum DeviceKind { Headset, Controller, Tracker }

public enum Hand { None, Left, Right }

/// <summary>A SteamVR device the app can record: the headset, a controller or a body tracker.</summary>
/// <param name="Index">SteamVR's device number (0–63).</param>
/// <param name="TrackingSystem">For example "lighthouse" (base stations) or "slimevr".</param>
public sealed record TrackedDevice(int Index, DeviceKind Kind, Hand Hand, string Model, string TrackingSystem)
{
    [JsonIgnore]
    public string Name => (Kind, Hand) switch
    {
        (DeviceKind.Headset, _) => "Headset",
        (DeviceKind.Controller, Hand.Left) => "Left controller",
        (DeviceKind.Controller, Hand.Right) => "Right controller",
        (DeviceKind.Controller, _) => "Controller",
        _ => "Tracker",
    };

    /// <summary>For example "Left controller: Knuckles (lighthouse)".</summary>
    [JsonIgnore]
    public string Description
    {
        get
        {
            string text = Model.Length > 0 ? $"{Name}: {Model}" : Name;
            return TrackingSystem.Length > 0 ? $"{text} ({TrackingSystem})" : text;
        }
    }

    /// <summary>Headset first, then left and right controllers, then trackers.</summary>
    public static List<TrackedDevice> InDisplayOrder(IEnumerable<TrackedDevice> devices) =>
        devices.OrderBy(d => d.Kind).ThenBy(d => HandOrder(d.Hand)).ThenBy(d => d.Index).ToList();

    private static int HandOrder(Hand hand) => hand switch
    {
        Hand.Left => 0,
        Hand.Right => 1,
        _ => 2,
    };
}
