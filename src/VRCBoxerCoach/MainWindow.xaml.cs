using System.Windows;
using VRCBoxerCoach.Core.Updates;
using VRCBoxerCoach.Updates;

namespace VRCBoxerCoach;

/// <summary>
/// The Status window: version, update channel and update state.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(4);

    private readonly UpdateService _updates = new();
    private readonly string _channel;

    public MainWindow()
    {
        InitializeComponent();

        _channel = _updates.InstalledChannel;
        VersionText.Text = _updates.CurrentVersion ?? "Development build";
        ChannelText.Text = UpdateChannel.DisplayName(_channel);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_updates.IsInstalled)
        {
            UpdateText.Text = "Off in development builds.";
            return;
        }

        await CheckForUpdatesAsync();

        using var timer = new PeriodicTimer(UpdateCheckInterval);
        while (await timer.WaitForNextTickAsync())
        {
            await CheckForUpdatesAsync();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        UpdateText.Text = "Checking for updates…";
        try
        {
            // Off the UI thread, because preparing a download can take a while.
            var downloaded = await Task.Run(() => _updates.DownloadLatestAsync(_channel));
            var ready = downloaded ?? _updates.PendingUpdate;

            UpdateText.Text = ready is null
                ? "Up to date."
                : $"Version {ready.Version} is ready. It installs the next time you start the app.";
        }
        catch (Exception ex)
        {
            UpdateText.Text = $"Couldn't check for updates. {ex.Message}";
        }
    }
}
