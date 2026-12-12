using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleCoverTests
{
    // Rifle damage 3, no spread, next to cover within 3 m, low cover adds 20 points.
    private const string Json =
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"officer\":\"rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":100},\"P-CMD-06\":{\"rifle\":60},\"P-CMD-07\":{\"rifle\":0},\"P-CMD-08\":0," +
        "\"P-CMD-11\":{\"rifle\":1},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":3},\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200," +
        "\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":-1,\"casualty-health-percent\":2,\"friendly-destroyed\":-10,\"friendly-routed\":-5,\"enemy-destroyed\":5,\"officer-death\":-10,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":20,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":6}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static CoverObject Block(CoverHeight height, int fromX, int toX, int fromY = -6, int toY = 6) =>
        new(At(fromX, fromY), At(toX, toY), height);

    // Five riflemen in a line from south to north, the middle one on y = 0.
    private static SectionSetup Rifles(int x) =>
        new("riflemen", SectionTypeTable.LoadShipped().Get("riflemen").Health, At(x, 0), default);

    private static BattleSetup Setup(SectionSetup[] red, SectionSetup[] blue, FixedVector2? blueOfficer, CoverObject[] cover) =>
        new(new SideSetup("red", new[] { new BrigadeSetup(red.OrBystander(-500, 500), new BattleOfficerSetup("generic", At(-400, -400), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(blue.OrBystander(500, -500), new BattleOfficerSetup("generic", blueOfficer ?? At(400, 400), default, playerControlled: true)) }),
            new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, cover));

    private static BattleState Battle(BattleSetup setup, string json = Json) =>
        new(BattleSettings.Parse(json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    // A one-Unit Section at the origin shooting at a Section 20 m east, or the other way.
    private static BattleState Duel(params CoverObject[] cover) => Battle(Setup(
        new[] { new SectionSetup("riflemen", 2, At(0, 0), default) }, new[] { Rifles(20) }, null, cover));

    private static BattleShot Fire(BattleState state, int id, FixedVector2 aim)
    {
        var before = state.Shots.Count;
        var result = state.ApplyCommand(new FireCommand(id, aim));
        Assert.True(result.Accepted, result.Reason);
        return state.Shots.Skip(before).First();
    }

    // The health one rifle shot takes off the Section 20 m away.
    private static Fixed Taken(params CoverObject[] cover)
    {
        var state = Duel(cover);
        var target = state.Sections.Last();
        var before = target.Health;
        Assert.Same(target, Fire(state, 0, At(20, 0)).Section);
        return before - target.Health;
    }

    // Fixed-point may be out by a few 1/65536ths.
    private static void AssertRifle(decimal share, Fixed taken)
    {
        var expected = (long)(3m * share * Fixed.One.Raw);
        Assert.InRange(taken.Raw, expected - 4, expected + 4);
    }

    private static decimal OwnDefence => SectionTypeTable.LoadShipped().Get("riflemen").Defence;

    [Theory]
    [InlineData(0, 20)]
    [InlineData(20, 0)]
    public void HIE_017_tall_cover_stops_a_shot_from_either_side(int from, int to)
    {
        var wall = Block(CoverHeight.Tall, 17, 18);
        var state = Battle(Setup(new[] { Rifles(from) }, new[] { Rifles(to) }, null, new[] { wall }));
        var shot = Fire(state, 0, At(to, 0));

        Assert.Equal(ShotHitKind.Cover, shot.Kind);
        Assert.Same(wall, shot.Cover);
        Assert.Equal(Fixed.Zero, shot.Damage);
    }

    [Fact]
    public void HIE_017_a_shot_passes_over_low_cover()
    {
        var shot = Fire(Duel(Block(CoverHeight.Low, 8, 10)), 0, At(20, 0));
        Assert.Equal(ShotHitKind.Unit, shot.Kind);
        Assert.Null(shot.Cover);

        var missed = Fire(Duel(Block(CoverHeight.Low, 8, 10)), 0, At(0, 100));
        Assert.Equal(ShotHitKind.Nothing, missed.Kind);
    }

    [Theory]
    [InlineData(18, 19)] // just in front of the target
    [InlineData(15, 17)] // exactly P-CMD-04 away
    [InlineData(19, 21)] // the target stands in it
    public void HIE_017_a_target_next_to_low_cover_the_shot_crossed_gets_P_HIE_05_added_to_its_defence(int fromX, int toX)
    {
        AssertRifle(1m - OwnDefence - 0.20m, Taken(Block(CoverHeight.Low, fromX, toX)));
    }

    [Fact]
    public void HIE_017_two_crossed_blocks_next_to_the_target_add_P_HIE_05_once()
    {
        AssertRifle(1m - OwnDefence - 0.20m,
            Taken(Block(CoverHeight.Low, 17, 18), Block(CoverHeight.Low, 18, 19)));
    }

    [Theory]
    [InlineData(21, 23, -6, 6)]  // behind the target
    [InlineData(18, 22, 1, 3)]   // beside the shot's line
    [InlineData(14, 16, -6, 6)]  // crossed, but more than P-CMD-04 from the target
    [InlineData(1, 2, -6, 6)]    // next to the shooter only
    public void HIE_017_a_target_gets_no_extra_defence_from_low_cover_not_both_crossed_and_next_to_it(
        int fromX, int toX, int fromY, int toY)
    {
        AssertRifle(1m - OwnDefence, Taken(Block(CoverHeight.Low, fromX, toX, fromY, toY)));
    }

    [Theory]
    [InlineData(12, 28)] // deeper than P-CMD-04 from every edge
    [InlineData(20, 28)] // on its edge, so the shot lands before reaching the block
    public void HIE_017_a_target_inside_low_cover_hit_from_outside_it_gets_P_HIE_05(int fromX, int toX)
    {
        AssertRifle(1m - OwnDefence - 0.20m, Taken(Block(CoverHeight.Low, fromX, toX, -8, 8)));
    }

    [Theory]
    [InlineData(2, 28)] // the shooter is next to the block the target is inside
    [InlineData(3, 22)]
    public void HIE_017_a_target_inside_low_cover_the_shooter_is_only_next_to_gets_P_HIE_05(int fromX, int toX)
    {
        AssertRifle(1m - OwnDefence - 0.20m, Taken(Block(CoverHeight.Low, fromX, toX)));
    }

    [Fact]
    public void HIE_017_a_shot_from_inside_the_targets_low_cover_meets_no_extra_defence()
    {
        AssertRifle(1m - OwnDefence, Taken(Block(CoverHeight.Low, -1, 28)));
    }

    [Theory]
    [InlineData(-1, 1)]  // the shooter is inside it
    [InlineData(-1, 17)] // inside it, with the target next to it
    public void HIE_017_the_shooters_own_low_cover_gives_its_target_no_bonus(int fromX, int toX)
    {
        AssertRifle(1m - OwnDefence, Taken(Block(CoverHeight.Low, fromX, toX)));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(20, 0)]
    public void HIE_017_two_sections_next_to_one_low_wall_both_get_P_HIE_05(int from, int to)
    {
        // Exactly P-CMD-04 from both sides.
        var state = Battle(Setup(new[] { new SectionSetup("riflemen", 2, At(from, 0), default) },
            new[] { new SectionSetup("riflemen", 2, At(to, 0), default) }, null,
            new[] { Block(CoverHeight.Low, 3, 17) }));
        var shot = Fire(state, 0, At(to, 0));

        Assert.Same(state.Sections.Last(), shot.Section);
        Assert.Equal(Fixed.FromRatio(20, 100), shot.LowCoverDefence);
    }

    [Fact]
    public void HIE_017_the_targets_other_low_cover_still_counts_when_the_shooter_has_its_own()
    {
        AssertRifle(1m - OwnDefence - 0.20m,
            Taken(Block(CoverHeight.Low, 1, 2), Block(CoverHeight.Low, 18, 19)));
    }

    [Fact]
    public void HIE_017_it_is_the_struck_unit_that_must_be_next_to_the_cover()
    {
        // Next to the Section's end Unit (y = 4) and crossed by nothing aimed at the middle one.
        AssertRifle(1m - OwnDefence, Taken(Block(CoverHeight.Low, 18, 19, 3, 6)));
    }

    [Theory]
    [InlineData(true, 0.8)]
    [InlineData(false, 1.0)]
    public void HIE_017_an_officer_behind_crossed_low_cover_gets_P_HIE_05(bool crossed, double share)
    {
        var cover = crossed ? Block(CoverHeight.Low, 18, 19) : Block(CoverHeight.Low, 21, 22);
        var state = Battle(Setup(new[] { new SectionSetup("riflemen", 2, At(0, 0), default) },
            Array.Empty<SectionSetup>(), At(20, 0), new[] { cover }));
        var officer = state.Sides[1].Brigades[0].Officer;
        var before = officer.Health;
        Assert.Same(officer, Fire(state, 0, At(20, 0)).Officer);

        AssertRifle((decimal)share, before - officer.Health);
    }

    [Fact]
    public void HIE_017_an_officers_shot_meets_the_same_low_cover_defence()
    {
        var state = Battle(new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(new[] { TestBystander.At(-500, 500) }, new BattleOfficerSetup("generic", At(0, 0), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(new[] { Rifles(20) }, new BattleOfficerSetup("generic", At(400, 400), default, playerControlled: true)) }),
            new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, Block(CoverHeight.Low, 18, 19))));
        var target = state.Sides[1].Brigades[0].Sections[0];
        var before = target.Health;
        Assert.True(state.ApplyCommand(new OfficerFireCommand(0)).Accepted);

        AssertRifle(1m - OwnDefence - 0.20m, before - target.Health);
    }

    [Fact]
    public void MUL_015_cover_height_is_written_to_the_log_and_hashed()
    {
        var low = Duel(Block(CoverHeight.Low, 8, 10));
        Assert.NotEqual(low.ComputeHash(), Duel(Block(CoverHeight.Tall, 8, 10)).ComputeHash());

        var log = BattleLogFile.Write(low);
        BattleState Load(string text, string json = Json) =>
            BattleLogFile.Replay(text, BattleSettings.Parse(json), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(CoverHeight.Low, Assert.Single(Load(log).Map.Cover).Height);
        Assert.Equal(low.ComputeHash(), Load(log).ComputeHash());
        Assert.Equal(BattleLogError.Malformed,
            Assert.Throws<BattleLogException>(() => Load(log.Replace("\"Low\"", "\"1\""))).Error);
        Assert.Equal(BattleLogError.DataMismatch,
            Assert.Throws<BattleLogException>(() => Load(log, Json.Replace("\"P-HIE-05\":20", "\"P-HIE-05\":21"))).Error);
    }

    [Fact]
    public void DLV_014_P_HIE_05_comes_from_data()
    {
        Assert.Equal(20, BattleSettings.LoadShipped().LowCoverDefence);
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"P-HIE-05\"", "\"other\"")));
    }
}
