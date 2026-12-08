using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Velopack;
using VRCBoxerCoach.Core.Body;
using VRCBoxerCoach.Core.Parity;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Sessions;
using VRCBoxerCoach.Core.Settings;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.Updates;
using VRCBoxerCoach.Core.VRChat;
using VRCBoxerCoach.Recording;
using VRCBoxerCoach.SteamVR;
using VRCBoxerCoach.Updates;
using VRCBoxerCoach.VRChat;

namespace VRCBoxerCoach;

/// <summary>
/// The main window, with Status and Settings tabs.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(4);
    private static readonly TimeSpan OscLookInterval = TimeSpan.FromSeconds(10);

    private readonly UpdateService _updates = new();
    private readonly SteamVRConnection _steamVR = new();
    private readonly SessionRecorder _recorder = new();
    private readonly VRChatLogWatcher _vrchatLog = new();
    private readonly VRChatOsc _osc = new();
    private readonly VRChatOscState _oscState = new();
    private readonly BoxingWorldState _boxingWorld = new();
    private readonly BoxingActivity _activity = new();
    private readonly AutoRecording _autoRecording = new();
    private readonly CancellationTokenSource _closing = new();
    // Twice a second: often enough for the recording timer, light while recording (DESIGN.md §6).
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    // Ten times a second, and only while automatic recording needs it (DESIGN.md §9.1).
    private readonly DispatcherTimer _activityTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
    private AppSettings _settings = new();
    private readonly SemaphoreSlim _savingSettings = new(1, 1);
    private bool _ready;
    private bool _starting;
    private bool _showingSettings;
    private bool _checking;
    private bool _updateReady;
    private bool _ticking;
    private string? _recordingNote;
    private string? _parityNote;
    private string? _worldId;
    private long _lastOscLook;
    private CancellationTokenSource? _updateDownload;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = _updates.CurrentVersion ?? "Development build";
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _statusTimer.Tick += StatusTimer_Tick;
        _statusTimer.Start();
        _activityTimer.Tick += ActivityTimer_Tick;
        _ = _vrchatLog.RunAsync(_closing.Token);
        _ = _osc.RunAsync(_closing.Token);
        _steamVR.Update();
        ShowSteamVR();
        ShowWorld();
        ShowOsc();
        ShowRecording();

        if (!_updates.IsInstalled)
        {
            // Development builds don't touch settings.json, so they can't change
            // the channel of an installed copy on the same PC.
            ShowChannel(UpdateChannel.Stable);
            MainChannelButton.IsEnabled = false;
            BetaChannelButton.IsEnabled = false;
            ChannelNote.Text = "Off in development builds.";
            UpdateText.Text = "Off in development builds.";
            ShowRecordingSettings();
            RecordingSettingsNote.Text = "Not saved in development builds.";
            PlayerHeightNote.Text = "Not saved in development builds.";
            return;
        }

        _settings = await LoadSettingsAsync();
        ShowChannel(_settings.UpdateChannel);
        ShowRecordingSettings();
        _ready = true;

        await CheckForUpdatesAsync();

        using var timer = new PeriodicTimer(UpdateCheckInterval);
        while (await timer.WaitForNextTickAsync())
        {
            await CheckForUpdatesAsync();
        }
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_recorder.IsRecording) return;

        // Save the recording, then close.
        e.Cancel = true;
        await StopRecordingAsync();
        Close();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _statusTimer.Stop();
        _activityTimer.Stop();
        _closing.Cancel();
        _steamVR.Dispose();
    }

    private async void StatusTimer_Tick(object? sender, EventArgs e)
    {
        // A tick can wait for a recording to stop; don't start another meanwhile.
        if (_ticking) return;
        _ticking = true;
        try
        {
            bool changed = _steamVR.Update();
            if (_steamVR.QuitRequested)
            {
                // SteamVR is closing. Stop recording before letting go of it.
                await StopRecordingAsync("SteamVR closed.");
                _steamVR.Disconnect();
            }
            else if (changed)
            {
                _recorder.UpdateDevices(_steamVR.Devices);
            }
            _recorder.UpdateFrameRate();

            // After an error, don't start again by itself straight away.
            if (_recorder.Error is { } error) await StopRecordingAsync(error, pause: true);

            if (changed) ShowSteamVR();
            ShowWorld();
            ShowOsc();
            await RecordAutomaticallyAsync();
            ShowRecording();
        }
        finally
        {
            _ticking = false;
        }
    }

    private void ShowSteamVR()
    {
        SteamVRText.Text = _steamVR.Status;
        VRChatText.Text = _steamVR.IsVRChatRunning ? "Running in VR" : "Not running in VR";
        DevicesText.Text = _steamVR.Devices.Count == 0
            ? "None"
            : string.Join(Environment.NewLine, _steamVR.Devices.Select(d => d.Description));
    }

    private void ShowWorld()
    {
        // The log keeps its last world after VRChat closes, so only trust it while VRChat runs.
        string? world = _steamVR.IsVRChatRunning ? _vrchatLog.WorldId : null;
        if (world != _worldId)
        {
            _worldId = world;
            _recorder.SetWorld(world);
        }

        // The boxing world's lines about the user's ring and punch counts (DESIGN.md §7.3, D41).
        while (_vrchatLog.TryTakeWorldEvent(out BoxingWorldEvent? worldEvent))
        {
            switch (worldEvent)
            {
                case RingEvent ring:
                    _boxingWorld.Apply(ring);
                    _recorder.AddLogEvent(ring.Name, ring.Value, ring.LogTime);
                    break;
                case PunchCountsEvent punches:
                    _recorder.AddWorldPunches(punches.LogTime, punches.Counts);
                    break;
            }
        }

        WorldText.Text = !_steamVR.IsVRChatRunning ? "—"
            : world is null ? "Not in a world"
            : world != VRChatLogReader.BoxingWorldId ? "Another world"
            : _boxingWorld.Description is { } corner ? $"Boxing world · {corner}"
            : "Boxing world";
    }

    /// <summary>What's saved at time 0 of a recording: VRChat's OSC values and the user's ring.</summary>
    private Dictionary<string, string> StartValues()
    {
        var values = new Dictionary<string, string>(_oscState.Values);
        if (_steamVR.IsVRChatRunning)
        {
            foreach ((string name, string value) in _boxingWorld.Values) values[name] = value;
        }
        return values;
    }

    private void ShowOsc()
    {
        bool running = _steamVR.IsVRChatRunning;
        while (_osc.TryTake(out ReceivedValue received))
        {
            if (running && _oscState.Set(received.Address, received.Value) is { } text)
                _recorder.AddEvent(received.Address, text, received.Timestamp);
        }

        if (!running)
        {
            _oscState.Clear();
        }
        else if (_oscState.Values.Count == 0 && Stopwatch.GetElapsedTime(_lastOscLook) > OscLookInterval)
        {
            _lastOscLook = Stopwatch.GetTimestamp();
            _osc.ReadCurrentValues();
        }

        OscText.Text = _osc.Error is { } error ? $"Couldn't start OSC. {error}"
            : !running ? "—"
            : _oscState.Values.Count == 0 ? "Waiting for VRChat. If this stays, turn on OSC in VRChat: Action Menu → Options → OSC → Enabled."
            : DescribeOsc();
    }

    private string DescribeOsc()
    {
        string text = "Connected";
        if (_oscState.TrackingDescription is { } tracking) text += $" · {tracking}";
        if (_oscState.IsAfk) text += " · AFK";
        return text;
    }

    private void ActivityTimer_Tick(object? sender, EventArgs e) =>
        _activity.Add(Seconds(Stopwatch.GetTimestamp()), _steamVR.FastestHandSpeed());

    private static double Seconds(long timestamp) => timestamp / (double)Stopwatch.Frequency;

    private AutoRecordingInput AutoRecordingInput() => new(
        _settings.AutomaticRecording,
        _settings.RecordInAnyWorld,
        _steamVR.IsVRChatRunning,
        _worldId,
        _recorder.IsRecording,
        _activity.IsBoxing,
        _activity.LastBoxingSeconds,
        Seconds(Stopwatch.GetTimestamp()));

    /// <summary>Starts and stops recording by itself, when the user boxes in the boxing world (DESIGN.md §9.1).</summary>
    private async Task RecordAutomaticallyAsync()
    {
        AutoRecordingInput input = AutoRecordingInput();

        // Check the controllers' speed only while it can start or stop a recording.
        bool watch = _autoRecording.ShouldWatch(input);
        if (watch && !_activityTimer.IsEnabled)
        {
            _activityTimer.Start();
        }
        else if (!watch && _activityTimer.IsEnabled)
        {
            _activityTimer.Stop();
            _activity.Clear();
        }

        switch (_autoRecording.Decide(input))
        {
            case AutoRecordingAction.Start:
                await StartRecordingAsync(automatic: true);
                break;
            case AutoRecordingAction.Stop:
                await StopRecordingAsync(_autoRecording.StopReason);
                break;
        }
    }

    private void ShowRecording()
    {
        bool recording = _recorder.IsRecording;
        RecordingText.Text = recording
            ? $"{(_autoRecording.IsAutomatic ? "Recording by itself" : "Recording")} · " +
              $"{_recorder.Elapsed:h\\:mm\\:ss} · {FormatSize(_recorder.BytesWritten)}"
            : $"{AutoRecordingStatus()}\n{_recordingNote} {_parityNote}".Trim();
        RecordButton.Content = recording ? "Stop recording" : "Start recording";
        RecordButton.IsEnabled = recording || _steamVR.Devices.Any(d => d.Kind == DeviceKind.Headset);

        // Nothing may restart the app while recording (DESIGN.md R6).
        RestartButton.Visibility = _updateReady && !recording ? Visibility.Visible : Visibility.Collapsed;
        // Update checks are skipped while recording (DESIGN.md §12).
        CheckNowButton.IsEnabled = _ready && !_checking && !recording;
        SwitchNowButton.IsEnabled = !recording;
    }

    /// <summary>What automatic recording is doing, for the Status tab.</summary>
    private string AutoRecordingStatus()
    {
        if (!_settings.AutomaticRecording) return "Not recording. Automatic recording is off in Settings.";
        if (_autoRecording.IsPaused) return "Not recording. Recording starts by itself again once you've stopped boxing for 3 minutes, or in another world.";
        if (_activityTimer.IsEnabled) return "Waiting for boxing. Recording starts by itself once you box.";
        return _settings.RecordInAnyWorld
            ? "Not recording. Recording starts by itself when you box in VRChat."
            : "Not recording. Recording starts by itself when you box in the boxing world.";
    }

    private async void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        RecordButton.IsEnabled = false;
        if (_recorder.IsRecording)
        {
            await StopRecordingAsync(pause: true);
        }
        else
        {
            await StartRecordingAsync(automatic: false);
        }
        ShowRecording();
    }

    private async Task StartRecordingAsync(bool automatic)
    {
        if (_recorder.IsRecording || _starting || _steamVR.System is not { } system) return;

        _starting = true;
        try
        {
            _updateDownload?.Cancel(); // no update downloads while recording
            await _recorder.StartAsync(
                system, _steamVR.Devices, _worldId, StartValues(), _updates.CurrentVersion ?? "development build");
            _vrchatLog.StartCopyingParityLines(Path.Combine(_recorder.FolderPath!, ParityLog.FileName));
            _autoRecording.Started(automatic, _worldId, Seconds(Stopwatch.GetTimestamp()));
            _recordingNote = null;
            _parityNote = null;
            ShowRounds(null);
            ShowTrackers(null);
        }
        catch (Exception ex)
        {
            _recordingNote = $"Couldn't start recording. {ex.Message}";
            // Don't try again by itself straight away.
            _autoRecording.Stopped(pause: true, _worldId, Seconds(Stopwatch.GetTimestamp()));
        }
        finally
        {
            _starting = false;
        }
    }

    /// <param name="pause">True for the Stop button: automatic recording then waits (D43).</param>
    private async Task StopRecordingAsync(string? reason = null, bool pause = false)
    {
        if (!_recorder.IsRecording) return;
        _autoRecording.Stopped(pause, _worldId, Seconds(Stopwatch.GetTimestamp()));

        try
        {
            await _recorder.StopAsync();
        }
        catch (Exception ex)
        {
            reason = $"Couldn't save the recording. {ex.Message}";
        }
        bool hasParityLines = await _vrchatLog.StopCopyingParityLinesAsync();

        string summary = _recorder.LastSession is { } session ? Summarise(session) : "";
        _recordingNote = reason is null ? summary : $"Recording stopped. {reason} {summary}";
        if (hasParityLines && _recorder.LastSession is { } finished)
        {
            _ = CheckParityAsync(_recorder.FolderPath!, finished);
        }
        if (_recorder.LastSession is { } saved && _recorder.FolderPath is { } folder)
        {
            _ = AnalyseAsync(folder, saved);
        }
        ShowRecording();

        // Catch up on any update check skipped while recording.
        if (_ready) _ = CheckForUpdatesAsync();
    }

    /// <summary>
    /// After a recording in the parity world: compares it with VRChat's own poses and saves
    /// parity-report.md in the session folder (DESIGN.md §7.4, D31). Runs at low priority.
    /// </summary>
    private async Task CheckParityAsync(string folder, SessionInfo session)
    {
        _parityNote = "Checking parity…";
        string note;
        try
        {
            string? report = await RunAtLowPriority("Parity check", () => ParityCheck.RunFolder(folder, session));
            note = report is null ? "" : $"Parity check saved {ParityCheck.ReportFileName}.";
        }
        catch (Exception ex)
        {
            note = $"Couldn't run the parity check. {ex.Message}";
        }

        // Unless a newer recording has started since.
        if (_recorder.FolderPath == folder)
        {
            _parityNote = note;
            ShowRecording();
        }
    }

    /// <summary>
    /// After each recording, at low priority: splits it into rounds and lists them on the Status tab with clock times,
    /// so they can be compared with what the user remembers (DESIGN.md §9.3), and says which tracker is which
    /// body part (§8, D40).
    /// </summary>
    private async Task AnalyseAsync(string folder, SessionInfo session)
    {
        ShowRounds("Finding rounds…");
        string rounds;
        string? trackers;
        try
        {
            List<Round> found = await RunAtLowPriority("Rounds", () => RoundDetection.RunFolder(folder, session));
            rounds = RoundDetection.Describe(found, session.StartedAt.ToLocalTime());
        }
        catch (Exception ex)
        {
            rounds = $"Couldn't find the rounds. {ex.Message}";
        }
        try
        {
            List<BodySetup> setups = await RunAtLowPriority("Calibration", () => Calibration.RunFolder(folder, session));
            trackers = Calibration.Describe(setups);
        }
        catch (Exception ex)
        {
            trackers = $"Couldn't work out which tracker is which. {ex.Message}";
        }

        // Unless a newer recording has started since.
        if (_recorder.FolderPath != folder) return;
        ShowRounds(rounds);
        ShowTrackers(trackers);
    }

    private void ShowTrackers(string? text)
    {
        TrackersText.Text = text ?? "";
        Visibility visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        TrackersLabel.Visibility = visibility;
        TrackersText.Visibility = visibility;
    }

    private void ShowRounds(string? text)
    {
        RoundsText.Text = text ?? "";
        Visibility visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        RoundsLabel.Visibility = visibility;
        RoundsText.Visibility = visibility;
    }

    private static Task<T> RunAtLowPriority<T>(string name, Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(work());
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        })
        { Name = name, IsBackground = true, Priority = ThreadPriority.BelowNormal };
        thread.Start();
        return done.Task;
    }

    private string Summarise(SessionInfo session)
    {
        TimeSpan length = (session.EndedAt ?? session.StartedAt) - session.StartedAt;
        string text = $"Last recording: {length:h\\:mm\\:ss}, {FormatSize(_recorder.BytesWritten)}, " +
                      $"{session.Capture.MissedFrames} frames missed";
        if (session.Capture.DroppedFrames > 0) text += $", {session.Capture.DroppedFrames} frames dropped";
        text += ".";

        int matches = session.WorldPunches.Count;
        if (matches > 0) text += $" The world's punch counts saved for {matches} {(matches == 1 ? "match" : "matches")}.";

        // The avatar's scale (DESIGN.md §8). Shown so it can be checked; M5 uses it.
        bool hasEyeHeight = session.Events.Any(e => e.Name == VRChatOscState.EyeHeight);
        if (hasEyeHeight && _settings.PlayerHeightCm is { } playerHeight)
        {
            long end = (long)length.TotalMicroseconds;
            if (AvatarScale.Describe(AvatarScale.Stretches(session.Events, playerHeight, end)) is { } scale) text += $" {scale}";
        }
        else if (hasEyeHeight)
        {
            text += " Enter your Player Height in Settings to see the avatar's scale.";
        }

        if (session.Performance is { } performance)
        {
            text += $" App CPU {performance.AppCpuPercent:0.0}%.";
            // Wireless headsets smooth late frames themselves, so SteamVR's dropped count stays near 0 there.
            if (performance.VRFrames is { Presented: > 0 } vr && length.TotalSeconds > 0)
                text += $" VRChat averaged {vr.Presented / length.TotalSeconds:0} fps.";
        }
        return text;
    }

    private void OpenRecordings_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.SessionsFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppPaths.SessionsFolder}\"") { UseShellExecute = true });
    }

    private static string FormatSize(long bytes) =>
        bytes < 1024 * 1024 ? $"{bytes / 1024.0:0} KB" : $"{bytes / (1024.0 * 1024):0.0} MB";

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

    private void ShowRecordingSettings()
    {
        _showingSettings = true;
        AutomaticRecordingBox.IsChecked = _settings.AutomaticRecording;
        AnyWorldBox.IsChecked = _settings.RecordInAnyWorld;
        AnyWorldBox.IsEnabled = _settings.AutomaticRecording;
        PlayerHeightBox.Text = _settings.PlayerHeightCm is { } height ? height.ToString("0.#", CultureInfo.CurrentCulture) : "";
        _showingSettings = false;
    }

    /// <summary>One save at a time, so quick changes can't write the file at once.</summary>
    private async Task SaveSettingsAsync()
    {
        await _savingSettings.WaitAsync();
        try
        {
            await SettingsFile.SaveAsync(AppPaths.SettingsPath, _settings);
        }
        finally
        {
            _savingSettings.Release();
        }
    }

    private async void PlayerHeight_Changed(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_showingSettings) return;

        string text = PlayerHeightBox.Text.Trim();
        double? height = null;
        if (text.Length > 0)
        {
            if (!TryReadNumber(text, out double centimetres) || !AvatarScale.IsValidPlayerHeight(centimetres))
            {
                PlayerHeightNote.Text = $"Enter your Player Height in centimetres, from {AvatarScale.ShortestPlayerHeightCm} to {AvatarScale.TallestPlayerHeightCm}.";
                return;
            }
            height = centimetres;
        }

        _settings.PlayerHeightCm = height;
        if (!_ready)
        {
            PlayerHeightNote.Text = "Not saved in development builds.";
            return;
        }

        try
        {
            await SaveSettingsAsync();
            PlayerHeightNote.Text = "Saved.";
        }
        catch (Exception ex)
        {
            PlayerHeightNote.Text = $"Couldn't save the setting. {ex.Message}";
        }
    }

    private static bool TryReadNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private async void RecordingSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_showingSettings) return;

        _settings.AutomaticRecording = AutomaticRecordingBox.IsChecked == true;
        _settings.RecordInAnyWorld = AnyWorldBox.IsChecked == true;
        AnyWorldBox.IsEnabled = _settings.AutomaticRecording;
        ShowRecording();
        if (!_ready) return; // development builds don't save settings

        try
        {
            await SaveSettingsAsync();
            RecordingSettingsNote.Text = "Saved.";
        }
        catch (Exception ex)
        {
            RecordingSettingsNote.Text = $"Couldn't save the setting. {ex.Message}";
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
            await SaveSettingsAsync();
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
        if (_recorder.IsRecording) return;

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
        SwitchNowButton.IsEnabled = !_recorder.IsRecording;
    }

    private async Task CheckForUpdatesAsync()
    {
        // Velopack allows one update operation at a time.
        // While recording, downloads wait for the next check, so they can't slow capture down.
        if (_checking || _recorder.IsRecording) return;
        _checking = true;

        UpdateText.Text = "Checking for updates…";
        _updateReady = false;
        ShowRecording();
        using var download = new CancellationTokenSource();
        _updateDownload = download;
        try
        {
            // Off the UI thread, because preparing a download can take a while.
            string channel = _settings.UpdateChannel;
            var downloaded = await Task.Run(() => _updates.DownloadLatestAsync(channel, download.Token));
            var ready = downloaded ?? _updates.PendingUpdate;

            UpdateText.Text = ready is null
                ? $"Up to date. Checked at {DateTime.Now:t}."
                : $"Version {ready.Version} is ready. It installs the next time you start the app, or restart now.";
            _updateReady = ready is not null;
        }
        catch (OperationCanceledException)
        {
            UpdateText.Text = "Update paused while recording. It carries on when you stop.";
        }
        catch (Exception ex)
        {
            UpdateText.Text = $"Couldn't check for updates. {ex.Message}";
        }
        finally
        {
            _updateDownload = null;
            _checking = false;
            ShowRecording();
        }
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesAsync();

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        if (_recorder.IsRecording) return;

        try
        {
            if (!_updates.RestartToInstallUpdate())
            {
                UpdateText.Text = "No update is waiting.";
                _updateReady = false;
                ShowRecording();
            }
        }
        catch (Exception ex)
        {
            UpdateText.Text = $"Couldn't restart. {ex.Message}";
        }
    }
}
