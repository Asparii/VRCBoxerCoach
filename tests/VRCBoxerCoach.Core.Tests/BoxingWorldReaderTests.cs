using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

// Made-up lines in the shape the boxing world writes (DESIGN.md Appendix A). The player IDs are invented,
// and there are no names: 101 is the user, 202 the other boxer.
public class BoxingWorldReaderTests
{
    private const int Me = 101;
    private const int Them = 202;
    private static readonly DateTime Start = new(2026, 12, 8, 23, 34, 0);

    private readonly BoxingWorldReader _reader = new();

    private static string Prefix(int second) => $"{Start.AddSeconds(second):yyyy.MM.dd HH:mm:ss} Debug      -  ";

    /// <summary>A [RingState] line. The user is in the blue corner unless <paramref name="blue"/> says otherwise.</summary>
    private static string RingState(
        int second, string stage, int ring = 1, int owner = Them, bool started = false, bool result = false,
        int red = Them, int blue = Me, string extra = "", int state = 1033) =>
        $"{Prefix(second)}[RingState] stage={stage} {extra}ring={ring} ringRoot=ring {ring} ({ring + 1}) serverMs=-1910427966 local={Me} " +
        $"ringOwner={owner} active=True state={state} redReady=True blueReady=True started={started} result={result} " +
        $"ringside=False endButtonActive=True redOwner={Them} blueOwner={Them} redPlayer={red} bluePlayer={blue}";

    private static string StateReceived(int second, int ring, int state) =>
        $"{Prefix(second)}[ModeChange] STATE RECEIVED object=ResetBtn ring={ring} owner=False state={state}";

    /// <summary>The 10 count lines, in the world's order, all in one second unless <paramref name="secondOf"/> says otherwise.</summary>
    private static IEnumerable<string> Punches(int second, int[] counts, Func<int, int>? secondOf = null) =>
        BoxingWorldReader.PunchCategories.Select((category, i) =>
            $"{Prefix(secondOf?.Invoke(i) ?? second)}[SpawnPositionSaver] {category}: {counts[i]}");

    private static readonly int[] SomePunches = [0, 2, 4, 0, 0, 3, 0, 0, 36, 0];
    private static readonly int[] NoPunches = new int[10];

    private void Read(params IEnumerable<string> lines)
    {
        foreach (string line in lines) _reader.ReadLine(line);
    }

    private List<(string Name, string Value)> RingEvents() =>
        [.. _reader.TakeEvents().OfType<RingEvent>().Select(e => (e.Name, e.Value))];

    [Fact]
    public void Taking_a_corner_gives_the_ring_and_whether_the_user_owns_it()
    {
        Read(RingState(0, "legacy-ready-applied", extra: "side=blue "));

        Assert.Equal([("ring", "1 blue"), ("ringOwner", "false")], RingEvents());
        Assert.True(_reader.IsInRing);
    }

    [Fact]
    public void The_red_corner_and_the_owner_are_read_too()
    {
        Read(RingState(0, "legacy-ready-applied", ring: 3, owner: Me, red: Me, blue: Them));

        Assert.Equal([("ring", "3 red"), ("ringOwner", "true")], RingEvents());
    }

    [Fact]
    public void Other_rings_are_ignored()
    {
        Read(
            RingState(0, "start-begin", ring: 2, red: Them, blue: 303),
            StateReceived(1, ring: 2, state: 4211));

        Assert.Empty(_reader.TakeEvents());
        Assert.False(_reader.IsInRing);
    }

    [Fact]
    public void A_match_in_a_ring_someone_else_owns_gives_every_state_change_and_the_end()
    {
        Read(
            StateReceived(0, ring: 1, state: 1049),
            RingState(1, "legacy-ready-applied"),
            StateReceived(10, ring: 1, state: 1145),     // start
            StateReceived(10, ring: 1, state: 1145),     // the same again: no change
            StateReceived(11, ring: 2, state: 4211),     // another ring
            StateReceived(70, ring: 1, state: 1401),     // rest
            StateReceived(101, ring: 1, state: 1145),    // next round
            StateReceived(161, ring: 1, state: 1273),    // result
            RingState(161, "end-button-visibility", extra: "setActive=True ", started: true, result: true, state: 1273));

        Assert.Equal(
            [
                ("ring", "1 blue"), ("ringOwner", "false"), ("ringState", "1049"),
                ("ringState", "1145"), ("ringState", "1401"), ("ringState", "1145"), ("ringState", "1273"),
                ("matchEnd", "result"),
            ],
            RingEvents());
    }

