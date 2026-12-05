using Velopack;
using Velopack.Sources;

namespace VRCBoxerCoach.Updates;

/// <summary>
/// Self-update from GitHub Releases on the user's chosen channel ("stable" or "beta").
/// </summary>
/// <remarks>
/// Updates download in the background. Velopack installs a downloaded update automatically
/// the next time the app starts, so a VR session is never interrupted (DESIGN.md R6).
/// Checks are anonymous: GitHub allows 60 API requests per hour per IP, so check at startup
/// and every few hours, not every minute.
/// Starter draft written before the project existed: not yet compiled (make it build in M0).
/// </remarks>
public sealed class UpdateService
{
    public const string Stable = "stable";
    public const string Beta = "beta";

    private const string RepoUrl = "https://github.com/Asparii/VRCBoxerCoach";

    private static UpdateManager Manager(string channel, bool allowDowngrade = false) =>
        new(new GithubSource(RepoUrl, accessToken: null, prerelease: channel == Beta),
            new UpdateOptions { ExplicitChannel = channel, AllowVersionDowngrade = allowDowngrade });

    /// <summary>False when running from the IDE (not installed with Setup.exe). Skip update checks then.</summary>
    public bool IsInstalled => Manager(Stable).IsInstalled;

    /// <summary>The installed version, e.g. "1.5.0-beta.3".</summary>
    public string? CurrentVersion => Manager(Stable).CurrentVersion?.ToString();

    /// <summary>
    /// The channel of the installer the user ran. Use it as the default value of the
    /// channel setting on first run, then always pass the saved setting.
    /// </summary>
    public string InstalledChannel => new UpdateManager(new GithubSource(RepoUrl, null, false)).DefaultChannel;

    /// <summary>A downloaded update that will be installed on the next start, if any.</summary>
    public VelopackAsset? PendingUpdate => Manager(Stable).UpdatePendingRestart;

    /// <summary>
    /// Finds and downloads the newest update for <paramref name="channel"/>.
    /// Beta users also follow stable, so they're never left on a beta older than the latest stable.
    /// Returns the downloaded release, or null if already up to date.
    /// </summary>
    public async Task<VelopackAsset?> DownloadLatestAsync(string channel, CancellationToken cancel = default)
    {
        UpdateManager manager = Manager(channel);
        if (!manager.IsInstalled) return null;

        UpdateInfo? update = await manager.CheckForUpdatesAsync();

        if (channel == Beta)
        {
            UpdateManager stableManager = Manager(Stable);
            UpdateInfo? stable = await stableManager.CheckForUpdatesAsync();
            if (stable is not null &&
                (update is null || stable.TargetFullRelease.Version.CompareTo(update.TargetFullRelease.Version) > 0))
            {
                (manager, update) = (stableManager, stable);
            }
        }

        if (update is null) return null;

        await manager.DownloadUpdatesAsync(update, progress: null, cancelToken: cancel);
        return update.TargetFullRelease;
    }

    /// <summary>
    /// Beta to stable when the latest stable is older than the installed beta: installs that
    /// stable release now and restarts the app. Only call this from an explicit user choice
    /// ("Switch now"). The alternative, "wait until stable catches up", is just saving the
    /// setting as stable and letting <see cref="DownloadLatestAsync"/> run as normal.
    /// </summary>
    public async Task SwitchToStableNowAsync(CancellationToken cancel = default)
    {
        UpdateManager manager = Manager(Stable, allowDowngrade: true);
        if (!manager.IsInstalled) return;

        UpdateInfo? update = await manager.CheckForUpdatesAsync();
        if (update is null) return;

        await manager.DownloadUpdatesAsync(update, progress: null, cancelToken: cancel);
        manager.ApplyUpdatesAndRestart(update.TargetFullRelease, restartArgs: null); // exits the app
    }
}
