using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Valve.VR;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Recording;

/// <summary>
/// Records a session into its own folder. A capture thread reads every device once per headset frame;
/// a writer thread compresses and saves the frames, so capture never waits for the disk.
/// Start and stop from the UI thread.
/// </summary>
public sealed class SessionRecorder
{
    private const int RingFrames = 1024;     // about 7 seconds at 144 Hz
    private const int FramesPerBlock = 256;  // about 2 seconds; a crash loses at most this much
    private const double PollSeconds = 0.0005;
    private const double EarlyWakeSeconds = 0.001;
    private const int MaxTimedMicroseconds = 10_000;

    // VRChat's log reaches the app up to about 2 seconds after a line is written. Older lines come from
    // reading the log's history when the app starts, so they're left out of a recording.
    private static readonly TimeSpan LogLinesLate = TimeSpan.FromSeconds(5);

    private readonly FrameRing _ring = new(RingFrames);
    private readonly TimingHistogram _captureTimes = new(MaxTimedMicroseconds);
    private TimeSpan _cpuAtStart;
    private double _displayHz;
    private Compositor_CumulativeStats? _vrStatsAtStart;
    private CVRSystem? _system;
    private SessionInfo _session = new();
    private FileStream? _poseStream;
    private Thread? _captureThread;
    private Thread? _writerThread;
    private Task? _stopping;
    private volatile bool _stopRequested;
    private ulong _deviceMask;
    private long _startTimestamp;
    private double _framePeriod;

    // Changed by the capture or writer thread, read by the UI thread.
    private long _frames;
    private long _missedFrames;
    private long _droppedFrames;
    private long _allocatedBytes;
    private long _bytesWritten;
    private volatile string? _error;

    public bool IsRecording { get; private set; }
    public string? FolderPath { get; private set; }
    public TimeSpan Elapsed => Stopwatch.GetElapsedTime(_startTimestamp);
    public long BytesWritten => Volatile.Read(ref _bytesWritten);

    /// <summary>Set if saving failed. Stop the recording when this appears.</summary>
    public string? Error => _error;

    /// <summary>The last finished session, for showing a summary.</summary>
    public SessionInfo? LastSession { get; private set; }

    /// <param name="startValues">VRChat's OSC values and the user's ring at the start, saved as events at time 0.</param>
    public async Task StartAsync(
        CVRSystem system,
        IReadOnlyList<TrackedDevice> devices,
        string? worldId,
        IReadOnlyDictionary<string, string> startValues,
        string appVersion)
    {
        if (IsRecording) return;

        string folder = NewSessionFolder();
        _session = new SessionInfo
        {
            AppVersion = appVersion,
            StartedAt = DateTimeOffset.Now,
            Devices = [.. devices],
            WorldId = worldId,
            Events = [.. startValues.Select(v => new SessionEvent(0, v.Key, v.Value))],
        };
        // Save straight away, so the folder makes sense even if the app closes unexpectedly.
        await SessionFile.SaveAsync(Path.Combine(folder, SessionFile.FileName), _session);
        _poseStream = new FileStream(Path.Combine(folder, PoseFile.FileName), FileMode.CreateNew, FileAccess.Write, FileShare.Read);

        FolderPath = folder;
        _system = system;
        _deviceMask = MaskOf(devices);
        _displayHz = DisplayFrequency(system);
        _framePeriod = 1.0 / _displayHz;
        _frames = _missedFrames = _droppedFrames = _allocatedBytes = _bytesWritten = 0;
        _captureTimes.Clear();
        _cpuAtStart = CpuTime();
        _vrStatsAtStart = ReadVRStats();
        _error = null;
        _stopping = null;
        _stopRequested = false;
        // Pose times count from this moment. The parity check lines VRChat's log clock up with StartedAt,
        // so take both together; saving the file above can take a while the first time.
        _session.StartedAt = DateTimeOffset.Now;
        _startTimestamp = Stopwatch.GetTimestamp();

        // Capture starts first: the writer stops once capture has stopped and the ring is empty.
        _captureThread = new Thread(CaptureLoop) { Name = "Pose capture", IsBackground = true };
        _writerThread = new Thread(WriteLoop) { Name = "Pose writer", IsBackground = true, Priority = ThreadPriority.BelowNormal };
        _captureThread.Start();
        _writerThread.Start();
        IsRecording = true;
    }

