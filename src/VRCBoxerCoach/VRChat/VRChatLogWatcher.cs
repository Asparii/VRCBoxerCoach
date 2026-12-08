using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.VRChat;

/// <summary>
/// Reads new text from VRChat's newest log file once a second, off the UI thread.
/// The file is opened in shared mode, so VRChat is never blocked (DESIGN.md §7.3).
/// While recording, it also copies the parity world's lines into the session folder (D32).
/// The boxing world's events about the user's ring are passed on to the UI thread (D41).
/// </summary>
public sealed class VRChatLogWatcher
{
    private static readonly string LogFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "VRChat", "VRChat");

    private readonly char[] _chunk = new char[16 * 1024];
    private VRChatLogReader _reader = new();
    private string? _path;
    private long _position;
    private volatile string? _worldId;
    private readonly ConcurrentQueue<BoxingWorldEvent> _worldEvents = new();

    // Requests from the UI thread, picked up by the watcher thread. Only the watcher thread writes the file.
    private readonly Lock _gate = new();
    private string? _copyRequest;
    private TaskCompletionSource<bool>? _stopRequest;
    private StreamWriter? _parityLines;
    private string? _parityPath;

    /// <summary>The world in VRChat's newest log, or null. Only meaningful while VRChat is running.</summary>
    public string? WorldId => _worldId;

    /// <summary>The boxing world's next event about the user's ring, oldest first (DESIGN.md §7.3).</summary>
    public bool TryTakeWorldEvent([NotNullWhen(true)] out BoxingWorldEvent? worldEvent) =>
        _worldEvents.TryDequeue(out worldEvent);

    /// <summary>Watches the log on a background thread until cancelled.</summary>
    public Task RunAsync(CancellationToken cancel) => Task.Run(() => WatchAsync(cancel), cancel);

    /// <summary>
    /// Copies the parity world's lines into a file from the next read on (DESIGN.md §7.4).
    /// That can include up to a second of lines from before the call; the parity check only uses the recording's time.
    /// </summary>
    public void StartCopyingParityLines(string path)
    {
        lock (_gate) _copyRequest = path;
    }

    /// <summary>
    /// Copies what VRChat has written so far, then stops copying. Takes up to a second.
    /// Returns true if the file has parity lines. An empty file is deleted.
    /// </summary>
    public Task<bool> StopCopyingParityLinesAsync()
    {
        lock (_gate)
        {
            _copyRequest = null;
            if (_parityLines is null) return Task.FromResult(false);

            _stopRequest ??= new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _stopRequest.Task;
        }
    }

    private async Task WatchAsync(CancellationToken cancel)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                try
                {
                    ReadNewText();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The file is busy or gone for a moment. Try again next second.
                }

                // Stop before start, so a new recording never gets the last one's lines.
                StopCopyingIfAsked();
                StartCopyingIfAsked();
            }
            while (await timer.WaitForNextTickAsync(cancel));
        }
        finally
        {
            lock (_gate)
            {
                bool copied = CloseParityLines();
                _stopRequest?.TrySetResult(copied);
                _stopRequest = null;
            }
        }
    }

    private void StartCopyingIfAsked()
    {
        lock (_gate)
        {
            if (_copyRequest is not { } path) return;
            _copyRequest = null;

            CloseParityLines();
            try
            {
                _parityLines = new StreamWriter(path, append: false, new UTF8Encoding(false));
                _parityPath = path;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Without the file there's just no parity check for this recording.
            }
            _reader.ParityLines = _parityLines;
        }
    }

    private void StopCopyingIfAsked()
    {
        lock (_gate)
        {
            if (_stopRequest is not { } stop) return;
            _stopRequest = null;
            stop.SetResult(CloseParityLines());
        }
    }

    /// <summary>Returns true if the file has any lines. An empty one is deleted.</summary>
    private bool CloseParityLines()
    {
        if (_parityLines is not { } writer) return false;

        _reader.ParityLines = _parityLines = null;
        try
        {
            writer.Flush();
            bool any = writer.BaseStream.Length > 0;
            writer.Dispose();
            if (!any) File.Delete(_parityPath!);
            return any;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void ReadNewText()
    {
        string? newest = NewestLogFile();
        if (newest is null) return;

        if (newest != _path)
        {
            // VRChat started again and made a new file.
            _path = newest;
            StartOver();
        }

        using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < _position) StartOver();
        if (stream.Length == _position) return;

        stream.Position = _position;
        using (var text = new StreamReader(stream, Encoding.UTF8, false, 64 * 1024, leaveOpen: true))
        {
            int count;
            while ((count = text.Read(_chunk, 0, _chunk.Length)) > 0) _reader.ReadText(_chunk.AsSpan(0, count));
        }
        _position = stream.Position;
        _worldId = _reader.WorldId;
        foreach (BoxingWorldEvent worldEvent in _reader.BoxingWorld.TakeEvents()) _worldEvents.Enqueue(worldEvent);
    }

    private void StartOver()
    {
        // A new file means VRChat started again, so the user isn't in a ring any more.
        if (_reader.BoxingWorld.IsInRing) _worldEvents.Enqueue(new RingEvent(DateTime.Now, BoxingWorldReader.RingName, ""));

        _position = 0;
        _reader = new VRChatLogReader { ParityLines = _parityLines };
        _worldId = null;
    }

    private static string? NewestLogFile()
    {
        if (!Directory.Exists(LogFolder)) return null;

        return new DirectoryInfo(LogFolder)
            .EnumerateFiles("output_log_*.txt")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
    }
}
