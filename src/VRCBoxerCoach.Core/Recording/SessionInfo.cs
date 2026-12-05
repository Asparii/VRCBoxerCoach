using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Core.Recording;

/// <summary>What a session's session.json holds (DESIGN.md §9.4).</summary>
public sealed class SessionInfo
{
    /// <summary>The newest format this app can read and the one it writes.</summary>
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public string AppVersion { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>Null if the app closed without stopping the recording.</summary>
    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>Every device seen during the session.</summary>
    public List<TrackedDevice> Devices { get; set; } = [];

    /// <summary>The VRChat world the session started in, if known.</summary>
    public string? WorldId { get; set; }

    /// <summary>Changes during the session, such as joining a world or an OSC value changing.</summary>
    public List<SessionEvent> Events { get; set; } = [];

    public CaptureStats Capture { get; set; } = new();
}

/// <param name="TimeMicroseconds">Time since the recording started, on the same clock as the poses.</param>
/// <param name="Name">For example "world" or "/avatar/parameters/TrackingType".</param>
public sealed record SessionEvent(long TimeMicroseconds, string Name, string Value);

/// <summary>How well capture kept up. Shown after a session, and used to set the performance budget.</summary>
public sealed class CaptureStats
{
    public long Frames { get; set; }

    /// <summary>Headset frames that passed without a sample.</summary>
    public long MissedFrames { get; set; }

    /// <summary>Samples thrown away because the writer fell behind.</summary>
    public long DroppedFrames { get; set; }

    /// <summary>
    /// Memory the capture thread allocated while recording, from the second frame on. Should be 0 (DESIGN.md R2).
    /// </summary>
    public long AllocatedBytes { get; set; }
}
