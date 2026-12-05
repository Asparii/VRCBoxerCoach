using Velopack;
using Velopack.Locators;
using Velopack.Sources;
using VRCBoxerCoach.Core.Updates;

namespace VRCBoxerCoach.Updates;

/// <summary>
/// Self-update from GitHub Releases on the user's chosen channel ("stable" or "beta").
/// </summary>
/// <remarks>
/// Updates download in the background and install the next time the app starts,
/// so a VR session is never interrupted (DESIGN.md R6).
/// Checks are anonymous. GitHub allows 60 requests per hour per IP, so check at startup
/// and every few hours, not every minute.
/// </remarks>
public sealed class UpdateService
{
    private const string RepoUrl = "https://github.com/Asparii/VRCBoxerCoach";

    private static UpdateManager Manager(string channel, bool allowDowngrade = false) =>
        new(new GithubSource(RepoUrl, accessToken: null, prerelease: channel == UpdateChannel.Beta),
            new UpdateOptions { ExplicitChannel = channel, AllowVersionDowngrade = allowDowngrade });

    /// <summary>False when running from the IDE (not installed with Setup.exe). Skip update checks then.</summary>
    public bool IsInstalled => Manager(UpdateChannel.Stable).IsInstalled;

    /// <summary>The installed version, e.g. "1.5.0-beta.3".</summary>
    public string? CurrentVersion => Manager(UpdateChannel.Stable).CurrentVersion?.ToString();

    /// <summary>
    /// The channel of the installer the user ran. Use it as the default value of the
    /// channel setting on first run, then always pass the saved setting.
    /// </summary>
    public string InstalledChannel =>
        UpdateChannel.Normalize(VelopackLocator.IsCurrentSet ? VelopackLocator.Current.Channel : null);

    /// <summary>A downloaded update that will be installed on the next start, if any.</summary>
    public VelopackAsset? PendingUpdate => Manager(UpdateChannel.Stable).UpdatePendingRestart;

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

        if (channel == UpdateChannel.Beta)
        {
            UpdateManager stableManager = Manager(UpdateChannel.Stable);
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
    /// The newest stable release, compared with the installed version. <see cref="UpdateInfo.IsDowngrade"/>
    /// is true when it isn't newer. Null if there's no stable release, or the app is already on it.
    /// </summary>
    public async Task<UpdateInfo?> CheckStableAsync()
    {
        UpdateManager manager = Manager(UpdateChannel.Stable, allowDowngrade: true);
        return manager.IsInstalled ? await manager.CheckForUpdatesAsync() : null;
    }

    /// <summary>
    /// Beta to stable when the latest stable is older than the installed beta: installs that
    /// stable release now and restarts the app. Only call this from an explicit user choice
    /// ("Switch now"). The alternative, "wait until stable catches up", is just saving the
    /// setting as stable and letting <see cref="DownloadLatestAsync"/> run as normal.
    /// Returns false if there's no stable release to switch to.
    /// </summary>
    public async Task<bool> SwitchToStableNowAsync(CancellationToken cancel = default)
    {
        UpdateManager manager = Manager(UpdateChannel.Stable, allowDowngrade: true);
        if (!manager.IsInstalled) return false;

        UpdateInfo? update = await manager.CheckForUpdatesAsync();
        if (update is null) return false;

        await manager.DownloadUpdatesAsync(update, progress: null, cancelToken: cancel);
        manager.ApplyUpdatesAndRestart(update.TargetFullRelease, restartArgs: null); // exits the app
        return true;
    }

    /// <summary>
    /// Installs the downloaded update now and restarts the app. Only call this from an explicit
    /// user choice ("Restart now"). Returns false if no update is waiting.
    /// </summary>
    public bool RestartToInstallUpdate()
    {
        UpdateManager manager = Manager(UpdateChannel.Stable);
        VelopackAsset? pending = manager.UpdatePendingRestart;
        if (pending is null) return false;

        manager.ApplyUpdatesAndRestart(pending, restartArgs: null); // exits the app
        return true;
    }
}
