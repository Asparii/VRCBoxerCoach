using System.Buffers;
using System.Globalization;

namespace VRCBoxerCoach.Core.VRChat;

/// <summary>Something the boxing world's own log lines said about the user's ring (DESIGN.md §7.3, §9.4).</summary>
/// <param name="LogTime">The log's clock: the PC's local time, in whole seconds.</param>
public abstract record BoxingWorldEvent(DateTime LogTime);

/// <summary>A session event: <c>ring</c>, <c>ringOwner</c>, <c>ringState</c> or <c>matchEnd</c> (D41).</summary>
public sealed record RingEvent(DateTime LogTime, string Name, string Value) : BoxingWorldEvent(LogTime);

/// <summary>The world's punch counts for one of the user's matches, by the world's category names (D38).</summary>
public sealed record PunchCountsEvent(DateTime LogTime, IReadOnlyDictionary<string, int> Counts) : BoxingWorldEvent(LogTime);

/// <summary>
/// Reads the boxing world's own lines about the user's ring (DESIGN.md §7.3, D37, D38, D41).
/// Its lines can hold other players' names, so a line only counts if VRChat's time and level come right
/// before an exact tag, and only named whole-number and true/false fields are read. Nothing else is kept.
/// </summary>
public sealed class BoxingWorldReader
{
    public const string RingName = "ring";
    public const string RingOwnerName = "ringOwner";
    public const string RingStateName = "ringState";
    public const string MatchEndName = "matchEnd";
    public const string Result = "result";
    public const string Reset = "reset";

    /// <summary>The world's punch categories, in the order it logs them (DESIGN.md Appendix A).</summary>
    public static readonly IReadOnlyList<string> PunchCategories =
    [
        "HeadKasu", "HeadHit", "HeadCritical", "HeadCriticalMega",
        "BodyKasu", "BodyHit", "BodyCritical", "BodyCriticalMega",
        "Guard", "GuardCritical",
    ];

    private const string RingStateTag = "[RingState] stage=";
    private const string StateReceivedTag = "[ModeChange] STATE RECEIVED ";
    private const string PunchTag = "[SpawnPositionSaver] ";
    private const string EndButtonStage = "end-button-visibility";
    private const string ResetStage = "apply-reset-begin";

    // A match's punch counts come right after its end line.
    private static readonly TimeSpan PunchesAfterEnd = TimeSpan.FromSeconds(5);

    private static readonly SearchValues<char> StageCharacters = SearchValues.Create("abcdefghijklmnopqrstuvwxyz-");

    // The fields read from a [RingState] line, and from a STATE RECEIVED line.
    private static readonly string[] RingKeys = ["ring", "local", "ringOwner", "started", "result", "redPlayer", "bluePlayer"];
    private static readonly string[] StateKeys = ["ring", "state"];

    private readonly List<BoxingWorldEvent> _events = [];
    private readonly Dictionary<int, int> _ringStates = [];
    private int? _ring;
    private bool _red;
    private bool? _owner;
    private int? _sentState;
    private bool _matchEnded;
    private DateTime? _endTime;
    private int[]? _punches;
    private int _punchesRead;
    private DateTime _punchTime;

    /// <summary>True while the user is in one of the rings' corners.</summary>
    public bool IsInRing => _ring is not null;

    /// <summary>Returns the events since the last call, oldest first.</summary>
    public List<BoxingWorldEvent> TakeEvents()
    {
        List<BoxingWorldEvent> events = [.. _events];
        _events.Clear();
        return events;
    }

    /// <summary>Reads one log line. Returns true if it was one of the world's lines.</summary>
    public bool ReadLine(ReadOnlySpan<char> line)
    {
        if (!VRChatLogLine.TryRead(line, out DateTime time, out ReadOnlySpan<char> message)) return false;

        if (message.StartsWith(RingStateTag))
        {
            ReadRingState(time, message[RingStateTag.Length..]);
            return true;
        }
        if (message.StartsWith(StateReceivedTag))
        {
            ReadStateReceived(time, message[StateReceivedTag.Length..]);
            return true;
        }
        if (message.StartsWith(PunchTag))
        {
            ReadPunches(time, message[PunchTag.Length..]);
            return true;
        }
        return false;
    }

    /// <summary>Call when the user joins or leaves a world: they're in no ring now.</summary>
    public void LeaveWorld(DateTime time)
    {
        if (_ring is not null) _events.Add(new RingEvent(time, RingName, ""));
        LeaveRing();
        _ringStates.Clear();
        _endTime = null;
        _punches = null;
    }

