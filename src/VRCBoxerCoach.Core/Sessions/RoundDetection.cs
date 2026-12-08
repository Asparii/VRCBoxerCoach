using System.Globalization;
using System.Text;
using VRCBoxerCoach.Core.Recording;
using VRCBoxerCoach.Core.Tracking;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Sessions;

public enum RoundSource
{
    /// <summary>The boxing world's state lines (D37).</summary>
    World,

    /// <summary>The boxing rule on the user's hand speed (D39).</summary>
    Movement,
}

/// <param name="StartMicroseconds">On the recording's clock.</param>
public readonly record struct Round(long StartMicroseconds, long EndMicroseconds, RoundSource Source)
{
    public long LengthMicroseconds => EndMicroseconds - StartMicroseconds;
}

/// <summary>
/// Splits a recording into rounds after it ends (DESIGN.md §9.3). The boxing world's own round lines win
/// when the log has them (D37). Everywhere else, a round is a stretch where the boxing rule of §9.1 holds (D39),
/// and a ring owner's round ends at the world's match-end line.
/// </summary>
public static class RoundDetection
{
    /// <summary>The hand speed is sampled like the live check: 10 times a second.</summary>
    public const long SampleMicroseconds = 100_000;

    /// <summary>A stretch of boxing shorter than this isn't listed as a round.</summary>
    public const long ShortestRoundMicroseconds = 10_000_000;

    /// <summary>If a ring owner stops boxing this soon before the match-end line, their round still lasted until it.</summary>
    public const long BeforeEndMicroseconds = 10_000_000;

    // The world's state flags (DESIGN.md Appendix A).
    private const int Running = 64;
    private const int HasResult = 128;
    private const int Rest = 256;

    public static List<Round> RunFolder(string folder, SessionInfo session)
    {
        using FileStream poses = File.OpenRead(Path.Combine(folder, PoseFile.FileName));
        return Find(session, PoseFile.Read(poses));
    }

    public static List<Round> Find(SessionInfo session, IEnumerable<RecordedFrame> frames)
    {
        List<long> moves = FastMoves(session.Devices, frames, out long lastFrame);
        long end = Math.Max(lastFrame, session.EndedAt is { } ended ? (long)((ended - session.StartedAt).TotalMicroseconds) : 0);
        return Combine(WorkPeriods(moves), session.Events, end);
    }

    /// <summary>When a controller went over the boxing rule's speed, sampled 10 times a second (§9.1).</summary>
    public static List<long> FastMoves(IReadOnlyList<TrackedDevice> devices, IEnumerable<RecordedFrame> frames, out long lastFrameMicroseconds)
    {
        ulong controllers = 0;
        foreach (TrackedDevice device in devices)
        {
            if (device.Kind == DeviceKind.Controller && device.Index is >= 0 and < 64) controllers |= 1UL << device.Index;
        }

        var moves = new List<long>();
        long nextSample = long.MinValue;
        bool wasFast = false;
        lastFrameMicroseconds = 0;
        foreach (RecordedFrame frame in frames)
        {
            long time = frame.Info.TimeMicroseconds;
            lastFrameMicroseconds = Math.Max(lastFrameMicroseconds, time);
            if (time < nextSample) continue;
            nextSample = (time / SampleMicroseconds + 1) * SampleMicroseconds;

            float speed = 0;
            foreach (RecordedPose pose in frame.Poses)
            {
                if (pose.DeviceIndex is < 0 or >= 64 || (controllers & (1UL << pose.DeviceIndex)) == 0 || !pose.Pose.IsValid) continue;
                speed = MathF.Max(speed, pose.Pose.Velocity.Length());
            }

            bool fast = speed >= BoxingActivity.FastHandSpeed;
            if (fast && !wasFast) moves.Add(time);
            wasFast = fast;
        }
        return moves;
    }

    /// <summary>
    /// The stretches where the boxing rule holds: from the first to the last fast move of every
    /// 10 moves that fit within 20 seconds, joined where they overlap.
    /// </summary>
    public static List<(long Start, long End)> WorkPeriods(IReadOnlyList<long> fastMoves)
    {
        const int needed = BoxingActivity.FastMovesNeeded;
        const long window = (long)(BoxingActivity.WindowSeconds * 1_000_000);

        var periods = new List<(long Start, long End)>();
        for (int i = 0; i + needed - 1 < fastMoves.Count; i++)
        {
            long first = fastMoves[i], last = fastMoves[i + needed - 1];
            if (last - first > window) continue;

            if (periods.Count > 0 && first <= periods[^1].End) periods[^1] = (periods[^1].Start, Math.Max(periods[^1].End, last));
            else periods.Add((first, last));
        }
        return periods;
    }

    /// <summary>
    /// The rounds the world's state lines show: from the match running without a rest or result,
    /// until a rest, a result, the match's end, or the user leaving their corner. Only players who
    /// don't own their ring get these lines (D37).
    /// </summary>
    public static List<Round> WorldRounds(IReadOnlyList<SessionEvent> events, long endMicroseconds)
    {
        var rounds = new List<Round>();
        long? start = null;
        string? corner = null;

        void End(long time)
        {
            if (start is { } from && time > from) rounds.Add(new Round(from, time, RoundSource.World));
            start = null;
        }

        foreach (SessionEvent e in InOrder(events))
        {
            switch (e.Name)
            {
                case BoxingWorldReader.RingStateName when int.TryParse(e.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int state):
                    bool fighting = (state & Running) != 0 && (state & (Rest | HasResult)) == 0;
                    if (!fighting) End(e.TimeMicroseconds);
                    else start ??= e.TimeMicroseconds;
                    break;
                case BoxingWorldReader.MatchEndName:
                    End(e.TimeMicroseconds);
                    break;
                case BoxingWorldReader.RingName:
                    // Leaving the corner, or moving to another, ends the round.
                    if (e.Value.Length == 0 || corner is not null && e.Value != corner) End(e.TimeMicroseconds);
                    corner = e.Value.Length == 0 ? null : e.Value;
                    break;
            }
        }
        End(endMicroseconds);
        return rounds;
    }

