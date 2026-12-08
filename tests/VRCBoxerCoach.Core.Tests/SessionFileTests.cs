using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;

namespace VRCBoxerCoach.Core.Tests;

public sealed class SessionFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "VRCBoxerCoachTests", Guid.NewGuid().ToString("N"));

    public SessionFileTests() => Directory.CreateDirectory(_folder);

    private string SessionPath => Path.Combine(_folder, SessionFile.FileName);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Save_then_load_keeps_everything()
    {
        var info = new SessionInfo
        {
            AppVersion = "1.1.0-beta.3",
            StartedAt = new DateTimeOffset(2026, 12, 5, 20, 15, 0, TimeSpan.Zero),
            EndedAt = new DateTimeOffset(2026, 12, 5, 20, 45, 0, TimeSpan.Zero),
            Devices = [new TrackedDevice(1, DeviceKind.Controller, Hand.Left, "Knuckles Left", "lighthouse")],
            WorldId = "wrld_056ab5d5-e054-4ea7-ad85-dedc734ed7b5",
            Events = [new SessionEvent(1_500_000, "world", "wrld_056ab5d5-e054-4ea7-ad85-dedc734ed7b5"), new SessionEvent(2_000_000, "ring", "1 blue")],
            WorldPunches = [new WorldPunchCounts(160_000_000, new() { ["HeadHit"] = 2, ["Guard"] = 36 })],
            Capture = new CaptureStats { Frames = 216_000, MissedFrames = 3, DroppedFrames = 0, AllocatedBytes = 0 },
            Performance = new PerformanceStats
            {
                CaptureMicroseconds = new TimingSummary(40, 120, 900),
                AppCpuPercent = 0.4,
                DisplayHz = 72,
                VRFrames = new VRFrameCounts(216_000, 12, 30),
            },
        };

        await SessionFile.SaveAsync(SessionPath, info);
        SessionInfo loaded = await SessionFile.LoadAsync(SessionPath);

        Assert.Equal(info.StartedAt, loaded.StartedAt);
        Assert.Equal(info.EndedAt, loaded.EndedAt);
        Assert.Equal(info.Devices, loaded.Devices);
        Assert.Equal(info.WorldId, loaded.WorldId);
        Assert.Equal(info.Events, loaded.Events);
        WorldPunchCounts punches = Assert.Single(loaded.WorldPunches);
        Assert.Equal(160_000_000, punches.TimeMicroseconds);
        Assert.Equal(info.WorldPunches[0].Counts, punches.Counts);
        Assert.Equal(3, loaded.Capture.MissedFrames);
        Assert.Equal(new TimingSummary(40, 120, 900), loaded.Performance?.CaptureMicroseconds);
        Assert.Equal(new VRFrameCounts(216_000, 12, 30), loaded.Performance?.VRFrames);
        Assert.Equal(72, loaded.Performance?.DisplayHz);
        Assert.Equal(["session.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task An_older_session_without_performance_numbers_still_loads()
    {
        await File.WriteAllTextAsync(SessionPath,
            """{ "formatVersion": 1, "capture": { "frames": 10 } }""",
            TestContext.Current.CancellationToken);

        SessionInfo loaded = await SessionFile.LoadAsync(SessionPath);

        Assert.Equal(10, loaded.Capture.Frames);
        Assert.Null(loaded.Performance);
        Assert.Empty(loaded.WorldPunches);
    }

    [Fact]
    public async Task Punch_counts_keep_the_worlds_category_names()
    {
        var info = new SessionInfo { WorldPunches = [new WorldPunchCounts(0, new() { ["HeadCriticalMega"] = 1 })] };

        await SessionFile.SaveAsync(SessionPath, info);
        string json = await File.ReadAllTextAsync(SessionPath, TestContext.Current.CancellationToken);

        Assert.Contains("\"worldPunches\"", json);
        Assert.Contains("\"HeadCriticalMega\": 1", json);
    }

    [Fact]
    public async Task Device_kinds_are_saved_as_words()
    {
        var info = new SessionInfo { Devices = [new TrackedDevice(0, DeviceKind.Headset, Hand.None, "Index", "lighthouse")] };

        await SessionFile.SaveAsync(SessionPath, info);
        string json = await File.ReadAllTextAsync(SessionPath, TestContext.Current.CancellationToken);

        Assert.Contains("\"kind\": \"headset\"", json);
        Assert.DoesNotContain("description", json);
    }

    [Fact]
    public async Task A_session_closed_without_stopping_still_loads()
    {
        await File.WriteAllTextAsync(SessionPath,
            """{ "formatVersion": 1, "appVersion": "1.1.0", "startedAt": "2026-12-05T20:15:00+00:00" }""",
            TestContext.Current.CancellationToken);

        SessionInfo loaded = await SessionFile.LoadAsync(SessionPath);

        Assert.Null(loaded.EndedAt);
        Assert.Empty(loaded.Devices);
        Assert.Empty(loaded.Events);
    }

    [Fact]
    public async Task A_session_from_a_newer_app_is_refused()
    {
        await File.WriteAllTextAsync(SessionPath, """{ "formatVersion": 99 }""", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<NotSupportedException>(() => SessionFile.LoadAsync(SessionPath));
    }
}
