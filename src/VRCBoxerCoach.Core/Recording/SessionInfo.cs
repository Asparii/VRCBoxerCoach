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

    /// <summary>Changes during the session, such as joining a world, an OSC value changing or the user's ring in the boxing world.</summary>
    public List<SessionEvent> Events { get; set; } = [];

    /// <summary>The boxing world's punch counts for each of the user's matches that ended while recording (D38, D41).</summary>
    public List<WorldPunchCounts> WorldPunches { get; set; } = [];

    public CaptureStats Capture { get; set; } = new();

    /// <summary>How much the recording cost (DESIGN.md §14). Null if the app stopped before it was measured.</summary>
    public PerformanceStats? Performance { get; set; }
}

/// <param name="TimeMicroseconds">Time since the recording started, on the same clock as the poses.</param>
/// <param name="Name">For example "world" or "/avatar/parameters/TrackingType".</param>
public sealed record SessionEvent(long TimeMicroseconds, string Name, string Value);

/// <param name="TimeMicroseconds">When the world logged the counts, on the recording's clock (whole seconds).</param>
/// <param name="Counts">By the world's category names, such as "HeadHit" (DESIGN.md Appendix A).</param>
public sealed record WorldPunchCounts(long TimeMicroseconds, Dictionary<string, int> Counts);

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

public sealed class PerformanceStats
{
    /// <summary>Time capture spent on each frame: reading the poses and handing them to the writer.</summary>
    public TimingSummary CaptureMicroseconds { get; set; } = new(0, 0, 0);

    /// <summary>The app's CPU use while recording, as Task Manager shows it (100 = every core busy).</summary>
    public double AppCpuPercent { get; set; }

    /// <summary>The headset's refresh rate when recording started.</summary>
    public double DisplayHz { get; set; }

    /// <summary>SteamVR's frame counts for VRChat while recording. Null if SteamVR didn't give them or VRChat restarted.</summary>
    public VRFrameCounts? VRFrames { get; set; }
}

public sealed record TimingSummary(long Median, long P99, long Max);

/// <param name="Presented">Frames SteamVR showed in the headset.</param>
/// <param name="Dropped">Times SteamVR had to show the previous frame again because VRChat's was late.</param>
/// <param name="Reprojected">Frames SteamVR had to adjust because VRChat's was late.</param>
public sealed record VRFrameCounts(long Presented, long Dropped, long Reprojected);