    /// <summary>Call when devices turn on or off, so new ones are recorded too.</summary>
    public void UpdateDevices(IReadOnlyList<TrackedDevice> devices)
    {
        if (!IsRecording) return;

        Volatile.Write(ref _deviceMask, MaskOf(devices));
        foreach (TrackedDevice device in devices)
        {
            _session.Devices.RemoveAll(d => d.Index == device.Index);
            _session.Devices.Add(device);
        }
    }

    /// <summary>Call now and then while recording: the headset can change its refresh rate while running.</summary>
    public void UpdateFrameRate()
    {
        if (!IsRecording || _system is not { } system) return;
        Volatile.Write(ref _framePeriod, 1.0 / DisplayFrequency(system));
    }

    /// <summary>Call when the player joins a world, or leaves one (null).</summary>
    public void SetWorld(string? worldId)
    {
        if (!IsRecording || _stopping is not null) return;

        AddEvent("world", worldId ?? "", Stopwatch.GetTimestamp());
        _session.WorldId ??= worldId;
    }

    /// <summary>Adds an event at the Stopwatch time it happened.</summary>
    public void AddEvent(string name, string value, long timestamp)
    {
        // Not while stopping: session.json is being saved.
        if (!IsRecording || _stopping is not null) return;

        long microseconds = Stopwatch.GetElapsedTime(_startTimestamp, timestamp).Ticks / TimeSpan.TicksPerMicrosecond;
        _session.Events.Add(new SessionEvent(Math.Max(0, microseconds), name, value));
    }

    /// <summary>
    /// Adds an event from VRChat's log, at the log's own time (whole seconds). A line written just before
    /// the recording started arrives after the start's values were taken, so it goes at time 0.
    /// </summary>
    public void AddLogEvent(string name, string value, DateTime logTime)
    {
        if (!IsRecording || _stopping is not null || LogMicroseconds(logTime) is not { } microseconds) return;
        _session.Events.Add(new SessionEvent(microseconds, name, value));
    }

    /// <summary>Saves the boxing world's punch counts for one of the user's matches (D38).</summary>
    public void AddWorldPunches(DateTime logTime, IReadOnlyDictionary<string, int> counts)
    {
        if (!IsRecording || _stopping is not null || LogMicroseconds(logTime) is not { } microseconds) return;
        _session.WorldPunches.Add(new WorldPunchCounts(microseconds, new Dictionary<string, int>(counts)));
    }

    /// <summary>The log's time on the recording's clock, or null if the line is from before the recording.</summary>
    private long? LogMicroseconds(DateTime logTime)
    {
        TimeSpan sinceStart = new DateTimeOffset(logTime, _session.StartedAt.Offset) - _session.StartedAt;
        if (sinceStart < -LogLinesLate) return null;
        return Math.Max(0, sinceStart.Ticks / TimeSpan.TicksPerMicrosecond);
    }

    /// <summary>Stops recording and saves everything.</summary>
    public Task StopAsync()
    {
        if (!IsRecording) return Task.CompletedTask;

        // If a stop is already under way, wait for that one.
        return _stopping ??= StopAndSaveAsync();
    }

    private async Task StopAndSaveAsync()
    {
        try
        {
            _stopRequested = true;
            await Task.Run(() =>
            {
                _captureThread!.Join();
                _writerThread!.Join();
            });

            _session.EndedAt = DateTimeOffset.Now;
            // Values can be handled a moment after they arrive, so put events in time order.
            _session.Events = [.. _session.Events.OrderBy(e => e.TimeMicroseconds)];
            _session.Capture = new CaptureStats
            {
                Frames = _frames,
                MissedFrames = _missedFrames,
                DroppedFrames = _droppedFrames,
                AllocatedBytes = _allocatedBytes,
            };
            _session.Performance = new PerformanceStats
            {
                CaptureMicroseconds = _captureTimes.Summarise(),
                AppCpuPercent = CpuPercentSince(_cpuAtStart, Elapsed),
                DisplayHz = _displayHz,
                VRFrames = VRFramesSince(_vrStatsAtStart),
            };
            LastSession = _session;
            await SessionFile.SaveAsync(Path.Combine(FolderPath!, SessionFile.FileName), _session);
        }
        finally
        {
            IsRecording = false;
            _system = null;
        }
    }

