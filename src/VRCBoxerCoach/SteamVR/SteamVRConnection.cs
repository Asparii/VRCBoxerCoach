using System.Runtime.InteropServices;
using System.Text;
using Valve.VR;
using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.SteamVR;

/// <summary>
/// Connects to SteamVR as a background app, so it never starts SteamVR itself.
/// Call <see cref="Update"/> about once a second.
/// </summary>
public sealed class SteamVRConnection : IDisposable
{
    // VRChat's Steam app, as SteamVR names it.
    private const string VRChatAppKey = "steam.app.438100";

    private const int RetryMilliseconds = 3_000;
    // SteamVR takes a few seconds to close, so don't reconnect to it straight away.
    private const int AfterQuitMilliseconds = 10_000;

    private readonly StringBuilder _text = new(256);
    private readonly TrackedDevicePose_t[] _poses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
    private CVRSystem? _system;
    private long _nextRetry;
    private uint _sceneProcessId;

    /// <summary>SteamVR's interface while connected, for recording.</summary>
    public CVRSystem? System => _system;
    public string Status { get; private set; } = "Waiting for SteamVR…";
    public bool IsVRChatRunning { get; private set; }
    public IReadOnlyList<TrackedDevice> Devices { get; private set; } = [];

    /// <summary>
    /// SteamVR is closing and wants the app to let go. Stop anything using <see cref="System"/>,
    /// then call <see cref="Disconnect"/>.
    /// </summary>
    public bool QuitRequested { get; private set; }

    /// <summary>Returns true when something shown on screen has changed.</summary>
    public bool Update()
    {
        if (_system is null) return TryConnect();
        if (QuitRequested) return false;

        bool devicesChanged = false;
        var vrEvent = new VREvent_t();
        uint eventSize = (uint)Marshal.SizeOf<VREvent_t>();
        while (_system.PollNextEvent(ref vrEvent, eventSize))
        {
            switch ((EVREventType)vrEvent.eventType)
            {
                case EVREventType.VREvent_Quit:
                    QuitRequested = true;
                    return true;
                case EVREventType.VREvent_TrackedDeviceActivated:
                case EVREventType.VREvent_TrackedDeviceDeactivated:
                case EVREventType.VREvent_TrackedDeviceUpdated:
                case EVREventType.VREvent_TrackedDeviceRoleChanged:
                    devicesChanged = true;
                    break;
            }
        }

        if (devicesChanged) Devices = ReadDevices();
        bool vrchatChanged = UpdateVRChatRunning();
        return devicesChanged || vrchatChanged;
    }

    /// <summary>
    /// The faster controller's speed in metres per second, from SteamVR's velocity, or 0 if neither is tracked.
    /// For telling when the user boxes (DESIGN.md §9.1).
    /// </summary>
    public float FastestHandSpeed()
    {
        if (_system is null || QuitRequested) return 0;

        // Unpredicted, like the recordings.
        _system.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding, 0, _poses);
        float fastest = 0;
        foreach (TrackedDevice device in Devices)
        {
            if (device.Kind != DeviceKind.Controller || !_poses[device.Index].bPoseIsValid) continue;

            HmdVector3_t v = _poses[device.Index].vVelocity;
            fastest = MathF.Max(fastest, MathF.Sqrt(v.v0 * v.v0 + v.v1 * v.v1 + v.v2 * v.v2));
        }
        return fastest;
    }

    public void Disconnect()
    {
        if (_system is null) return;

        OpenVR.Shutdown();
        _system = null;
        _sceneProcessId = 0;
        _nextRetry = Environment.TickCount64 + (QuitRequested ? AfterQuitMilliseconds : RetryMilliseconds);
        QuitRequested = false;
        Status = "Waiting for SteamVR…";
        IsVRChatRunning = false;
        Devices = [];
    }

    public void Dispose() => Disconnect();

    private bool TryConnect()
    {
        long now = Environment.TickCount64;
        if (now < _nextRetry) return false;
        _nextRetry = now + RetryMilliseconds;

        string oldStatus = Status;
        var error = EVRInitError.None;
        try
        {
            _system = OpenVR.Init(ref error, EVRApplicationType.VRApplication_Background);
        }
        catch (DllNotFoundException)
        {
            Status = "SteamVR files are missing. Reinstall the app.";
            return Status != oldStatus;
        }

        if (_system is null || error != EVRInitError.None)
        {
            _system = null;
            Status = error is EVRInitError.Init_InstallationNotFound or EVRInitError.Init_InstallationCorrupt
                ? "SteamVR isn't installed."
                : "Waiting for SteamVR…";
            return Status != oldStatus;
        }

        Status = "Connected";
        Devices = ReadDevices();
        UpdateVRChatRunning();
        return true;
    }

    private List<TrackedDevice> ReadDevices()
    {
        var devices = new List<TrackedDevice>();
        for (uint index = 0; index < OpenVR.k_unMaxTrackedDeviceCount; index++)
        {
            if (!_system!.IsTrackedDeviceConnected(index)) continue;

            DeviceKind? kind = _system.GetTrackedDeviceClass(index) switch
            {
                ETrackedDeviceClass.HMD => DeviceKind.Headset,
                ETrackedDeviceClass.Controller => DeviceKind.Controller,
                ETrackedDeviceClass.GenericTracker => DeviceKind.Tracker,
                _ => null, // base stations and the like aren't recorded
            };
            if (kind is null) continue;

            Hand hand = _system.GetControllerRoleForTrackedDeviceIndex(index) switch
            {
                ETrackedControllerRole.LeftHand => Hand.Left,
                ETrackedControllerRole.RightHand => Hand.Right,
                _ => Hand.None,
            };

            devices.Add(new TrackedDevice((int)index, kind.Value, hand,
                ReadText(index, ETrackedDeviceProperty.Prop_ModelNumber_String),
                ReadText(index, ETrackedDeviceProperty.Prop_TrackingSystemName_String)));
        }
        return TrackedDevice.InDisplayOrder(devices);
    }

    private string ReadText(uint index, ETrackedDeviceProperty property)
    {
        var error = ETrackedPropertyError.TrackedProp_Success;
        _text.Clear();
        _system!.GetStringTrackedDeviceProperty(index, property, _text, (uint)_text.Capacity, ref error);
        return error == ETrackedPropertyError.TrackedProp_Success ? _text.ToString() : "";
    }

    /// <summary>Asks SteamVR which app is in the headset. Returns true if VRChat started or stopped.</summary>
    private bool UpdateVRChatRunning()
    {
        CVRApplications? applications = OpenVR.Applications;
        if (applications is null) return false;

        uint processId = applications.GetCurrentSceneProcessId();
        if (processId == _sceneProcessId) return false;
        _sceneProcessId = processId;

        bool running = false;
        if (processId != 0)
        {
            _text.Clear();
            var error = applications.GetApplicationKeyByProcessId(processId, _text, (uint)_text.Capacity);
            running = error == EVRApplicationError.None && _text.ToString() == VRChatAppKey;
        }

        bool changed = running != IsVRChatRunning;
        IsVRChatRunning = running;
        return changed;
    }
}
