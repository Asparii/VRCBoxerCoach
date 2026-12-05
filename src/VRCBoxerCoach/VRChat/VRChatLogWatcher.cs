using System.IO;
using System.Text;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.VRChat;

/// <summary>
/// Reads new text from VRChat's newest log file once a second, off the UI thread.
/// The file is opened in shared mode, so VRChat is never blocked (DESIGN.md §7.3).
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

    /// <summary>The world in VRChat's newest log, or null. Only meaningful while VRChat is running.</summary>
    public string? WorldId => _worldId;

    /// <summary>Watches the log on a background thread until cancelled.</summary>
    public Task RunAsync(CancellationToken cancel) => Task.Run(() => WatchAsync(cancel), cancel);

    private async Task WatchAsync(CancellationToken cancel)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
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
        }
        while (await timer.WaitForNextTickAsync(cancel));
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
    }

    private void StartOver()
    {
        _position = 0;
        _reader = new VRChatLogReader();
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
