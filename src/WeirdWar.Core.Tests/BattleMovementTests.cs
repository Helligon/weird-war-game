using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleMovementTests
{
    // 10 steps a second: 1000 cm/s is one whole unit of distance per step.
    private static readonly string Json = "{" + TestWeapons.Json("riflemen", "field-gun") + "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"field-gun\":1500,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"field-gun\":1000,\"officer\":1000}}";

    private static BattleSettings Settings() => BattleSettings.Parse(Json);

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // One block of cover from (20,0) to (24,4). The first side's edge is the west, the second's the east.
    private static BattleMap Map(BattleEdge first = BattleEdge.West, BattleEdge second = BattleEdge.East) =>
        new(At(-50, -40), At(60, 70), first, second, new CoverObject(At(20, 0), At(24, 4)));

    private static BattleSetup Setup(BattleMap? map = null, FixedVector2 start = default)
    {
        BrigadeSetup Brigade() => new(
            new[] { new SectionSetup("riflemen", 10, start, default), new SectionSetup("field-gun", 9, start, default) },
            new BattleOfficerSetup("generic", default, default, playerControlled: true));
        return new BattleSetup(new SideSetup("red", new[] { Brigade() }), new SideSetup("blue", new[] { Brigade() }), map ?? Map());
    }

    private static BattleState Battle(BattleMap? map = null, FixedVector2 start = default) =>
        new BattleState(Settings(), 1, Setup(map, start), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules).HoldFire();

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Steps(BattleState state, int count)
    {
        for (var i = 0; i < count; i++) state.Advance();
    }

    [Theory]
    [InlineData(17, 2, true)]  // exactly 3 from the west edge
    [InlineData(22, 7, true)]  // 3 from the north edge
    [InlineData(26, 6, true)]  // about 2.8 from a corner
    [InlineData(22, 2, true)]  // inside, 2 from an edge
    [InlineData(16, 2, false)] // 4 from the west edge
    [InlineData(27, 7, false)] // about 4.2 from a corner
    public void CMD_005_a_section_arriving_within_P_CMD_04_of_covers_edge_takes_that_cover(int x, int y, bool takes)
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(x, y)));
        // So it stays where it arrives (DAI-001).
        Do(state, new StopCommand(0));
        Assert.Null(Section(state, 0).Cover);
        Steps(state, 60);

        Assert.Equal(At(x, y), Section(state, 0).Position);
        Assert.Equal(takes ? state.Map.Cover[0] : null, Section(state, 0).Cover);
    }

    [Fact]
    public void CMD_005_a_section_leaves_its_cover_when_it_walks_on_and_does_not_take_cover_it_only_passes()
    {
        var state = Battle(start: At(18, 2));
        Do(state, new MoveCommand(0, At(18, 2)));
        Steps(state, 1);
        Assert.NotNull(Section(state, 0).Cover);

        Do(state, new MoveCommand(0, At(18, 30)));
        Steps(state, 1);
        Assert.Null(Section(state, 0).Cover);
    }

    [Fact]
    public void CMD_011_fall_back_clears_the_waypoints_and_the_section_goes_to_its_own_edge_and_holds()
    {
        var state = Battle(start: At(0, 5));
        Do(state, new MoveCommand(0, At(30, 5), At(30, 30)));
        Steps(state, 4);
        Do(state, new FallBackCommand(0));

        Assert.Equal(new[] { At(-50, 5) }, Section(state, 0).Waypoints);
        Steps(state, 10);
        Assert.Equal(At(-6, 5), Section(state, 0).Position);
        Assert.Equal(SectionOrder.Moving, Section(state, 0).Order);

        Steps(state, 100);
        Assert.Equal(At(-50, 5), Section(state, 0).Position);
        Assert.Equal(SectionOrder.Holding, Section(state, 0).Order); // holding under orders, not routed
    }

    [Theory]
    [InlineData(BattleEdge.West, -50, 5)]
    [InlineData(BattleEdge.East, 60, 5)]
    [InlineData(BattleEdge.South, 4, -40)]
    [InlineData(BattleEdge.North, 4, 70)]
    public void CMD_011_each_side_falls_back_to_its_own_edge(BattleEdge edge, int x, int y)
    {
        foreach (var (map, id) in new[] { (Map(first: edge), 0), (Map(second: edge), 2) })
        {
            var state = Battle(map, At(4, 5));
            Do(state, new FallBackCommand(id));
            Steps(state, 200);

            Assert.Equal(At(x, y), Section(state, id).Position);
            Assert.Equal(SectionOrder.Holding, Section(state, id).Order);
        }
    }

    [Fact]
    public void CMD_011_fall_back_ends_a_sprint()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, true, At(30, 0)));
        Do(state, new FallBackCommand(0));
        Steps(state, 1);

        Assert.Equal(At(-1, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_024_a_sprinting_section_moves_at_its_types_P_CMD_09_speed_and_otherwise_walks()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, true, At(40, 0)));
        Do(state, new MoveCommand(1, true, At(40, 0)));
        Do(state, new MoveCommand(2, At(40, 0)));
        Do(state, new MoveCommand(3, false, At(40, 0)));
        Steps(state, 4);

        Assert.Equal(At(8, 0), Section(state, 0).Position);
        Assert.Equal(At(6, 0), Section(state, 1).Position);
        Assert.Equal(At(4, 0), Section(state, 2).Position);
        Assert.Equal(At(4, 0), Section(state, 3).Position);
    }

    [Fact]
    public void CMD_024_each_moves_waypoints_keep_their_own_sprint_mode()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, true, At(4, 0)));
        Do(state, new MoveCommand(0, At(10, 0)));
        Steps(state, 2);
        Assert.Equal(At(4, 0), Section(state, 0).Position);
        Steps(state, 1);
        Assert.Equal(At(5, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_005_a_waypoint_off_the_map_is_rejected()
    {
        foreach (var point in new[] { At(-51, 0), At(61, 0), At(0, -41), At(0, 71) })
        {
            var state = Battle();
            var before = state.ComputeHash();
            Assert.False(state.ApplyCommand(new MoveCommand(0, point)).Accepted);
            Assert.Equal(before, state.ComputeHash());
        }
    }

    [Fact]
    public void CMD_005_a_map_or_start_position_out_of_bounds_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new BattleMap(At(-20000, 0), At(1, 1), BattleEdge.West, BattleEdge.East));
        Assert.Throws<ArgumentException>(() => new BattleMap(At(5, 0), At(5, 1), BattleEdge.West, BattleEdge.East));
        Assert.Throws<ArgumentException>(() => new BattleMap(At(0, 0), At(10, 10), BattleEdge.West, BattleEdge.East,
            new CoverObject(At(9, 9), At(11, 10))));
        Assert.Throws<ArgumentException>(() => new CoverObject(At(2, 2), At(1, 3)));
        Assert.Throws<ArgumentException>(() => Setup(start: At(100, 0)));
    }

    [Fact]
    public void MUL_015_the_hash_covers_the_map_and_sprint_and_the_battle_replays()
    {
        // Set without a command: the logged command differs too, and would hide sprint missing from the Section's hash.
        var walking = Battle();
        var hurrying = Battle();
        Section(walking, 0).Move(new[] { At(30, 0) }, false);
        Section(hurrying, 0).Move(new[] { At(30, 0) }, true);
        Assert.NotEqual(walking.ComputeHash(), hurrying.ComputeHash());
        Assert.NotEqual(Battle().ComputeHash(), Battle(Map(first: BattleEdge.North)).ComputeHash());

        // Not silenced: a replay has Sections firing by themselves (DAI-006).
        var sprinting = new BattleState(Settings(), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        Do(sprinting, new MoveCommand(0, true, At(30, 0)));
        Steps(sprinting, 3);
        Do(sprinting, new FallBackCommand(2));
        Steps(sprinting, 20);
        var replayed = BattleState.Replay(Settings(), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules, sprinting.Log, sprinting.Step);
        Assert.Equal(sprinting.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void DLV_014_P_CMD_04_and_P_CMD_09_come_from_data_with_no_default()
    {
        var shipped = BattleSettings.LoadShipped();

        Assert.Equal(3, shipped.CoverDistance);
        Assert.All(SectionTypeTable.LoadShipped().All, t => Assert.True(shipped.SprintSpeed(t.Id) > shipped.WalkSpeed(t.Id)));
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"P-CMD-04\":3,", "")));
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("P-CMD-09", "other")));
        Assert.Throws<FormatException>(() => shipped.SprintSpeed("nothing"));
        Assert.Throws<FormatException>(() => new BattleState(
            BattleSettings.Parse(Json.Replace("\"riflemen\":2000,", "")), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));
    }
}
