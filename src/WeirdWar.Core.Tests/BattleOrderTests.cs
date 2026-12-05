using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOrderTests
{
    // 10 steps a second at 1000 cm/s: one whole unit of distance per step.
    private static BattleSettings Settings() =>
        BattleSettings.Parse("{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}");

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static BattleSetup Setup(FixedVector2 start = default, params SectionSetup[] redExtra)
    {
        BrigadeSetup Brigade(params SectionSetup[] extra) => new(
            extra.Prepend(new SectionSetup("riflemen", 10, start, default)).ToArray(),
            new BattleOfficerSetup("generic", default, default, playerControlled: true));
        return new BattleSetup(new SideSetup("red", new[] { Brigade(redExtra) }), new SideSetup("blue", new[] { Brigade() }),
            new BattleMap(new(Fixed.FromInt(-16384), Fixed.FromInt(-16384)), new(Fixed.FromInt(16384), Fixed.FromInt(16384)), BattleEdge.West, BattleEdge.East));
    }

    private static BattleState Battle(FixedVector2 start = default, params SectionSetup[] redExtra) =>
        new(Settings(), 1, Setup(start, redExtra), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static BattleSection First(BattleState state) => state.Sides[0].Brigades[0].Sections[0];

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Steps(BattleState state, int count)
    {
        for (var i = 0; i < count; i++) state.Advance();
    }

    private static void Rejected(BattleState state, IBattleCommand command)
    {
        var before = state.ComputeHash();
        var logged = state.Log.Count;
        Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(before, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    [Fact]
    public void CMD_005_a_section_walks_to_its_waypoints_in_order()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(3, 0), At(3, 2)));
        var section = First(state);

        Steps(state, 1);
        Assert.Equal(At(1, 0), section.Position);
        Steps(state, 2);
        Assert.Equal(At(3, 0), section.Position);
        Steps(state, 2);
        Assert.Equal(At(3, 2), section.Position);
        Assert.Empty(section.Waypoints);
        Assert.Equal(default, state.Sides[1].Brigades[0].Sections[0].Position);
    }

    [Fact]
    public void CMD_005_a_diagonal_walk_arrives_exactly_at_walking_speed()
    {
        // The two Sections start together: silenced, so neither side loses on the way (VIC-001).
        var state = Battle().HoldFire();
        Do(state, new MoveCommand(0, At(30, 40)));

        Steps(state, 25);
        Assert.InRange((First(state).Position - At(15, 20)).Length.Raw, 0, 100);
        Steps(state, 26);
        Assert.Equal(At(30, 40), First(state).Position);
    }

    [Fact]
    public void CMD_005_a_move_with_no_waypoints_is_rejected() => Rejected(Battle(), new MoveCommand(0));

    [Fact]
    public void CMD_005_a_waypoint_out_of_numeric_range_is_rejected_before_anything_changes()
    {
        Rejected(Battle(), new MoveCommand(0, At(20000, 0)));
        Rejected(Battle(), new MoveCommand(0, At(0, -20000)));
        Assert.Throws<ArgumentException>(() => Battle(At(30000, 0)));

        var corner = Battle(At(-16384, -16384));
        Do(corner, new MoveCommand(0, At(16384, 16384)));
        Steps(corner, 3);
        Assert.True(First(corner).Position.X > Fixed.FromInt(-16384));
    }

    [Fact]
    public void CMD_006_stop_with_waypoints_finishes_them_and_holds_at_the_last()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(2, 0), At(2, 2)));
        Do(state, new StopCommand(0));
        Assert.True(First(state).StopPending);

        Steps(state, 10);

        Assert.Equal(At(2, 2), First(state).Position);
        Assert.Equal(SectionOrder.Holding, First(state).Order);
        Assert.False(First(state).StopPending);
    }

    [Fact]
    public void CMD_006_stop_with_no_waypoints_holds_where_it_is()
    {
        var state = Battle(At(4, 5));
        Do(state, new StopCommand(0));
        Steps(state, 5);

        Assert.Equal(At(4, 5), First(state).Position);
        Assert.Equal(SectionOrder.Holding, First(state).Order);
    }

    [Fact]
    public void CMD_006_a_move_ends_a_hold()
    {
        var state = Battle();
        Do(state, new StopCommand(0));
        Do(state, new MoveCommand(0, At(2, 0)));
        Steps(state, 3);

        Assert.Equal(At(2, 0), First(state).Position);
        Assert.Equal(SectionOrder.DefaultBehaviour, First(state).Order);
    }

    [Fact]
    public void CMD_007_cleared_waypoints_are_not_walked_to_and_the_section_returns_to_default_behaviour()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(5, 0), At(5, 5)));
        Steps(state, 2);
        Do(state, new ClearWaypointsCommand(0));
        Steps(state, 10);

        Assert.Equal(At(2, 0), First(state).Position);
        Assert.Empty(First(state).Waypoints);
        Assert.Equal(SectionOrder.DefaultBehaviour, First(state).Order);
    }

    [Fact]
    public void CMD_007_clearing_with_a_pending_stop_holds_where_it_is()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(5, 0)));
        Do(state, new StopCommand(0));
        Steps(state, 2);
        Do(state, new ClearWaypointsCommand(0));
        Steps(state, 10);

        Assert.Equal(At(2, 0), First(state).Position);
        Assert.Equal(SectionOrder.Holding, First(state).Order);
    }

    [Fact]
    public void CMD_012_after_the_last_waypoint_with_no_stop_a_section_returns_to_default_behaviour()
    {
        var state = Battle();
        Assert.Equal(SectionOrder.DefaultBehaviour, First(state).Order);
        Do(state, new MoveCommand(0, At(2, 0)));
        Assert.Equal(SectionOrder.Moving, First(state).Order);

        Steps(state, 2);

        Assert.Equal(SectionOrder.DefaultBehaviour, First(state).Order);
    }

    [Fact]
    public void CMD_016_a_command_naming_a_section_that_does_not_exist_is_rejected()
    {
        foreach (var id in new[] { -1, 2 })
        {
            Rejected(Battle(), new MoveCommand(id, At(1, 0)));
            Rejected(Battle(), new StopCommand(id));
            Rejected(Battle(), new ClearWaypointsCommand(id));
        }
    }

    [Fact]
    public void CMD_016_a_destroyed_section_takes_no_orders_and_does_not_walk()
    {
        // A second red Section keeps the battle running (VIC-001).
        var state = Battle(redExtra: TestBystander.At(1000, 1000));
        Do(state, new MoveCommand(0, At(5, 0)));
        First(state).Damage(Fixed.FromInt(100));
        Steps(state, 3);

        Assert.Null(state.Report);
        Assert.Equal(default, First(state).Position);
        Rejected(state, new StopCommand(0));
    }

    [Fact]
    public void CMD_020_a_further_move_appends_its_waypoints()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(2, 0)));
        Do(state, new MoveCommand(0, At(2, 2)));

        Assert.Equal(new[] { At(2, 0), At(2, 2) }, First(state).Waypoints);
    }

    [Fact]
    public void CMD_020_a_move_over_the_cap_is_rejected_and_the_queue_is_unchanged()
    {
        var state = Battle();
        Rejected(state, new MoveCommand(0, At(1, 0), At(2, 0), At(3, 0)));
        Do(state, new MoveCommand(0, At(2, 0)));
        Rejected(state, new MoveCommand(0, At(3, 0), At(4, 0)));

        Assert.Equal(new[] { At(2, 0) }, First(state).Waypoints);
    }

    [Fact]
    public void HIE_007_every_order_names_a_section_and_none_names_a_unit()
    {
        var commands = typeof(IBattleCommand).Assembly.GetTypes()
            .Where(t => typeof(IBattleCommand).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface).ToList();

        Assert.NotEmpty(commands);
        // An Officer is its own Unit, in no Section (HIE-006), and takes its own actions (PCH-009). Choosing the
        // Officer to play is no order (PCH-002), nor is handing it to the AI and back (CMD-004). An Officer no player
        // controls is ordered by its own number (CMD-018). Finishing deployment is a side's, and no order (DEP-001).
        Assert.All(commands.Except(new[]
            { typeof(ChooseOfficerCommand), typeof(OfficerHandOverCommand), typeof(OfficerTakeBackCommand),
                typeof(FinishDeployingCommand) }), t => Assert.True(
            typeof(SectionCommand).IsAssignableFrom(t) || typeof(OfficerCommand).IsAssignableFrom(t)
            || typeof(OfficerOrderCommand).IsAssignableFrom(t), t.Name));
        Assert.All(commands.SelectMany(t => t.GetProperties()), p => Assert.DoesNotContain("Unit", p.Name));
    }

    [Fact]
    public void MUL_015_orders_replay_to_the_same_hash_and_the_hash_covers_them()
    {
        var state = Battle();
        Do(state, new MoveCommand(0, At(9, 3)));
        Steps(state, 3);
        var moving = state.ComputeHash();
        Do(state, new StopCommand(0));
        Assert.NotEqual(moving, state.ComputeHash());
        Steps(state, 3);

        var replayed = BattleState.Replay(Settings(), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules, state.Log, state.Step);

        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
        Assert.NotEqual(new MoveCommand(0, At(1, 0)).Canonical, new MoveCommand(0, At(0, 1)).Canonical);
    }

    [Fact]
    public void DLV_014_P_CMD_10_a_speed_too_slow_to_move_a_section_each_step_is_rejected()
    {
        static BattleSettings Slowest(int stepsPerSecond) => BattleSettings.Parse(
            "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":" + stepsPerSecond + ",\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":1,\"officer\":150}}");

        Assert.Throws<FormatException>(() => Slowest(1000)); // rounds down to no movement
        Assert.Throws<FormatException>(() => Slowest(400)); // too small to move on a diagonal

        var state = new BattleState(Slowest(300), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        Do(state, new MoveCommand(0, At(5, 5)));
        Steps(state, 1);
        Assert.NotEqual(default, First(state).Position);
    }

    [Fact]
    public void DLV_014_P_CMD_01_and_P_CMD_10_come_from_the_shipped_data_with_no_default()
    {
        var shipped = BattleSettings.LoadShipped();

        Assert.Equal(2, shipped.MaxWaypoints);
        Assert.All(SectionTypeTable.LoadShipped().All, t => Assert.True(shipped.WalkSpeed(t.Id) > 0));
        Assert.Throws<FormatException>(() => BattleSettings.Parse("{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-10\":{}}"));
        Assert.Throws<FormatException>(() => BattleSettings.Parse("{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2}"));
        Assert.Throws<FormatException>(() => shipped.WalkSpeed("nothing"));
    }
}