    // "<stage> [other fields] ring=1 ringRoot=ring serverMs=… local=… ringOwner=… … redPlayer=… bluePlayer=…"
    private void ReadRingState(DateTime time, ReadOnlySpan<char> text)
    {
        int space = text.IndexOf(' ');
        if (space <= 0) return;
        ReadOnlySpan<char> stage = text[..space];
        if (stage.ContainsAnyExcept(StageCharacters)) return;

        // Some fields before "ring=" can hold other text, so start at the last " ring=":
        // text in an earlier field can't fake the real one.
        int ringField = text.LastIndexOf(" ring=");
        if (ringField < 0) return;
        Span<int> fields = stackalloc int[RingKeys.Length];
        if (!TryReadFields(text[(ringField + 1)..], RingKeys, fields)) return;

        int ring = fields[0], local = fields[1], ringOwner = fields[2], redPlayer = fields[5], bluePlayer = fields[6];
        bool started = fields[3] == 1, result = fields[4] == 1;
        bool red = local > 0 && redPlayer == local;
        bool blue = local > 0 && bluePlayer == local;

        if (!red && !blue)
        {
            // Someone else has the user's corner now.
            if (ring == _ring)
            {
                _events.Add(new RingEvent(time, RingName, ""));
                LeaveRing();
            }
            return;
        }

        bool newRing = ring != _ring || red != _red;
        if (newRing)
        {
            LeaveRing();
            _ring = ring;
            _red = red;
            _events.Add(new RingEvent(time, RingName, $"{ring} {(red ? "red" : "blue")}"));
        }

        bool owner = ringOwner == local;
        if (owner != _owner)
        {
            _owner = owner;
            _events.Add(new RingEvent(time, RingOwnerName, owner ? "true" : "false"));
        }
        // Only players who don't own a ring get its state lines (D37).
        if (newRing && !owner && _ringStates.TryGetValue(ring, out int state)) SendState(time, state);

        if (!started)
        {
            _matchEnded = false; // the corners were reset for a new match
        }
        else if (!_matchEnded && (stage.SequenceEqual(EndButtonStage) && result || stage.SequenceEqual(ResetStage) && !result))
        {
            // The end button appears when the match has a result. A reset while it's still running ends it too.
            // The reset after a result isn't another end.
            _matchEnded = true;
            _endTime = time;
            _events.Add(new RingEvent(time, MatchEndName, result ? Result : Reset));
        }
    }

    // "object=ResetBtn ring=1 owner=False state=1145"
    private void ReadStateReceived(DateTime time, ReadOnlySpan<char> text)
    {
        Span<int> fields = stackalloc int[StateKeys.Length];
        if (!text.StartsWith("object=") || !TryReadFields(text, StateKeys, fields)) return;

        _ringStates[fields[0]] = fields[1];
        if (fields[0] == _ring) SendState(time, fields[1]);
    }

    // "HeadHit: 2". The 10 categories come in order at the end of every ring's match (DESIGN.md §7.3).
    private void ReadPunches(DateTime time, ReadOnlySpan<char> text)
    {
        int colon = text.IndexOf(": ");
        if (colon <= 0) return;
        int category = IndexOf(PunchCategories, text[..colon]);
        ReadOnlySpan<char> number = text[(colon + 2)..];
        if (category < 0 || number.Length == 0 || number.ContainsAnyExceptInRange('0', '9') ||
            !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int count))
        {
            return; // the world's other lines with this tag don't break a set
        }

        if (category == 0)
        {
            _punches = new int[PunchCategories.Count];
            _punchesRead = 0;
            _punchTime = time;
        }
        if (_punches is null || category != _punchesRead)
        {
            _punches = null; // a line is missing; drop the set
            return;
        }

        _punches[category] = count;
        _punchesRead++;
        if (_punchesRead < _punches.Length) return;

        int[] counts = _punches;
        _punches = null;

        // Only the set that comes right after the user's own match ends is theirs.
        // Other rings' ends, and the reset after a result, log sets too (all zeros).
        if (_endTime is { } end && _punchTime >= end && _punchTime - end <= PunchesAfterEnd)
        {
            _endTime = null;
            var byName = new Dictionary<string, int>();
            for (int i = 0; i < counts.Length; i++) byName[PunchCategories[i]] = counts[i];
            _events.Add(new PunchCountsEvent(_punchTime, byName));
        }
    }

    private void SendState(DateTime time, int state)
    {
        if (state == _sentState) return;
        _sentState = state;
        _events.Add(new RingEvent(time, RingStateName, state.ToString(CultureInfo.InvariantCulture)));
    }

    private void LeaveRing()
    {
        _ring = null;
        _owner = null;
        _sentState = null;
        _matchEnded = false;
    }

    /// <summary>
    /// Reads the wanted fields from "key=value key=value …". Each must appear exactly once, as a whole number
    /// or True/False (read as 1/0). Everything else is skipped: some fields hold names with spaces,
    /// such as <c>ringRoot=ring 3 (4)</c>. Text that repeats a wanted field makes the line fail.
    /// </summary>
    private static bool TryReadFields(ReadOnlySpan<char> text, string[] keys, Span<int> values)
    {
        Span<bool> seen = stackalloc bool[keys.Length];
        foreach (Range range in text.Split(' '))
        {
            ReadOnlySpan<char> field = text[range];
            int equals = field.IndexOf('=');
            if (equals <= 0) continue;

            int index = IndexOf(keys, field[..equals]);
            if (index < 0) continue;
            if (seen[index] || !TryReadValue(field[(equals + 1)..], out values[index])) return false;
            seen[index] = true;
        }

        foreach (bool found in seen)
        {
            if (!found) return false;
        }
        return true;
    }

    private static bool TryReadValue(ReadOnlySpan<char> value, out int number)
    {
        if (value.SequenceEqual("True"))
        {
            number = 1;
            return true;
        }
        if (value.SequenceEqual("False"))
        {
            number = 0;
            return true;
        }
        return int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
    }

    private static int IndexOf(IReadOnlyList<string> names, ReadOnlySpan<char> name)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (name.SequenceEqual(names[i])) return i;
        }
        return -1;
    }
}
