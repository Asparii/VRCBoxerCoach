using System.Buffers;
using System.Text;
using VRCBoxerCoach.Core.Parity;

namespace VRCBoxerCoach.Core.VRChat;

/// <summary>
/// Follows world joins and leaves in VRChat's log, and the boxing world's own lines about the user's ring (DESIGN.md §7.3).
/// Only the world ID and the ring's numbers are kept. Log lines contain other players' names, so they're never stored.
/// </summary>
public sealed class VRChatLogReader
{
    public const string BoxingWorldId = "wrld_056ab5d5-e054-4ea7-ad85-dedc734ed7b5";

    private const string Behaviour = "[Behaviour] ";
    private const string Joining = "Joining ";
    private const string WorldPrefix = "wrld_";
    private const string LeftRoom = "OnLeftRoom";

    private static readonly SearchValues<char> WorldIdCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-");

    private readonly StringBuilder _unfinishedLine = new();

    /// <summary>The world the player is in, or null if they aren't in one.</summary>
    public string? WorldId { get; private set; }

    /// <summary>
    /// While set, the parity world's lines are copied here (DESIGN.md §7.4, D32).
    /// Only exact parity lines are copied: numbers, never names.
    /// </summary>
    public TextWriter? ParityLines { get; set; }

    /// <summary>The boxing world's lines about the user's ring and punch counts (D37, D38).</summary>
    public BoxingWorldReader BoxingWorld { get; } = new();

    /// <summary>Reads a piece of the log. It may stop partway through a line.</summary>
    public void ReadText(ReadOnlySpan<char> text)
    {
        int newline;
        while ((newline = text.IndexOf('\n')) >= 0)
        {
            if (_unfinishedLine.Length == 0)
            {
                ReadLine(text[..newline]);
            }
            else
            {
                _unfinishedLine.Append(text[..newline]);
                ReadLine(_unfinishedLine.ToString());
                _unfinishedLine.Clear();
            }
            text = text[(newline + 1)..];
        }

        // Keep the start of the last line until VRChat writes the rest.
        _unfinishedLine.Append(text);
    }

    /// <summary>Reads one log line. Returns true if the world changed.</summary>
    public bool ReadLine(ReadOnlySpan<char> line)
    {
        if (ParityLines is not null && ParityLog.IsParityLine(line))
        {
            ParityLines.WriteLine(line.TrimEnd());
            return false;
        }

        if (BoxingWorld.ReadLine(line)) return false;

        // Only the first "[Behaviour]" counts. A player's name later in a line can't fake an event.
        int start = line.IndexOf(Behaviour);
        if (start < 0) return false;
        ReadOnlySpan<char> text = line[(start + Behaviour.Length)..];

        // "Joining wrld_<id>:<instance>"
        if (text.StartsWith(Joining + WorldPrefix))
        {
            ReadOnlySpan<char> id = text[Joining.Length..];
            int end = id.IndexOfAnyExcept(WorldIdCharacters);
            if (end >= 0) id = id[..end];
            if (id.Length <= WorldPrefix.Length) return false;

            BoxingWorld.LeaveWorld(TimeOf(line));
            return SetWorld(id.ToString());
        }

        if (text.TrimEnd().SequenceEqual(LeftRoom))
        {
            BoxingWorld.LeaveWorld(TimeOf(line));
            return SetWorld(null);
        }

        return false;
    }

    private static DateTime TimeOf(ReadOnlySpan<char> line) =>
        VRChatLogLine.TryRead(line, out DateTime time, out _) ? time : DateTime.Now;

    private bool SetWorld(string? worldId)
    {
        if (worldId == WorldId) return false;
        WorldId = worldId;
        return true;
    }
}
