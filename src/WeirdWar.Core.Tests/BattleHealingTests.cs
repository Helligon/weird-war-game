using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleHealingTests
{
    // 30 steps a second; 60 health a minute (1 a second) within 10 m; under fire for 5 seconds.
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen", "medic") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":300,\"medic\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"medic\":150,\"officer\":150}}";

    private const int Second = 30;

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static SectionSetup Setup(string type, int health, int x, int y = 0) => new(type, health, At(x, y), default);

    // Red: Section 0 riflemen at the origin, Section 1 a Medic at (medicX, 0), plus any others. Blue: far off.
    private static BattleState Battle(int medicX = 5, int medicHealth = 6, string? json = null, params SectionSetup[] others) =>
        new BattleState(BattleSettings.Parse(json ?? Json), 1,
            new BattleSetup(
                new SideSetup("red", new[]
                {
                    new BrigadeSetup(new[] { Setup("riflemen", 10, 0), Setup("medic", medicHealth, medicX) }.Concat(others).ToArray(),
                        new BattleOfficerSetup("generic", At(-90, 0), default, playerControlled: true)),
                }),
                new SideSetup("blue", new[]
                {
                    new BrigadeSetup(new[] { Setup("riflemen", 6, 40) }, new BattleOfficerSetup("generic", At(90, 0), default, playerControlled: true)),
                }),
                new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East)),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules).HoldFire();

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Hurt(BattleState state, int id, int health) => Section(state, id).Damage(Fixed.FromInt(health));

    private static void Run(BattleState state, int steps)
    {
        for (var i = 0; i < steps; i++) state.Advance();
    }

    [Fact]
    public void ROS_003_ROS_004_ROS_009_a_damaged_section_near_a_medic_heals_slowly_with_no_command()
    {
        var state = Battle();
        Hurt(state, 0, 4);
        Assert.Equal(3, Section(state, 0).UnitCount);

        Run(state, Second - 1);
        Assert.Equal(Fixed.FromInt(6), Section(state, 0).Health);
        Run(state, 1);
        Assert.Equal(Fixed.FromInt(7), Section(state, 0).Health);
        // HIE-004: the Unit count follows.
        Assert.Equal(4, Section(state, 0).UnitCount);
        Assert.Empty(state.Log);
    }

    [Fact]
    public void ROS_009_healing_stops_at_full_health_and_none_is_saved_up()
    {
        var state = Battle();
        Section(state, 0).Damage(Fixed.One / Fixed.FromInt(2));

        Run(state, 5 * Second);
        Assert.Equal(Section(state, 0).MaxHealth, Section(state, 0).Health);

        Hurt(state, 0, 2);
        Run(state, Second - 1);
        Assert.Equal(Fixed.FromInt(8), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_a_section_that_started_damaged_is_healed_no_higher_than_its_starting_health()
    {
        // Starts at 6 of 10, then loses 2.
        var state = Battle(others: Setup("riflemen", 6, 0, 5));
        Hurt(state, 2, 2);

        Run(state, 5 * Second);

        Assert.Equal(Fixed.FromInt(6), Section(state, 2).Health);
    }

    [Fact]
    public void ROS_009_healing_a_part_point_stops_at_the_starting_health()
    {
        var state = Battle(others: Setup("riflemen", 6, 0, 5));
        Section(state, 2).Damage(Fixed.One / Fixed.FromInt(2));

        Run(state, 5 * Second);

        Assert.Equal(Fixed.FromInt(6), Section(state, 2).Health);
    }

    [Theory]
    [InlineData(10, 7)]
    [InlineData(11, 6)]
    public void ROS_009_a_section_out_of_reach_does_not_heal(int distance, int health)
    {
        var state = Battle(distance);
        Hurt(state, 0, 4);

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(health), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_a_section_under_fire_does_not_heal_until_the_fire_is_over()
    {
        var state = Battle();
        Hurt(state, 0, 4);
        Run(state, Second - 1);
        Section(state, 0).TakeFire(state.Step);

        // P-MOR-09: still under fire 5 seconds later.
        Run(state, 5 * Second);
        Assert.Equal(Fixed.FromInt(6), Section(state, 0).Health);
        // The part healed before the fire is lost.
        Run(state, Second - 1);
        Assert.Equal(Fixed.FromInt(6), Section(state, 0).Health);
        Run(state, 1);
        Assert.Equal(Fixed.FromInt(7), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_a_destroyed_section_is_not_revived()
    {
        var state = Battle();
        Hurt(state, 0, 10);

        Run(state, 3 * Second);

        Assert.True(Section(state, 0).IsDestroyed);
    }

    [Fact]
    public void ROS_009_a_destroyed_medic_heals_nobody()
    {
        var state = Battle();
        Hurt(state, 0, 4);
        Hurt(state, 1, 6);

        Run(state, 3 * Second);

        Assert.Equal(Fixed.FromInt(6), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_a_medic_heals_itself()
    {
        var state = Battle();
        Hurt(state, 1, 3);

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(4), Section(state, 1).Health);
    }

    [Fact]
    public void ROS_009_two_medics_do_not_stack()
    {
        var state = Battle(others: Setup("medic", 6, -5));
        Hurt(state, 0, 4);

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(7), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_a_medic_does_not_heal_the_enemy()
    {
        var state = Battle(medicX: 35);
        Hurt(state, 2, 2);

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(4), Section(state, 2).Health);
    }

    [Fact]
    public void ROS_009_VIC_003_an_escaped_section_is_not_healed()
    {
        var state = Battle();
        Hurt(state, 0, 4);
        Section(state, 0).Escape(new WeirdWar.Core.Simulation.RoutRules(
            ParameterTable.Parse("P-MOR-02 = 20\nP-MOR-03 = 5\nP-MOR-08 = 0\nP-VIC-01 = 1\nP-VIC-03 = 2"))); // a cap that cuts nothing

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(6), Section(state, 0).Health);
    }

    [Fact]
    public void ROS_009_P_ROS_02_the_rate_comes_from_the_battle_data()
    {
        var state = Battle(json: Json.Replace("\"health-per-minute\":60", "\"health-per-minute\":120"));
        Hurt(state, 0, 4);

        Run(state, Second);

        Assert.Equal(Fixed.FromInt(8), Section(state, 0).Health);
    }

    [Theory]
    [InlineData("\"P-ROS-02\"", "\"other\"")]
    [InlineData("\"health-per-minute\"", "\"other\"")]
    [InlineData("\"reach\"", "\"other\"")]
    public void P_ROS_02_a_missing_value_is_refused(string value, string wrong)
    {
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace(value, wrong)));
    }

    [Theory]
    [InlineData("\"health-per-minute\":60", "\"health-per-minute\":61")]
    [InlineData("\"reach\":10", "\"reach\":11")]
    public void MUL_015_a_log_made_with_other_healing_values_is_refused(string value, string other)
    {
        var log = BattleLogFile.Write(Battle());

        var error = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(log,
            BattleSettings.Parse(Json.Replace(value, other)), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));

        Assert.Equal(BattleLogError.DataMismatch, error.Error);
    }

    [Fact]
    public void MUL_017_ROS_009_the_hash_covers_starting_health()
    {
        var full = Battle(others: Setup("riflemen", 10, 0, 5));
        var damaged = Battle(others: Setup("riflemen", 8, 0, 5));
        // Both end with 6 health and 4 lost, with different limits on healing.
        Hurt(full, 2, 4);
        Hurt(damaged, 2, 4);
        Section(damaged, 2).Restore(Fixed.FromInt(2));

        Assert.Equal(Section(full, 2).Health, Section(damaged, 2).Health);
        Assert.Equal(Section(full, 2).Morale, Section(damaged, 2).Morale);
        Assert.NotEqual(full.ComputeHash(), damaged.ComputeHash());
    }

    [Fact]
    public void MUL_017_the_hash_covers_part_healing()
    {
        var healing = Battle();
        var fresh = Battle();
        Hurt(healing, 0, 1);
        Run(healing, 1);
        Section(healing, 0).Restore(Fixed.One);
        // The same health, morale aside, as a Section never healing.
        Hurt(fresh, 0, 1);
        Section(fresh, 0).Restore(Fixed.One);
        Run(fresh, 1);

        Assert.NotEqual(fresh.ComputeHash(), healing.ComputeHash());
    }
}