    /// <summary>
    /// The world's rounds where it has them, and the movement's everywhere else. A match that ends without any
    /// world rounds (the user owns the ring) has its last movement round end at the match-end line.
    /// </summary>
    public static List<Round> Combine(IReadOnlyList<(long Start, long End)> workPeriods, IReadOnlyList<SessionEvent> events, long endMicroseconds)
    {
        List<Round> world = WorldRounds(events, endMicroseconds);
        List<long> matchEnds = InOrder(events).Where(e => e.Name == BoxingWorldReader.MatchEndName).Select(e => e.TimeMicroseconds).ToList();

        // Each world match covers from its first round's start to its last round's end, rests included.
        var covered = new List<(long Start, long End)>();
        foreach (IGrouping<int, Round> match in world.GroupBy(r => MatchOf(r, matchEnds)))
        {
            covered.Add((match.Min(r => r.StartMicroseconds), match.Max(r => r.EndMicroseconds)));
        }

        var periods = workPeriods.ToList();
        for (int m = 0; m < matchEnds.Count; m++)
        {
            if (world.Any(r => MatchOf(r, matchEnds) == m)) continue;
            EndAtMatchEnd(periods, matchEnds[m]);
        }

        var rounds = new List<Round>(world);
        foreach ((long start, long end) in periods)
        {
            foreach ((long from, long to) in Subtract((start, end), covered))
            {
                if (to - from >= ShortestRoundMicroseconds) rounds.Add(new Round(from, to, RoundSource.Movement));
            }
        }
        rounds.Sort((a, b) => a.StartMicroseconds.CompareTo(b.StartMicroseconds));
        return rounds;
    }

    /// <summary>
    /// For the Status tab, for example "2 rounds in the last recording:\n1. 23:34:34–23:35:34 (1:00), from the world".
    /// </summary>
    /// <param name="startedAt">When the recording started, as the clock times are shown.</param>
    public static string Describe(IReadOnlyList<Round> rounds, DateTimeOffset startedAt)
    {
        if (rounds.Count == 0) return "No rounds found in the last recording.";

        var text = new StringBuilder(rounds.Count == 1 ? "1 round in the last recording:" : $"{rounds.Count} rounds in the last recording:");
        for (int i = 0; i < rounds.Count; i++)
        {
            Round round = rounds[i];
            string from = (startedAt + TimeSpan.FromMicroseconds(round.StartMicroseconds)).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            string to = (startedAt + TimeSpan.FromMicroseconds(round.EndMicroseconds)).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            var length = TimeSpan.FromSeconds(Math.Round(round.LengthMicroseconds / 1_000_000.0));
            string source = round.Source == RoundSource.World ? "from the world" : "from your movement";
            text.Append(CultureInfo.InvariantCulture, $"\n{i + 1}. {from}–{to} ({(int)length.TotalMinutes}:{length.Seconds:00}), {source}");
        }
        return text.ToString();
    }

    // Stable, so lines logged in the same second keep their order.
    private static IEnumerable<SessionEvent> InOrder(IReadOnlyList<SessionEvent> events) => events.OrderBy(e => e.TimeMicroseconds);

    /// <summary>The match a world round belongs to: the first match end at or after the round's end, or one past the last.</summary>
    private static int MatchOf(Round round, List<long> matchEnds)
    {
        int index = matchEnds.FindIndex(end => end >= round.EndMicroseconds);
        return index < 0 ? matchEnds.Count : index;
    }

    /// <summary>The round going on at a ring owner's match end stops there, and one that stopped just before lasts until it.</summary>
    private static void EndAtMatchEnd(List<(long Start, long End)> periods, long matchEnd)
    {
        int during = periods.FindIndex(p => p.Start < matchEnd && p.End > matchEnd);
        if (during >= 0)
        {
            (long start, long end) = periods[during];
            periods[during] = (start, matchEnd);
            periods.Insert(during + 1, (matchEnd, end));
            return;
        }

        int before = periods.FindLastIndex(p => p.End <= matchEnd);
        if (before >= 0 && matchEnd - periods[before].End <= BeforeEndMicroseconds)
        {
            periods[before] = (periods[before].Start, matchEnd);
        }
    }

    private static IEnumerable<(long Start, long End)> Subtract((long Start, long End) period, List<(long Start, long End)> covered)
    {
        var pieces = new List<(long Start, long End)> { period };
        foreach ((long start, long end) in covered)
        {
            var next = new List<(long Start, long End)>();
            foreach ((long from, long to) in pieces)
            {
                if (end <= from || start >= to)
                {
                    next.Add((from, to));
                    continue;
                }
                if (from < start) next.Add((from, start));
                if (end < to) next.Add((end, to));
            }
            pieces = next;
        }
        return pieces;
    }
}