    [Fact]
    public void The_punch_counts_right_after_the_users_match_ends_are_kept()
    {
        Read(RingState(0, "legacy-ready-applied", owner: Me));
        Read(RingState(100, "end-button-visibility", owner: Me, started: true, result: true));
        Read(Punches(100, SomePunches));
        List<BoxingWorldEvent> events = _reader.TakeEvents();

        PunchCountsEvent punches = Assert.Single(events.OfType<PunchCountsEvent>());
        Assert.Equal(Start.AddSeconds(100), punches.LogTime);
        Assert.Equal(BoxingWorldReader.PunchCategories, punches.Counts.Keys);
        Assert.Equal(SomePunches, punches.Counts.Values);
    }

    [Fact]
    public void The_reset_after_a_result_is_not_another_end()
    {
        Read(RingState(0, "legacy-ready-applied", owner: Me));
        Read(RingState(100, "end-button-visibility", owner: Me, started: true, result: true));
        Read(Punches(100, SomePunches));
        _reader.TakeEvents();

        Read(RingState(125, "apply-reset-begin", owner: Me, started: true, result: true));
        Read(Punches(125, NoPunches));
        Read(RingState(126, "apply-reset-corners", owner: Me, extra: "redAssigned=True blueAssigned=True "));

        Assert.Empty(_reader.TakeEvents());
    }

    [Fact]
    public void A_reset_while_the_match_runs_ends_it_and_keeps_its_counts()
    {
        Read(RingState(0, "apply-reset-corners", owner: Me));
        Read(RingState(150, "apply-reset-begin", owner: Me, started: true, result: false));
        // A set's lines can straddle a second.
        Read(Punches(150, SomePunches, i => i < 5 ? 150 : 151));
        List<BoxingWorldEvent> events = _reader.TakeEvents();

        Assert.Contains(events, e => e is RingEvent { Name: "matchEnd", Value: "reset" });
        PunchCountsEvent punches = Assert.Single(events.OfType<PunchCountsEvent>());
        Assert.Equal(Start.AddSeconds(150), punches.LogTime);
    }

    [Fact]
    public void A_new_match_can_end_again()
    {
        Read(RingState(0, "legacy-ready-applied", owner: Me));
        Read(RingState(100, "end-button-visibility", owner: Me, started: true, result: true));
        Read(RingState(126, "apply-reset-corners", owner: Me, started: false));
        Read(RingState(300, "end-button-visibility", owner: Me, started: true, result: true));

        Assert.Equal(2, RingEvents().Count(e => e.Name == "matchEnd"));
    }

    [Fact]
    public void Other_rings_punch_counts_are_ignored()
    {
        Read(RingState(0, "legacy-ready-applied"));
        Read(Punches(50, NoPunches));
        Read(StateReceived(50, ring: 2, state: 4099));

        Assert.Empty(_reader.TakeEvents().OfType<PunchCountsEvent>());
    }

    [Fact]
    public void Counts_long_after_the_end_are_not_the_users()
    {
        Read(RingState(0, "legacy-ready-applied", owner: Me));
        Read(RingState(100, "end-button-visibility", owner: Me, started: true, result: true));
        Read(Punches(110, SomePunches));

        Assert.Empty(_reader.TakeEvents().OfType<PunchCountsEvent>());
    }

    [Fact]
    public void A_set_with_a_missing_line_is_dropped_but_other_lines_with_the_tag_are_skipped()
    {
        Read(RingState(0, "legacy-ready-applied", owner: Me));
        Read(RingState(100, "end-button-visibility", owner: Me, started: true, result: true));
        List<string> lines = [.. Punches(100, SomePunches)];
        lines.Insert(3, $"{Prefix(100)}[SpawnPositionSaver] Saved position");
        lines.Insert(5, $"{Prefix(100)}[SpawnPositionSaver] Someone: 5");
        Read(lines);

        Assert.Single(_reader.TakeEvents().OfType<PunchCountsEvent>());

        Read(RingState(126, "apply-reset-corners", owner: Me));
        Read(RingState(300, "end-button-visibility", owner: Me, started: true, result: true));
        lines = [.. Punches(300, SomePunches)];
        lines.RemoveAt(4);
        Read(lines);

        Assert.Empty(_reader.TakeEvents().OfType<PunchCountsEvent>());
    }

