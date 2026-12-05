using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerOrderTests
{
    // 10 steps a second: an Officer walks 1 m a step and sprints 2 m.
    private static readonly string Json = "{" + TestWeapons.Json("riflemen") +
        "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // Red has Officer 0, uncontrolled, with a Section to keep up with, and Officer 1, the player's. Blue has Officer 2.
    private static BattleSetup Setup(bool choose = false) => new(
        new SideSetup("red", new[]
        {
            new BrigadeSetup(new[] { new SectionSetup("riflemen", 10, At(0, 60), default) },
                new BattleOfficerSetup("generic", At(0, 0), default, false), baseMorale: 100),
            new BrigadeSetup(Array.Empty<SectionSetup>(), new BattleOfficerSetup("generic", At(200, 0), default, !choose)),
        }, choose),
        new SideSetup("blue", new[] { new BrigadeSetup(new[] { TestBystander.At(-500, -500) },
            new BattleOfficerSetup("generic", At(400, 400), default, true)) }),
        new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East));

    private static BattleState Battle(bool choose = false) =>
        new BattleState(BattleSettings.Parse(Json), 1, Setup(choose), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules).HoldFire().HoldStill();

    private static BattleOfficer Officer(BattleState state, int id = 0) => state.Officers.Single(o => o.Id == id);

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

    private static IBattleCommand[] AllOrders(int id) => new IBattleCommand[]
    {
        new OfficerWaypointsCommand(id, At(5, 0)), new OfficerHoldCommand(id), new OfficerClearWaypointsCommand(id),
        new OfficerFallBackCommand(id),
    };

    [Fact]
    public void CMD_018_an_uncontrolled_officer_walks_its_waypoints_then_returns_to_default()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, At(3, 0), At(3, -2)));
        var officer = Officer(state);

        Steps(state, 1);
        Assert.Equal(At(1, 0), officer.Position);
        Steps(state, 2);
        Assert.Equal(At(3, 0), officer.Position);
        Steps(state, 2);
        Assert.Equal(At(3, -2), officer.Position);
        Assert.Equal(SectionOrder.DefaultBehaviour, officer.Order);
        // DAI-005: back towards its Section at (0, 60).
        Steps(state, 1);
        Assert.True(officer.Position.Y > Fixed.FromInt(-2));
    }

    [Fact]
    public void CMD_018_CMD_024_CMD_025_a_sprinted_move_is_faster_and_does_not_fire()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, true, At(6, 0)));

        Steps(state, 1);

        Assert.Equal(At(2, 0), Officer(state).Position);
        Assert.True(Officer(state).IsSprinting);
        Assert.NotNull(Officer(state).CannotFire(state.Step));
        Steps(state, 2);
        Assert.False(Officer(state).IsSprinting);
    }

    [Fact]
    public void CMD_018_CMD_006_stop_after_a_move_holds_the_final_position()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, At(3, 0)));
        Do(state, new OfficerHoldCommand(0));
        Assert.True(Officer(state).StopPending);
        Do(state, new OfficerWaypointsCommand(0, At(3, -2)));

        Steps(state, 20);

        Assert.Equal(At(3, -2), Officer(state).Position);
        Assert.Equal(SectionOrder.Holding, Officer(state).Order);
        // CMD-006: a Move ends a hold.
        Do(state, new OfficerWaypointsCommand(0, At(5, -2)));
        Steps(state, 2);
        Assert.Equal(At(5, -2), Officer(state).Position);
        Assert.False(Officer(state).StopPending);
        Assert.Equal(SectionOrder.DefaultBehaviour, Officer(state).Order);
    }

    [Fact]
    public void CMD_018_CMD_006_stop_with_no_waypoints_holds_on_the_spot()
    {
        var state = Battle();
        Do(state, new OfficerHoldCommand(0));

        Steps(state, 5);

        Assert.Equal(At(0, 0), Officer(state).Position);
        Assert.Equal(SectionOrder.Holding, Officer(state).Order);
    }

    [Fact]
    public void CMD_018_CMD_007_clear_waypoints_drops_them_and_keeps_a_pending_stop()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, At(30, 0)));
        Steps(state, 1);
        Do(state, new OfficerClearWaypointsCommand(0));
        Assert.Empty(Officer(state).Waypoints);
        Assert.Equal(SectionOrder.DefaultBehaviour, Officer(state).Order);

        Do(state, new OfficerWaypointsCommand(0, At(30, 0)));
        Do(state, new OfficerHoldCommand(0));
        Do(state, new OfficerClearWaypointsCommand(0));
        var held = Officer(state).Position;
        Steps(state, 5);

        Assert.Equal(held, Officer(state).Position);
        Assert.Equal(SectionOrder.Holding, Officer(state).Order);
    }

    [Fact]
    public void CMD_018_CMD_011_fall_back_goes_to_the_own_edge_and_holds()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, At(30, 0), At(30, 30)));
        Do(state, new OfficerFallBackCommand(0));
        Assert.Equal(At(-500, 0), Assert.Single(Officer(state).Waypoints));

        Steps(state, 510);

        Assert.Equal(At(-500, 0), Officer(state).Position);
        Assert.Equal(SectionOrder.Holding, Officer(state).Order);
    }

    [Fact]
    public void CMD_018_CMD_005_CMD_020_a_bad_move_is_rejected()
    {
        var state = Battle();
        Rejected(state, new OfficerWaypointsCommand(0));
        Rejected(state, new OfficerWaypointsCommand(0, At(600, 0)));
        Do(state, new OfficerWaypointsCommand(0, At(3, 0), At(4, 0)));
        Rejected(state, new OfficerWaypointsCommand(0, At(5, 0)));
    }

    [Fact]
    public void CMD_018_orders_to_the_players_officer_a_dead_one_or_none_are_rejected_and_not_logged()
    {
        var state = Battle();
        foreach (var command in AllOrders(1)) Rejected(state, command);
        foreach (var command in AllOrders(9)) Rejected(state, command);
        Officer(state).Damage(Officer(state).Health);
        foreach (var command in AllOrders(0)) Rejected(state, command);
    }

    [Fact]
    public void CMD_018_PCH_003_an_officer_the_player_takes_over_drops_its_orders()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, true, At(30, 0)));
        Do(state, new OfficerHoldCommand(0));

        Officer(state, 1).Damage(Officer(state, 1).Health);

        Assert.True(Officer(state).IsPlayerControlled);
        Assert.Empty(Officer(state).Waypoints);
        Assert.Equal(SectionOrder.DefaultBehaviour, Officer(state).Order);
        Assert.False(Officer(state).IsSprinting);
        Steps(state, 3);
        Assert.Equal(At(0, 0), Officer(state).Position);
    }

    [Fact]
    public void CMD_018_PCH_002_an_officer_the_player_chooses_drops_its_orders()
    {
        var state = Battle(choose: true);
        Do(state, new OfficerWaypointsCommand(0, true, At(30, 0)));
        Do(state, new OfficerHoldCommand(0));
        Assert.True(Officer(state).IsSprinting);

        Do(state, new ChooseOfficerCommand(0));

        Assert.Empty(Officer(state).Waypoints);
        Assert.False(Officer(state).IsSprinting);
        Assert.Equal(SectionOrder.DefaultBehaviour, Officer(state).Order);
    }

    [Fact]
    public void CMD_018_MUL_015_a_log_with_officer_orders_replays_to_the_same_hash()
    {
        var state = new BattleState(BattleSettings.Parse(Json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules);
        Do(state, new OfficerWaypointsCommand(0, true, At(30, 0), At(30, 30)));
        Do(state, new OfficerHoldCommand(0));
        Steps(state, 3);
        Do(state, new OfficerClearWaypointsCommand(0));
        Do(state, new OfficerFallBackCommand(0));
        Do(state, new OfficerWaypointsCommand(0, At(3, 3)));
        Steps(state, 3);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }
}
