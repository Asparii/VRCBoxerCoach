using System.Text.Json;
using VRCBoxerCoach.Core.Settings;

namespace VRCBoxerCoach.Core.Tests;

public sealed class SettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "VRCBoxerCoachTests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Load_returns_null_when_nothing_is_saved()
    {
        Assert.Null(await SettingsFile.LoadAsync(SettingsPath));
    }

    [Fact]
    public async Task Save_then_load_keeps_the_channel()
    {
        await SettingsFile.SaveAsync(SettingsPath, new AppSettings { UpdateChannel = "beta" });

        AppSettings? loaded = await SettingsFile.LoadAsync(SettingsPath);

        Assert.Equal("beta", loaded?.UpdateChannel);
    }

    [Fact]
    public async Task Save_replaces_the_old_file_and_leaves_no_temporary_file()
    {
        await SettingsFile.SaveAsync(SettingsPath, new AppSettings { UpdateChannel = "beta" });
        await SettingsFile.SaveAsync(SettingsPath, new AppSettings { UpdateChannel = "stable" });

        Assert.Equal("stable", (await SettingsFile.LoadAsync(SettingsPath))?.UpdateChannel);
        Assert.Equal(["settings.json"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("""{ "updateChannel": "Beta" }""", "beta")]
    [InlineData("""{ "updateChannel": "nightly" }""", "stable")]
    [InlineData("""{ }""", "stable")]
    public async Task Load_always_gives_a_known_channel(string json, string expected)
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(SettingsPath, json, TestContext.Current.CancellationToken);

        Assert.Equal(expected, (await SettingsFile.LoadAsync(SettingsPath))?.UpdateChannel);
    }

    [Fact]
    public async Task Save_then_load_keeps_the_recording_settings()
    {
        await SettingsFile.SaveAsync(SettingsPath, new AppSettings { AutomaticRecording = false, RecordInAnyWorld = true });

        AppSettings? loaded = await SettingsFile.LoadAsync(SettingsPath);

        Assert.False(loaded?.AutomaticRecording);
        Assert.True(loaded?.RecordInAnyWorld);
    }

    [Fact]
    public async Task An_older_settings_file_records_by_itself_in_the_boxing_world_only()
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(SettingsPath, """{ "updateChannel": "beta" }""", TestContext.Current.CancellationToken);

        AppSettings? loaded = await SettingsFile.LoadAsync(SettingsPath);

        Assert.True(loaded?.AutomaticRecording);
        Assert.False(loaded?.RecordInAnyWorld);
    }

    [Fact]
    public async Task Save_then_load_keeps_the_player_height()
    {
        await SettingsFile.SaveAsync(SettingsPath, new AppSettings { PlayerHeightCm = 185.5 });

        Assert.Equal(185.5, (await SettingsFile.LoadAsync(SettingsPath))?.PlayerHeightCm);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "playerHeightCm": null }""")]
    [InlineData("""{ "playerHeightCm": 1.85 }""")]
    [InlineData("""{ "playerHeightCm": 18500 }""")]
    public async Task A_missing_or_impossible_player_height_loads_as_none(string json)
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(SettingsPath, json, TestContext.Current.CancellationToken);

        Assert.Null((await SettingsFile.LoadAsync(SettingsPath))?.PlayerHeightCm);
    }

    [Fact]
    public async Task Load_throws_when_the_file_is_damaged()
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(SettingsPath, "{ not json", TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<JsonException>(() => SettingsFile.LoadAsync(SettingsPath));
    }
}