    private void CaptureLoop()
    {
        CVRSystem system = _system!;
        var openVRPoses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
        using var timer = new PreciseTimer();
        float secondsSinceVsync = 0;
        ulong vsyncFrame = 0;
        ulong lastVsyncFrame = 0;
        long framesSeen = 0;
        long allocatedAtStart = 0;

        // Nothing in this loop may allocate memory (DESIGN.md R2). AllocatedBytes checks that.
        while (!_stopRequested)
        {
            if (!system.GetTimeSinceLastVsync(ref secondsSinceVsync, ref vsyncFrame) || vsyncFrame == lastVsyncFrame)
            {
                timer.Wait(PollSeconds); // the next frame hasn't started yet
                continue;
            }
            long seenAt = Stopwatch.GetTimestamp();

            // Count allocations from the second frame on: the first calls into SteamVR set themselves up once.
            if (framesSeen == 1) allocatedAtStart = GC.GetAllocatedBytesForCurrentThread();
            framesSeen++;

            if (lastVsyncFrame != 0 && vsyncFrame > lastVsyncFrame + 1)
                _missedFrames += (long)(vsyncFrame - lastVsyncFrame - 1);
            lastVsyncFrame = vsyncFrame;

            // Unpredicted poses (0 seconds ahead), in standing space like VRChat (DESIGN.md §7.1).
            system.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding, 0, openVRPoses);
            long now = Stopwatch.GetTimestamp();
            ulong mask = Volatile.Read(ref _deviceMask);

            if (_ring.TryStartWrite(out Span<DevicePose> poses))
            {
                for (int device = 0; device < FrameRing.MaxDevices; device++)
                {
                    if ((mask & (1UL << device)) != 0) poses[device] = ToDevicePose(openVRPoses[device]);
                }
                long microseconds = Stopwatch.GetElapsedTime(_startTimestamp, now).Ticks / TimeSpan.TicksPerMicrosecond;
                _ring.FinishWrite(new FrameInfo(microseconds, vsyncFrame, secondsSinceVsync, mask));
                _frames++;
            }
            else
            {
                _droppedFrames++;
            }

            TimeSpan work = Stopwatch.GetElapsedTime(seenAt);
            if (framesSeen > 1) _captureTimes.Add(work.Ticks / TimeSpan.TicksPerMicrosecond);

            // Sleep until just before the next frame, then check every half millisecond.
            // Timed from when this frame was seen, because SteamVR's "seconds since vsync"
            // can be negative, and trusting it made capture skip every other frame.
            double untilNextFrame = Volatile.Read(ref _framePeriod) - work.TotalSeconds - EarlyWakeSeconds;
            if (untilNextFrame > 0) timer.Wait(untilNextFrame);
        }

