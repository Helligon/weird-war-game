using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleMoraleRecoveryTests
{
    // 30 steps a second, 1 point a second, doubled in cover by an Officer, under fire for 5 seconds.
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    private const int Second = 30;
    private const int Window = 5 * Second;

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static readonly int Full =
        SectionTypeTable.LoadShipped().Get("riflemen").MaxUnits * SectionTypeTable.LoadShipped().Get("riflemen").HealthPerUnit;

    private static SectionSetup Riflemen(FixedVector2 at) => new("riflemen", Full, at, default);

    // Red Section 0 stands by cover at the origin; blue Section 1 is 30 m off. Only the red Officer's place varies.
    private static BattleState Battle(int officerDistance = 90, string? json = null,
        SupplyState supply = SupplyState.Supplied, params SectionSetup[] redExtra) => new BattleState(BattleSettings.Parse(json ?? Json), 1,
        new BattleSetup(
            new SideSetup("red", new[]
            {
                new BrigadeSetup(redExtra.Prepend(Riflemen(At(0, 0))).ToArray(),
                    new BattleOfficerSetup("generic", At(-officerDistance, 0), default, playerControlled: true), baseMorale: 50, supply: supply),
            }),
            new SideSetup("blue", new[]
            {
                // Within 20 m of Section 0, so an enemy Officer is there to be ignored.
                new BrigadeSetup(new[] { Riflemen(At(30, 0)) }, new BattleOfficerSetup("generic", At(0, 10), default, playerControlled: true), baseMorale: 50),
            }),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East,
                new CoverObject(At(1, -1), At(2, 1)))),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules).HoldFire();

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Run(BattleState state, int steps)
    {
        for (var i = 0; i < steps; i++) state.Advance();
    }

    private static void TakeCover(BattleState state)
    {
        Assert.True(state.ApplyCommand(new MoveCommand(0, At(0, 0))).Accepted);
        state.Advance();
        Assert.NotNull(Section(state, 0).Cover);
    }

    [Fact]
    public void MOR_013_MOR_019_morale_recovers_1_point_a_second_while_not_taking_fire()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-20);

        Run(state, Second - 1);
        Assert.Equal(30, Section(state, 0).Morale);
        Run(state, 1);
        Assert.Equal(31, Section(state, 0).Morale);
        Run(state, 3 * Second);
        Assert.Equal(34, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_013_P_MOR_06_the_rate_comes_from_the_battle_data()
    {
        var state = Battle(json: Json.Replace("\"P-MOR-06\":1", "\"P-MOR-06\":3"));
        Section(state, 0).ChangeMorale(-20);

        Run(state, Second);

        Assert.Equal(33, Section(state, 0).Morale);
    }

    [Theory]
    [InlineData(SupplyState.Supplied, 50)]
    [InlineData(SupplyState.WellSupplied, 60)]
    [InlineData(SupplyState.Overextended, 40)]
    public void MOR_014_recovery_stops_at_the_morale_the_section_started_with(SupplyState supply, int start)
    {
        var state = Battle(supply: supply);
        Section(state, 0).ChangeMorale(-2);

        Run(state, 10 * Second);

        Assert.Equal(start, Section(state, 0).Morale);
        // Time spent at the maximum is not saved up.
        Section(state, 0).ChangeMorale(-2);
        Run(state, Second - 1);
        Assert.Equal(start - 2, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_014_recovery_does_not_take_away_morale_gained_above_the_start()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(5);

        Run(state, 10 * Second);

        Assert.Equal(55, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_014_a_section_an_enemy_section_fires_at_does_not_recover_until_the_fire_is_over()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-20);
        Run(state, Second - 1);

        // Fired at, hit or miss.
        state.Ready(1);
        Assert.True(state.ApplyCommand(new FireCommand(1, At(0, 0))).Accepted);
        state.HoldFire();
        var morale = Section(state, 0).Morale;
        Assert.True(Section(state, 0).IsTakingFire(state.Step));
        Run(state, Window);
        Assert.Equal(morale, Section(state, 0).Morale);
        Assert.True(Section(state, 0).IsTakingFire(state.Step));

        // The part of a second recovered before the fire is lost.
        Run(state, Second - 1);
        Assert.False(Section(state, 0).IsTakingFire(state.Step));
        Assert.Equal(morale, Section(state, 0).Morale);
        Run(state, 1);
        Assert.Equal(morale + 1, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_014_firing_does_not_put_the_shooter_under_fire()
    {
        var state = Battle();

        state.Ready(0);
        Assert.True(state.ApplyCommand(new FireCommand(0, At(30, 0))).Accepted);

        Assert.False(Section(state, 0).IsTakingFire(state.Step));
        Assert.True(Section(state, 1).IsTakingFire(state.Step));
    }

    [Fact]
    public void MOR_014_a_shot_near_nothing_of_a_section_does_not_put_it_under_fire()
    {
        var state = Battle();

        state.Ready(1);
        Assert.True(state.ApplyCommand(new FireCommand(1, At(30, 40))).Accepted);

        Assert.False(Section(state, 0).IsTakingFire(state.Step));
    }

    [Fact]
    public void MOR_014_a_section_hit_by_an_enemy_officer_is_taking_fire()
    {
        // The blue Officer stands 10 m north of Section 0 and aims south at it.
        var state = Battle();
        Assert.True(state.ApplyCommand(new OfficerAimCommand(1, FixedAngle.FromDegrees(-90))).Accepted);

        for (var i = 0; i < 300 && !state.Shots.Any(s => s.Section?.Id == 0); i++)
        {
            state.ApplyCommand(new OfficerFireCommand(1));
            if (!state.Shots.Any(s => s.Section?.Id == 0)) state.Advance();
        }

        Assert.Contains(state.Shots, s => s.Section?.Id == 0);
        Assert.True(Section(state, 0).IsTakingFire(state.Step));
    }

    [Theory]
    [InlineData(20, 2)]
    [InlineData(21, 1)]
    public void MOR_019_recovery_is_doubled_in_cover_within_20_m_of_a_friendly_officer(int distance, int gained)
    {
        var state = Battle(distance);
        TakeCover(state);
        Section(state, 0).ChangeMorale(-20);

        Run(state, Second);

        Assert.Equal(30 + gained, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_019_recovery_is_not_doubled_out_of_cover_or_by_a_dead_officer()
    {
        var open = Battle(10);
        Section(open, 0).ChangeMorale(-20);
        Run(open, Second);
        Assert.Equal(31, Section(open, 0).Morale);

        var leaderless = Battle(10);
        TakeCover(leaderless);
        var officer = leaderless.Sides[0].Brigades[0].Officer;
        officer.Damage(officer.Health);
        var morale = Section(leaderless, 0).Morale;
        Run(leaderless, Second);
        Assert.Equal(morale + 1, Section(leaderless, 0).Morale);
    }

    [Fact]
    public void MOR_013_a_destroyed_section_does_not_recover()
    {
        // A second red Section keeps the battle running (VIC-001).
        var state = Battle(redExtra: Riflemen(At(-90, 90)));
        Section(state, 0).Damage(Section(state, 0).Health);
        var morale = Section(state, 0).Morale;

        Run(state, 3 * Second);

        Assert.Null(state.Report);
        Assert.Equal(morale, Section(state, 0).Morale);
    }

    [Theory]
    [InlineData("\"P-MOR-06\":1", "\"other\":1")]
    [InlineData("\"P-MOR-09\":5", "\"other\":5")]
    [InlineData("\"P-MOR-10\":3", "\"other\":3")]
    [InlineData("\"cover-recovery-factor\":2", "\"other\":2")]
    public void P_MOR_05_P_MOR_06_P_MOR_09_P_MOR_10_a_missing_value_is_refused(string value, string wrong)
    {
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace(value, wrong)));
    }

    [Theory]
    [InlineData("\"P-MOR-06\":1", "\"P-MOR-06\":2")]
    [InlineData("\"P-MOR-09\":5", "\"P-MOR-09\":6")]
    [InlineData("\"cover-recovery-factor\":2", "\"cover-recovery-factor\":3")]
    public void MUL_015_a_log_made_with_other_recovery_values_is_refused(string value, string other)
    {
        var log = BattleLogFile.Write(Battle());

        var error = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(log,
            BattleSettings.Parse(Json.Replace(value, other)), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));

        Assert.Equal(BattleLogError.DataMismatch, error.Error);
    }

    [Fact]
    public void MUL_017_the_hash_covers_when_a_section_was_fired_on_and_its_part_recovery()
    {
        var fired = Battle();
        var before = fired.ComputeHash();
        Section(fired, 0).TakeFire(0);
        Assert.NotEqual(before, fired.ComputeHash());

        var hurt = Battle();
        var fresh = Battle();
        Section(hurt, 0).ChangeMorale(-1);
        Run(hurt, 1);
        Section(hurt, 0).ChangeMorale(1);
        Run(fresh, 1);
        Assert.NotEqual(fresh.ComputeHash(), hurt.ComputeHash());
    }
}
