using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleDefaultMovementTests
{
    // 10 steps a second, walking 1 m a step, range 50, nearby cover 25, next to cover 3.
    private const string Json =
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"heavy-infantry\":2000,\"officer\":2000}," +
        "\"P-CMD-10\":{\"riflemen\":1000,\"heavy-infantry\":1000,\"officer\":1000}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"heavy-infantry\":\"rifle\",\"officer\":\"rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":50},\"P-CMD-06\":{\"rifle\":60},\"P-CMD-07\":{\"rifle\":0},\"P-CMD-08\":0," +
        "\"P-CMD-11\":{\"rifle\":1},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":1},\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200," +
        "\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":0,\"casualty-health-percent\":2,\"friendly-destroyed\":0,\"friendly-routed\":0,\"enemy-destroyed\":0,\"officer-death\":0,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":0,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":30}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static CoverObject Block(int fromX, int fromY, int toX, int toY) => new(At(fromX, fromY), At(toX, toY));

    // A Section of one Unit.
    private static SectionSetup One(string type, int x, int y) =>
        new(type, SectionTypeTable.LoadShipped().Get(type).HealthPerUnit, At(x, y), default);

    private static SectionSetup Rifles(int x, int y) => One("riflemen", x, y);

    // Section ids run through red then blue, in the order given. Red's Officer is behind its Sections.
    private static BattleState Battle(SectionSetup[] red, SectionSetup[] blue, CoverObject[]? cover = null,
        DefenceArea[]? defences = null, FixedVector2? blueOfficer = null, string json = Json)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East,
            defences ?? Array.Empty<DefenceArea>(), cover ?? Array.Empty<CoverObject>());
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(red, new BattleOfficerSetup("generic", At(-400, 0), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(blue.OrBystander(500, -500), new BattleOfficerSetup("generic", blueOfficer ?? At(400, 0), default, playerControlled: true)) }),
            map);
        return new BattleState(BattleSettings.Parse(json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
    }

    // One red Section at the origin, and an enemy to the east that only stands there.
    private static BattleState Facing(int enemyX, params CoverObject[] cover) =>
        Battle(new[] { Rifles(0, 0) }, new[] { Rifles(enemyX, 0) }, cover).HoldFire().HoldStill(1);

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

    [Fact]
    public void DAI_001_with_no_orders_and_no_enemy_in_range_a_section_moves_towards_the_enemy_until_in_range()
    {
        var state = Facing(80);
        Steps(state, 1);
        Assert.Equal(At(1, 0), Section(state, 0).Position);

        Steps(state, 60);
        Assert.Equal(At(30, 0), Section(state, 0).Position);
        Assert.Equal(SectionOrder.DefaultBehaviour, Section(state, 0).Order);
    }

    [Fact]
    public void DAI_001_an_enemy_officer_is_an_enemy_to_move_towards()
    {
        var state = Battle(new[] { Rifles(0, 0) }, Array.Empty<SectionSetup>(), blueOfficer: At(0, 60)).HoldFire();
        Steps(state, 30);

        Assert.Equal(At(0, 10), Section(state, 0).Position);
    }

    [Theory]
    [InlineData(40)] // enemy already in range
    [InlineData(55)] // in range from the cover
    public void DAI_001_cover_within_P_DAI_01_that_needs_no_backing_away_is_taken_and_kept(int enemyX)
    {
        var state = Facing(enemyX, Block(10, 5, 14, 9));
        Steps(state, 40);

        Assert.Equal(At(10, 5), Section(state, 0).Position);
        Assert.Same(state.Map.Cover[0], Section(state, 0).Cover);
    }

    [Fact]
    public void DAI_001_cover_further_than_P_DAI_01_is_not_taken()
    {
        var state = Facing(40, Block(26, 0, 30, 4));
        Steps(state, 10);

        Assert.Equal(At(0, 0), Section(state, 0).Position);
        Assert.Null(Section(state, 0).Cover);
    }

    [Theory]
    [InlineData(-14, -2, -10, 2)] // behind
    [InlineData(-2, 10, 2, 14)]   // straight to the side, which ends further off
    public void DAI_001_a_section_does_not_back_away_to_reach_cover(int fromX, int fromY, int toX, int toY)
    {
        var inRange = Facing(40, Block(fromX, fromY, toX, toY));
        Steps(inRange, 10);
        Assert.Equal(At(0, 0), Section(inRange, 0).Position);

        var outOfRange = Facing(80, Block(fromX, fromY, toX, toY));
        Steps(outOfRange, 1);
        Assert.Equal(At(1, 0), Section(outOfRange, 0).Position);
    }

    [Fact]
    public void DAI_001_a_section_on_cover_takes_it_where_it_stands_when_an_enemy_is_in_range()
    {
        var state = Facing(40, Block(-1, -1, 1, 1));
        Steps(state, 1);

        Assert.Equal(At(0, 0), Section(state, 0).Position);
        Assert.Same(state.Map.Cover[0], Section(state, 0).Cover);
    }

    [Fact]
    public void DAI_001_a_section_in_cover_with_an_enemy_in_range_stays_rather_than_hop_to_other_cover()
    {
        var state = Facing(40, Block(2, 2, 6, 5), Block(10, -2, 14, 2));
        Steps(state, 5);
        Assert.Equal(At(2, 2), Section(state, 0).Position);

        // The nearer block is listed first and taken; the one ahead is left alone.
        Steps(state, 20);
        Assert.Equal(At(2, 2), Section(state, 0).Position);
        Assert.Same(state.Map.Cover[0], Section(state, 0).Cover);
    }

    [Fact]
    public void DAI_001_a_section_in_cover_with_no_enemy_in_range_leaves_it_to_close_and_does_not_go_back()
    {
        var state = Facing(100, Block(10, -2, 14, 2));
        Steps(state, 10);
        Assert.Same(state.Map.Cover[0], Section(state, 0).Cover);

        var x = Section(state, 0).Position.X;
        for (var i = 0; i < 40; i++)
        {
            state.Advance();
            var next = Section(state, 0).Position.X;
            Assert.True(next > x || next == Fixed.FromInt(50));
            x = next;
        }
        Assert.Equal(At(50, 0), Section(state, 0).Position);
        Assert.Null(Section(state, 0).Cover);
    }

    [Fact]
    public void DAI_001_a_section_heading_for_cover_does_not_turn_back_to_cover_it_has_left()
    {
        var state = Battle(new[] { Rifles(0, 1) }, new[] { Rifles(100, -2) },
            new[] { Block(-5, -4, 10, 0), Block(12, 12, 16, 16) }).HoldFire().HoldStill(1);
        var visits = new List<CoverObject?> { null };
        for (var i = 0; i < 40; i++)
        {
            state.Advance();
            if (Section(state, 0).Cover != visits[^1]) visits.Add(Section(state, 0).Cover);
        }

        // Into the first block, out of it, into the second and out again: neither is taken twice.
        var (first, second) = (state.Map.Cover[0], state.Map.Cover[1]);
        Assert.Equal(new[] { null, first, null, second, null }, visits);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("stop")]
    [InlineData("target")]
    [InlineData("ground")]
    [InlineData("protect")]
    [InlineData("fallback")]
    public void DAI_002_an_order_stops_default_movement(string order)
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 3) }, new[] { Rifles(100, 0) }).HoldFire().HoldStill(1, 2);
        Steps(state, 2);
        var before = Section(state, 0).Position;
        Assert.NotEqual(At(0, 0), before);

        Do(state, order switch
        {
            "move" => new MoveCommand(0, new FixedVector2(before.X, Fixed.FromInt(20))),
            "stop" => new StopCommand(0),
            "target" => new TargetCommand(0, 2),
            "ground" => new TargetGroundCommand(0, At(100, 0), Fixed.One),
            "protect" => new ProtectCommand(0, 1),
            _ => new FallBackCommand(0),
        });
        Steps(state, 1);
        var after = Section(state, 0).Position;

        // Fall back walks west and Protect to its place in front of the ward, not along the default's line to the enemy.
        if (order == "fallback") Assert.True(after.X < before.X);
        // The ward is off the line to the enemy too.
        else if (order == "protect") Assert.True(after.Y > before.Y);
        // The Move is off the line to the enemy, so only the order can explain the step north.
        else if (order == "move") Assert.Equal(new FixedVector2(before.X, before.Y + Fixed.One), after);
        else Assert.Equal(before, after);
    }

    [Fact]
    public void DAI_002_after_an_order_the_default_picks_the_nearest_cover_not_the_one_it_was_making_for()
    {
        var state = Facing(100, Block(10, -1, 12, 1), Block(6, -16, 8, -14));
        Steps(state, 1);
        Assert.Equal(At(1, 0), Section(state, 0).Position);

        Do(state, new MoveCommand(0, At(0, -15)));
        for (var i = 0; i < 60 && Section(state, 0).Order == SectionOrder.Moving; i++) state.Advance();
        for (var i = 0; i < 60 && Section(state, 0).Cover == null; i++) state.Advance();

        Assert.Same(state.Map.Cover[1], Section(state, 0).Cover);
    }

    [Fact]
    public void DAI_002_once_the_ordered_target_is_destroyed_the_default_returns()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(100, 0), Rifles(0, 100) }).HoldFire().HoldStill(1, 2);
        Do(state, new TargetCommand(0, 1));
        Section(state, 1).Damage(Section(state, 1).Health);
        Steps(state, 1);

        Assert.Equal(At(0, 1), Section(state, 0).Position);
    }

    [Fact]
    public void DAI_003_a_section_in_defences_does_not_move_for_the_enemy_or_for_cover()
    {
        // The same two Sections, out of range and beside cover; only the first is in defences.
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 100) }, new[] { Rifles(80, 0), Rifles(80, 100) },
            new[] { Block(10, 5, 14, 9), Block(10, 105, 14, 109) },
            new[] { new DefenceArea(At(-5, -5), At(5, 5)) }).HoldFire().HoldStill(2, 3);
        Steps(state, 40);

        Assert.Equal(At(0, 0), Section(state, 0).Position);
        Assert.Null(Section(state, 0).Cover);
        Assert.NotEqual(At(0, 100), Section(state, 1).Position);
    }

    [Fact]
    public void DAI_003_a_section_whose_target_is_destroyed_holds_in_defences()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(100, 0), Rifles(0, 100) },
            defences: new[] { new DefenceArea(At(-5, -5), At(5, 5)) }).HoldFire().HoldStill(1, 2);
        Do(state, new TargetCommand(0, 1));
        Section(state, 1).Damage(Section(state, 1).Health);
        Steps(state, 5);

        Assert.True(Section(state, 0).HoldsByDefault);
        Assert.Equal(At(0, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_019_a_heavy_section_does_not_fire_while_moving_by_default()
    {
        var state = Battle(new[] { One("heavy-infantry", 0, 0) }, new[] { Rifles(52, 0) }).HoldStill(1);
        Steps(state, 2);

        Assert.Equal(At(2, 0), Section(state, 0).Position);
        Assert.DoesNotContain(state.Shots, s => s.ShooterSectionId == 0);
        Steps(state, 1);
        Assert.Contains(state.Shots, s => s.ShooterSectionId == 0);
    }

    [Fact]
    public void DLV_014_P_DAI_01_comes_from_data_with_no_default()
    {
        Assert.Equal(25, BattleSettings.LoadShipped().NearbyCoverDistance);
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"P-DAI-01\":25,", "")));
    }

    [Fact]
    public void MUL_017_the_hash_covers_P_DAI_01_and_default_movement()
    {
        BattleState Still(string json) => Battle(new[] { Rifles(0, 0) }, Array.Empty<SectionSetup>(), json: json);
        Assert.NotEqual(Still(Json).ComputeHash(), Still(Json.Replace("\"P-DAI-01\":25", "\"P-DAI-01\":26")).ComputeHash());

        // A walk to where it already stands: the states differ only in having moved by default.
        var moved = Still(Json);
        Section(moved, 0).Advance(At(0, 0), null);
        Assert.NotEqual(Still(Json).ComputeHash(), moved.ComputeHash());
    }

    [Fact]
    public void MUL_015_a_battle_with_default_movement_replays_to_the_same_hash()
    {
        BattleState Play() => Battle(new[] { Rifles(0, 0), TestBystander.At(-500, 500) },
            new[] { Rifles(83, 17), TestBystander.At(500, -500) }, new[] { Block(10, 5, 14, 9) });
        var played = Play();
        Steps(played, 5);
        Do(played, new StopCommand(2));
        Steps(played, 60);
        Assert.Null(played.Report);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(played), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.NotEqual(At(0, 0), Section(played, 0).Position);
        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
    }
}