        if (framesSeen > 1) _allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedAtStart;
    }

    private void WriteLoop()
    {
        try
        {
            var file = new PoseFileWriter(_poseStream!);
            bool captureRunning = true;
            while (captureRunning)
            {
                // Check before reading, so frames added just before capture stopped are still saved.
                captureRunning = _captureThread!.IsAlive;

                while (_ring.TryRead(out FrameInfo info, out ReadOnlySpan<DevicePose> poses))
                {
                    file.AddFrame(info, poses);
                    _ring.FinishRead();
                    if (file.BufferedFrames >= FramesPerBlock) file.WriteBlock();
                }
                Volatile.Write(ref _bytesWritten, file.BytesWritten);

                if (captureRunning) Thread.Sleep(100);
            }

            file.WriteBlock();
            Volatile.Write(ref _bytesWritten, file.BytesWritten);
        }
        catch (Exception ex)
        {
            _error = $"Couldn't save the recording. {ex.Message}";

            // Throw away what's left, so the next recording starts with an empty ring.
            while (_captureThread!.IsAlive)
            {
                while (_ring.TryRead(out _, out _)) _ring.FinishRead();
                Thread.Sleep(100);
            }
            while (_ring.TryRead(out _, out _)) _ring.FinishRead();
        }
        finally
        {
            _poseStream!.Dispose();
        }
    }

    private static DevicePose ToDevicePose(in TrackedDevicePose_t pose)
    {
        HmdMatrix34_t m = pose.mDeviceToAbsoluteTracking;
        var rows = new Matrix4x4(m.m0, m.m1, m.m2, m.m3, m.m4, m.m5, m.m6, m.m7, m.m8, m.m9, m.m10, m.m11, 0, 0, 0, 1);
        (Vector3 position, Quaternion rotation) = PoseMath.FromOpenVR(rows);

        return new DevicePose(
            position,
            rotation,
            new Vector3(pose.vVelocity.v0, pose.vVelocity.v1, pose.vVelocity.v2),
            new Vector3(pose.vAngularVelocity.v0, pose.vAngularVelocity.v1, pose.vAngularVelocity.v2),
            (short)pose.eTrackingResult,
            pose.bPoseIsValid,
            pose.bDeviceIsConnected);
    }

    private static ulong MaskOf(IReadOnlyList<TrackedDevice> devices)
    {
        ulong mask = 0;
        foreach (TrackedDevice device in devices) mask |= 1UL << device.Index;
        return mask;
    }

    private static TimeSpan CpuTime()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime;
    }

    /// <summary>CPU use as Task Manager shows it: 100 means every core was busy.</summary>
    private static double CpuPercentSince(TimeSpan cpuAtStart, TimeSpan elapsed)
    {
        double busySeconds = (CpuTime() - cpuAtStart).TotalSeconds;
        double availableSeconds = elapsed.TotalSeconds * Environment.ProcessorCount;
        return availableSeconds > 0 ? Math.Round(100 * busySeconds / availableSeconds, 2) : 0;
    }

    /// <summary>SteamVR's running frame counts for the app in the headset, or null if it has none.</summary>
    private static Compositor_CumulativeStats? ReadVRStats()
    {
        if (OpenVR.Compositor is not { } compositor) return null;

        var stats = new Compositor_CumulativeStats();
        compositor.GetCumulativeStats(ref stats, (uint)Marshal.SizeOf<Compositor_CumulativeStats>());
        return stats.m_nPid == 0 ? null : stats;
    }

    private static VRFrameCounts? VRFramesSince(Compositor_CumulativeStats? atStart)
    {
        // The counts start again if VRChat restarts, so only compare counts from the same run.
        if (atStart is not { } start || ReadVRStats() is not { } end || start.m_nPid != end.m_nPid) return null;

        return new VRFrameCounts(
            (long)end.m_nNumFramePresents - start.m_nNumFramePresents,
            (long)end.m_nNumDroppedFrames - start.m_nNumDroppedFrames,
            (long)end.m_nNumReprojectedFrames - start.m_nNumReprojectedFrames);
    }

    private static double DisplayFrequency(CVRSystem system)
    {
        var error = ETrackedPropertyError.TrackedProp_Success;
        float hertz = system.GetFloatTrackedDeviceProperty(
            OpenVR.k_unTrackedDeviceIndex_Hmd, ETrackedDeviceProperty.Prop_DisplayFrequency_Float, ref error);
        return error == ETrackedPropertyError.TrackedProp_Success && hertz > 0 ? hertz : 90;
    }

    private static string NewSessionFolder()
    {
        string name = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string path = Path.Combine(AppPaths.SessionsFolder, name);
        for (int n = 2; Directory.Exists(path); n++) path = Path.Combine(AppPaths.SessionsFolder, $"{name}_{n}");

        Directory.CreateDirectory(path);
        return path;
    }
}