    [Fact]
    public void Text_in_an_earlier_field_cant_fake_the_ring()
    {
        Read(RingState(0, "legacy-local-gloves-reset-begin", extra: "target=x ring=9 local=303 bluePlayer=303 "));

        Assert.Equal([("ring", "1 blue"), ("ringOwner", "false")], RingEvents());
    }

    [Theory]
    [InlineData("[RingState] stage=legacy-ready-applied ring=1 local=101 ringOwner=202 started=False result=False redPlayer=202 bluePlayer=101")]
    [InlineData("2026.12.08 23:34:00 Debug      -  Someone said [RingState] stage=legacy-ready-applied ring=1 local=101 ringOwner=202 started=False result=False redPlayer=202 bluePlayer=101")]
    [InlineData("2026.12.08 23:34:00 Debug      -  [RingState] stage=legacy-ready-applied ring=1 ringRoot=x local=303 local=101 ringOwner=202 started=False result=False redPlayer=202 bluePlayer=101")]
    [InlineData("2026.12.08 23:34:00 Debug      -  [RingState] stage=legacy-ready-applied ring=1 local=101 ringOwner=202 started=Maybe result=False redPlayer=202 bluePlayer=101")]
    [InlineData("2026.12.08 23:34:00 Debug      -  [RingState] stage=legacy-ready-applied ring=1 local=101 ringOwner=202 started=False result=False redPlayer=202")]
    [InlineData("2026.12.08 23:34:00 Debug      -  [RingState] stage=Name ring=1 local=101 ringOwner=202 started=False result=False redPlayer=202 bluePlayer=101")]
    public void Lines_that_arent_exactly_the_worlds_are_ignored(string line)
    {
        Read(line);

        Assert.Empty(_reader.TakeEvents());
    }

    [Fact]
    public void Someone_else_taking_the_users_corner_leaves_the_ring()
    {
        Read(RingState(0, "legacy-ready-applied"));
        _reader.TakeEvents();

        Read(RingState(60, "legacy-ready-applied", blue: 303));

        Assert.Equal([("ring", "")], RingEvents());
        Assert.False(_reader.IsInRing);
    }

    [Fact]
    public void Leaving_the_world_leaves_the_ring_and_forgets_the_rings_states()
    {
        Read(StateReceived(0, ring: 1, state: 1049), RingState(1, "legacy-ready-applied"));
        _reader.TakeEvents();

        _reader.LeaveWorld(Start.AddSeconds(60));
        Read(RingState(120, "legacy-ready-applied"));

        Assert.Equal([("ring", ""), ("ring", "1 blue"), ("ringOwner", "false")], RingEvents());
    }

    [Fact]
    public void The_log_reader_passes_the_worlds_lines_on_and_leaving_clears_the_ring()
    {
        var reader = new VRChatLogReader();
        reader.ReadText(
            $"{Prefix(0)}[Behaviour] Joining {VRChatLogReader.BoxingWorldId}:1\r\n" +
            $"{RingState(5, "legacy-ready-applied")}\r\n" +
            $"{Prefix(60)}[Behaviour] OnLeftRoom\r\n");

        List<RingEvent> events = [.. reader.BoxingWorld.TakeEvents().OfType<RingEvent>()];

        Assert.Equal([("ring", "1 blue"), ("ringOwner", "false"), ("ring", "")], events.Select(e => (e.Name, e.Value)));
        Assert.Equal(Start.AddSeconds(60), events[^1].LogTime);
        Assert.Null(reader.WorldId);
    }

    [Fact]
    public void The_state_keeps_the_latest_ring_values_and_describes_them()
    {
        var state = new BoxingWorldState();
        state.Apply(new RingEvent(Start, "ring", "1 blue"));
        state.Apply(new RingEvent(Start, "ringOwner", "true"));
        state.Apply(new RingEvent(Start, "ringState", "1145"));
        state.Apply(new RingEvent(Start, "matchEnd", "result"));

        Assert.Equal("ring 1, blue corner, ring owner", state.Description);
        Assert.Equal(3, state.Values.Count);

        state.Apply(new RingEvent(Start, "ring", "2 red"));
        Assert.Equal("ring 2, red corner", state.Description);
        Assert.Single(state.Values);

        state.Apply(new RingEvent(Start, "ring", ""));
        Assert.Null(state.Description);
        Assert.Empty(state.Values);
    }
}
