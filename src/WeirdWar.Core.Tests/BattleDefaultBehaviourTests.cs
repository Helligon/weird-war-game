using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleDefaultBehaviourTests
{
    // 10 steps a second, one firing every 10 steps, range 50, no spread; "taking fire" lasts 5 s (50 steps).
    private const string Json =
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000}," +
        "\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"officer\":\"rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":50},\"P-CMD-06\":{\"rifle\":60},\"P-CMD-07\":{\"rifle\":0},\"P-CMD-08\":0," +
        "\"P-CMD-11\":{\"rifle\":1},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":1},\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200," +
        "\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":0,\"casualty-health-percent\":2,\"friendly-destroyed\":0,\"friendly-routed\":0,\"enemy-destroyed\":0,\"officer-death\":0,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":0,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":30}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // A Section of one Unit.
    private static SectionSetup Rifles(int x, int y) =>
        new("riflemen", SectionTypeTable.LoadShipped().Get("riflemen").HealthPerUnit, At(x, y), default);

    // Section ids run through red then blue, in the order given.
    private static BattleState Battle(SectionSetup[] red, SectionSetup[] blue, FixedVector2? blueOfficer = null,
        params DefenceArea[] defences)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, defences);
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(red, new BattleOfficerSetup("generic", At(-400, -400), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(blue.OrBystander(500, -500), new BattleOfficerSetup("generic", blueOfficer ?? At(400, 400), default, playerControlled: true)) }),
            map);
        return new BattleState(BattleSettings.Parse(Json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
    }

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    // Section 0's shots in one step.
    private static BattleShot Shot(BattleState state)
    {
        state.Advance();
        return Assert.Single(state.Shots, s => s.ShooterSectionId == 0);
    }

    private static void Wait(BattleState state, int steps)
    {
        for (var i = 0; i < steps; i++) state.Advance();
    }

    [Fact]
    public void DAI_006_a_section_with_no_orders_fires_at_the_nearest_enemy_in_range()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(0, 40), Rifles(30, 0) });

        Assert.Same(Section(state, 2), Shot(state).Section);
    }

    [Fact]
    public void DAI_006_a_section_with_no_orders_does_not_fire_out_of_range()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(60, 0) });
        Wait(state, 1);

        Assert.DoesNotContain(state.Shots, s => s.ShooterSectionId == 0);
    }

    [Fact]
    public void DAI_006_an_enemy_attacking_it_is_preferred_until_it_is_no_longer_taking_fire_from_it()
    {
        // Section 2 is further off than Section 1, and fires once.
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(30, 0), Rifles(0, 40) }).HoldFire(1, 2);
        state.Ready(2);
        Do(state, new FireCommand(2, At(0, 0)));
        state.HoldFire(2);

        Assert.Same(Section(state, 2), Shot(state).Section);

        // P-MOR-09: after 5 seconds it is the nearest again.
        state.HoldFire(0);
        Wait(state, 50);
        state.Ready(0);
        Assert.Same(Section(state, 1), Shot(state).Section);
    }

    [Fact]
    public void DAI_006_an_enemy_officer_counts_as_an_enemy()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(0, 40) }, blueOfficer: At(20, 0));

        Assert.Equal(ShotHitKind.Officer, Shot(state).Kind);
    }

    [Fact]
    public void DAI_006_an_enemy_officer_that_has_hit_it_is_preferred()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(20, 0) }, blueOfficer: At(0, 40));
        Do(state, new OfficerAimCommand(1, FixedAngle.FromDegrees(-90)));
        Do(state, new OfficerFireCommand(1));

        Assert.Equal(ShotHitKind.Officer, Shot(state).Kind);
    }

    [Fact]
    public void DAI_006_the_default_returns_once_the_ordered_target_is_destroyed()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(30, 0), Rifles(0, 40) });
        Do(state, new TargetCommand(0, 1));
        Section(state, 1).Damage(Section(state, 1).Health);

        Assert.Same(Section(state, 2), Shot(state).Section);
    }

    [Fact]
    public void DAI_004_a_section_holding_after_stop_does_not_move_and_fires_at_enemies_in_range()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(30, 0), TestBystander.At(500, -500) });
        Do(state, new StopCommand(0));

        Assert.Same(Section(state, 1), Shot(state).Section);
        Wait(state, 20);
        Assert.Equal(At(0, 0), Section(state, 0).Position);
        Assert.Equal(SectionOrder.Holding, Section(state, 0).Order);
        Assert.Null(state.Report);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DAI_004_a_holding_section_that_cannot_reach_its_order_fires_at_enemies_in_range(bool ground)
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(200, 0), Rifles(0, 30) });
        Do(state, new StopCommand(0));
        Do(state, ground ? new TargetGroundCommand(0, At(200, 0), Fixed.One) : new TargetCommand(0, 1));

        Assert.Same(Section(state, 2), Shot(state).Section);
        Assert.Equal(At(0, 0), Section(state, 0).Position);
    }

    [Fact]
    public void DAI_003_a_section_with_no_orders_in_defences_holds_its_position()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 100) }, new[] { Rifles(80, 0), TestBystander.At(500, -500) },
            defences: new DefenceArea(At(-5, -5), At(5, 5)));
        Assert.True(Section(state, 0).HoldsByDefault);
        Assert.False(Section(state, 1).HoldsByDefault);

        Wait(state, 50);

        Assert.Equal(At(0, 0), Section(state, 0).Position);
        Assert.Null(state.Report);
    }

    [Fact]
    public void DAI_003_a_section_that_moves_into_defences_holds_there_and_an_order_replaces_the_default()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 10) }, Array.Empty<SectionSetup>(),
            defences: new DefenceArea(At(8, -2), At(12, 2)));
        Do(state, new MoveCommand(0, At(10, 0)));
        Assert.False(Section(state, 0).HoldsByDefault);
        Wait(state, 10);
        Assert.True(Section(state, 0).HoldsByDefault);

        Do(state, new ProtectCommand(0, 1));
        Assert.False(Section(state, 0).HoldsByDefault);
    }

    [Fact]
    public void DAI_003_defences_are_hashed_and_written_in_the_log()
    {
        var plain = Battle(new[] { Rifles(0, 0) }, Array.Empty<SectionSetup>());
        var state = Battle(new[] { Rifles(0, 0) }, Array.Empty<SectionSetup>(), defences: new DefenceArea(At(-5, -5), At(5, 5)));
        Assert.NotEqual(plain.ComputeHash(), state.ComputeHash());

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
        Assert.True(Section(replayed, 0).HoldsByDefault);
    }

    [Fact]
    public void DAI_002_a_section_with_no_orders_under_fire_does_not_move_or_gain_orders()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 10), TestBystander.At(-500, 500) }, new[] { Rifles(30, 0), Rifles(30, 5), Rifles(30, -5) });

        for (var i = 0; i < 30; i++)
        {
            state.Advance();
            var section = Section(state, 0);
            Assert.Equal(At(0, 0), section.Position);
            Assert.Equal(SectionOrder.DefaultBehaviour, section.Order);
            Assert.Null(section.Target);
            Assert.Null(section.Protected);
            if (section.IsDestroyed || section.IsRouting) break;
        }
        Assert.Null(state.Report);
    }
}
