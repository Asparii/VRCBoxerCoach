using System.Windows;
using System.Windows.Threading;
using Velopack;
using VRCBoxerCoach.Core.Settings;
using VRCBoxerCoach.Core.Updates;
using VRCBoxerCoach.SteamVR;
using VRCBoxerCoach.Updates;

namespace VRCBoxerCoach;

/// <summary>
/// The main window, with Status and Settings tabs.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(4);

    private readonly UpdateService _updates = new();
    private readonly SteamVRConnection _steamVR = new();
    private readonly DispatcherTimer _steamVRTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private AppSettings _settings = new();
    private bool _ready;
    private bool _checking;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = _updates.CurrentVersion ?? "Development build";
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _steamVRTimer.Tick += (_, _) => { if (_steamVR.Update()) ShowSteamVR(); };
        _steamVRTimer.Start();
        _steamVR.Update();
        ShowSteamVR();

        if (!_updates.IsInstalled)
        {
            // Development builds don't touch settings.json, so they can't change
            // the channel of an installed copy on the same PC.
            ShowChannel(UpdateChannel.Stable);
            MainChannelButton.IsEnabled = false;
            BetaChannelButton.IsEnabled = false;
            ChannelNote.Text = "Off in development builds.";
            UpdateText.Text = "Off in development builds.";
            return;
        }

        _settings = await LoadSettingsAsync();
        ShowChannel(_settings.UpdateChannel);
        _ready = true;

        await CheckForUpdatesAsync();

        using var timer = new PeriodicTimer(UpdateCheckInterval);
        while (await timer.WaitForNextTickAsync())
        {
            await CheckForUpdatesAsync();
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _steamVRTimer.Stop();
        _steamVR.Dispose();
    }

    private void ShowSteamVR()
    {
        SteamVRText.Text = _steamVR.Status;
        VRChatText.Text = _steamVR.IsVRChatRunning ? "Running in VR" : "Not running in VR";
        DevicesText.Text = _steamVR.Devices.Count == 0
            ? "None"
            : string.Join(Environment.NewLine, _steamVR.Devices.Select(d => d.Description));
    }

    private async Task<AppSettings> LoadSettingsAsync()
    {
        try
        {
            AppSettings? saved = await SettingsFile.LoadAsync(AppPaths.SettingsPath);
            if (saved is not null) return saved;

            // First run: start on the installer's channel and save it straight away.
            // An update can change the installed channel, but it mustn't change the user's choice.
            var settings = new AppSettings { UpdateChannel = _updates.InstalledChannel };
            await SettingsFile.SaveAsync(AppPaths.SettingsPath, settings);
            return settings;
        }
        catch (Exception)
        {
            // A damaged settings file is left alone. This run uses the installer's channel.
            return new AppSettings { UpdateChannel = _updates.InstalledChannel };
        }
    }

    private void ShowChannel(string channel)
    {
        MainChannelButton.IsChecked = channel == UpdateChannel.Stable;
        BetaChannelButton.IsChecked = channel == UpdateChannel.Beta;
        ChannelText.Text = UpdateChannel.DisplayName(channel);
    }

    private async void Channel_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        string channel = BetaChannelButton.IsChecked == true ? UpdateChannel.Beta : UpdateChannel.Stable;
        if (channel == _settings.UpdateChannel) return;

        _settings.UpdateChannel = channel;
        ChannelText.Text = UpdateChannel.DisplayName(channel);
        SwitchNowButton.Visibility = Visibility.Collapsed;

        try
        {
            await SettingsFile.SaveAsync(AppPaths.SettingsPath, _settings);
            ChannelNote.Text = "Saved.";
        }
        catch (Exception ex)
        {
            ChannelNote.Text = $"Couldn't save the setting. {ex.Message}";
            return;
        }

        if (channel == UpdateChannel.Stable)
        {
            await OfferSwitchNowAsync();
        }

        await CheckForUpdatesAsync();
    }

    /// <summary>
    /// After choosing Main: if Main's newest version isn't newer than this one, the user can
    /// wait for Main to catch up (do nothing) or switch to Main's version now.
    /// </summary>
    private async Task OfferSwitchNowAsync()
    {
        try
        {
            UpdateInfo? main = await Task.Run(() => _updates.CheckStableAsync());
            if (main is { IsDowngrade: true })
            {
                ChannelNote.Text =
                    $"Saved. You're on {_updates.CurrentVersion}, and Main's newest version is {main.TargetFullRelease.Version}. " +
                    "You'll stay on this version until Main has a newer one, or you can switch to Main's version now. " +
                    "The app restarts when you switch.";
                SwitchNowButton.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            ChannelNote.Text = $"Saved. Couldn't check Main's version. {ex.Message}";
        }
    }

    private async void SwitchNow_Click(object sender, RoutedEventArgs e)
    {
        SwitchNowButton.IsEnabled = false;
        ChannelNote.Text = "Downloading Main's version. The app restarts when it's ready.";
        try
        {
            if (!await Task.Run(() => _updates.SwitchToStableNowAsync()))
            {
                ChannelNote.Text = "Main has no version to switch to yet.";
            }
        }
        catch (Exception ex)
        {
            ChannelNote.Text = $"Couldn't switch. {ex.Message}";
        }
        SwitchNowButton.IsEnabled = true;
    }

    private async Task CheckForUpdatesAsync()
    {
        // Velopack allows one update operation at a time.
        if (_checking) return;
        _checking = true;

        UpdateText.Text = "Checking for updates…";
        RestartButton.Visibility = Visibility.Collapsed;
        try
        {
            // Off the UI thread, because preparing a download can take a while.
            string channel = _settings.UpdateChannel;
            var downloaded = await Task.Run(() => _updates.DownloadLatestAsync(channel));
            var ready = downloaded ?? _updates.PendingUpdate;

            UpdateText.Text = ready is null
                ? "Up to date."
                : $"Version {ready.Version} is ready. It installs the next time you start the app, or restart now.";
            RestartButton.Visibility = ready is null ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception ex)
        {
            UpdateText.Text = $"Couldn't check for updates. {ex.Message}";
        }
        finally
        {
            _checking = false;
        }
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_updates.RestartToInstallUpdate())
            {
                UpdateText.Text = "No update is waiting.";
                RestartButton.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception ex)
        {
            UpdateText.Text = $"Couldn't restart. {ex.Message}";
        }
    }
}
