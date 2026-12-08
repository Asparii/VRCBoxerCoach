using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Sessions;

/// <summary>What the app sees each time it checks, about twice a second.</summary>
/// <param name="Enabled">The Automatic recording setting.</param>
/// <param name="RecordInAnyWorld">The Record in any world setting.</param>
/// <param name="WorldId">The world VRChat is in, or null.</param>
/// <param name="LastBoxingSeconds">From <see cref="BoxingActivity"/>, on the same clock as <paramref name="NowSeconds"/>.</param>
public readonly record struct AutoRecordingInput(
    bool Enabled,
    bool RecordInAnyWorld,
    bool VRChatRunning,
    string? WorldId,
    bool IsRecording,
    bool IsBoxing,
    double? LastBoxingSeconds,
    double NowSeconds);

public enum AutoRecordingAction { None, Start, Stop }

/// <summary>
/// When to start and stop recording by itself (DESIGN.md §9.1, D39, D43). It records in the boxing world
/// (or any world, if the setting is on) once the user boxes, and stops when they leave the world, VRChat closes,
/// or there's been no boxing for 3 minutes. Recordings started with the Start button are left alone.
/// </summary>
public sealed class AutoRecording
{
    public const double IdleTimeoutSeconds = 3 * 60;

    private string? _recordingWorld;
    private double _startedAt;
    private string? _pausedWorld;
    private double _pausedAt;

    /// <summary>True while the current recording was started by the app.</summary>
    public bool IsAutomatic { get; private set; }

    /// <summary>True after the Stop button or an error, until the user stops boxing for the idle timeout or changes worlds (D43).</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Why the last <see cref="AutoRecordingAction.Stop"/> was given, in plain English.</summary>
    public string? StopReason { get; private set; }

    public static bool IsRecordingWorld(string? worldId, bool anyWorld) =>
        worldId is not null && (anyWorld || worldId == VRChatLogReader.BoxingWorldId);

    /// <summary>Whether the app should check the controllers' speed now. Only while it could start or stop a recording.</summary>
    public bool ShouldWatch(in AutoRecordingInput input) =>
        input.IsRecording
            ? IsAutomatic
            : input.Enabled && input.VRChatRunning && IsRecordingWorld(input.WorldId, input.RecordInAnyWorld);

    public AutoRecordingAction Decide(in AutoRecordingInput input)
    {
        if (input.IsRecording)
        {
            if (!IsAutomatic) return AutoRecordingAction.None;

            StopReason =
                !input.VRChatRunning ? "VRChat closed."
                : input.WorldId != _recordingWorld ? "You left the world."
                : input.NowSeconds - (input.LastBoxingSeconds ?? _startedAt) >= IdleTimeoutSeconds ? "No boxing for 3 minutes."
                : null;
            return StopReason is null ? AutoRecordingAction.None : AutoRecordingAction.Stop;
        }

        if (IsPaused && (input.WorldId != _pausedWorld || IdleSincePause(input))) IsPaused = false;

        bool start = input.Enabled && !IsPaused && input.VRChatRunning && input.IsBoxing &&
                     IsRecordingWorld(input.WorldId, input.RecordInAnyWorld);
        return start ? AutoRecordingAction.Start : AutoRecordingAction.None;
    }

    /// <summary>Call when a recording starts, by the app or by the Start button.</summary>
    public void Started(bool automatic, string? worldId, double nowSeconds)
    {
        IsAutomatic = automatic;
        _recordingWorld = worldId;
        _startedAt = nowSeconds;
        IsPaused = false;
    }

    /// <summary>Call when a recording stops, or fails to start.</summary>
    /// <param name="pause">
    /// True after the Stop button (D43), or after an error: the user is probably still boxing,
    /// so recording doesn't start again by itself straight away.
    /// </param>
    public void Stopped(bool pause, string? worldId, double nowSeconds)
    {
        IsAutomatic = false;
        if (!pause) return;

        IsPaused = true;
        _pausedWorld = worldId;
        _pausedAt = nowSeconds;
    }

    private bool IdleSincePause(in AutoRecordingInput input)
    {
        double lastActive = Math.Max(_pausedAt, input.LastBoxingSeconds ?? _pausedAt);
        return input.NowSeconds - lastActive >= IdleTimeoutSeconds;
    }
}
