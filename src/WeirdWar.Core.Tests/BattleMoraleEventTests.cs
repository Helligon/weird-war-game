using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleMoraleEventTests
{
    // Riflemen here have 100 health in all, so 2% of it is 2.
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static readonly int Full =
        SectionTypeTable.LoadShipped().Get("riflemen").MaxUnits * SectionTypeTable.LoadShipped().Get("riflemen").HealthPerUnit;

    private static BrigadeSetup Brigade(params FixedVector2[] positions) => new(
        positions.Select(p => new SectionSetup("riflemen", Full, p, default)).ToArray(),
        new BattleOfficerSetup("generic", At(0, 90), default, playerControlled: true), baseMorale: 50);

    // Red: Sections 0 (origin), 1 (20 m off), 2 (21 m off) and, in a second Brigade, 3 (far). Blue: 4 and 5.
    private static BattleState Battle(string? json = null, BattleRules? rules = null) => new(BattleSettings.Parse(json ?? Json), 1,
        new BattleSetup(
            new SideSetup("red", new[] { Brigade(At(0, 0), At(0, 20), At(-21, 0)), Brigade(At(-90, -90)) }),
            new SideSetup("blue", new[] { Brigade(At(10, 0), At(10, -60)) }),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East)),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, rules ?? TestHits.Rules);

    // A threshold of 0: nothing routs, so only the events under test change morale.
    private static BattleRules NoRouts() => new(ParameterTable.Parse(
        File.ReadAllText(ParameterTable.ShippedPath("parameters.txt")).Replace("P-MOR-02 = 20", "P-MOR-02 = 0")));

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static int[] Morale(BattleState state) => state.Sections.Select(s => s.Morale).ToArray();

    private static void Destroy(BattleState state, int id) => Section(state, id).Damage(Section(state, id).Health);

    private static Fixed Percent(BattleState state, int percent) =>
        Fixed.FromRaw(Section(state, 0).MaxHealth.Raw * percent / 100 + 1);

    [Fact]
    public void MOR_019_casualties_cost_1_point_for_each_2_percent_of_full_health()
    {
        var state = Battle();

        Section(state, 0).Damage(Percent(state, 10));

        Assert.Equal(45, Section(state, 0).Morale);
        Assert.Equal(50, Section(state, 1).Morale);
    }

    [Fact]
    public void MOR_019_small_losses_add_up()
    {
        var state = Battle();
        var section = Section(state, 0);

        section.Damage(Percent(state, 1));
        Assert.Equal(50, section.Morale);
        section.Damage(Percent(state, 1));
        Assert.Equal(49, section.Morale);
        // Healing does not wipe the count, and the same point is not taken twice.
        section.Restore(Fixed.FromInt(Full));
        section.Damage(Percent(state, 1));
        Assert.Equal(49, section.Morale);
        section.Damage(Percent(state, 1));
        Assert.Equal(48, section.Morale);
    }

    [Fact]
    public void MOR_019_a_destroyed_section_costs_friendly_sections_within_20_m_10()
    {
        var state = Battle();

        Destroy(state, 0);

        Assert.Equal(new[] { 40, 50, 50 }, Morale(state)[1..4]); // 20 m, 21 m, far
        Assert.Equal(new[] { 50, 50 }, Morale(state)[4..]); // blue never fired on it
        Section(state, 0).Damage(Fixed.One);
        Assert.Equal(40, Section(state, 1).Morale);
    }

    [Fact]
    public void MOR_019_each_section_that_fired_on_a_destroyed_enemy_gains_5()
    {
        var state = Battle();
        Assert.True(state.ApplyCommand(new FireCommand(0, At(10, 0))).Accepted);
        var before = Section(state, 0).Morale;

        Destroy(state, 4);

        Assert.Equal(before + 5, Section(state, 0).Morale);
        Assert.Equal(50, Section(state, 1).Morale); // did not fire
    }

    [Fact]
    public void MOR_019_the_shot_that_destroys_a_section_earns_its_shooter_5()
    {
        var state = Battle();
        Section(state, 4).Damage(Section(state, 4).Health - Fixed.FromRaw(1));

        for (var i = 0; i < 100 && !Section(state, 4).IsDestroyed; i++)
        {
            state.ApplyCommand(new FireCommand(0, At(10, 0)));
            state.Advance();
        }

        Assert.True(Section(state, 4).IsDestroyed);
        Assert.Equal(55, Section(state, 0).Morale);
    }

    // The aim is 10 m past Section 4, so only the hit itself can mark it.
    [Fact]
    public void MOR_019_a_stray_shot_that_hits_a_section_it_was_not_aimed_at_counts_as_firing_on_it()
    {
        var state = Battle();
        var aim = At(20, 0);
        Assert.All(Section(state, 4).UnitPositions, p => Assert.True((p - aim).Length > state.Settings.TargetRadius));

        for (var i = 0; i < 300 && !state.Shots.Any(s => s.Section?.Id == 4); i++)
        {
            state.ApplyCommand(new FireCommand(0, aim));
            if (!state.Shots.Any(s => s.Section?.Id == 4)) state.Advance();
        }
        Assert.Contains(state.Shots, s => s.Section?.Id == 4);
        var before = Section(state, 0).Morale;
        Destroy(state, 4);

        Assert.Equal(before + 5, Section(state, 0).Morale);
    }

    [Fact]
    public void MOR_019_an_officers_death_costs_every_section_on_that_side_10()
    {
        var state = Battle();
        var officer = state.Sides[0].Brigades[0].Officer;

        officer.Damage(officer.Health);
        officer.Damage(Fixed.One);

        Assert.Equal(new[] { 40, 40, 40, 40, 50, 50 }, Morale(state));
    }

    [Fact]
    public void PCH_005_MOR_019_the_last_officers_death_costs_P_PCH_01_more()
    {
        var state = Battle(Json.Replace("\"P-PCH-01\":20", "\"P-PCH-01\":17"), NoRouts());
        Destroy(state, 3);

        foreach (var brigade in state.Sides[0].Brigades) brigade.Officer.Damage(brigade.Officer.Health);

        Assert.Equal(new[] { 13, 13, 13 }, Morale(state)[..3]);
        Assert.Equal(new[] { 50, 50 }, Morale(state)[4..]);
    }

    [Fact]
    public void MOR_017_shots_that_miss_or_do_no_damage_do_not_change_morale()
    {
        var state = Battle();

        Assert.True(state.ApplyCommand(new FireCommand(0, At(10, 40))).Accepted);
        Section(state, 4).Damage(Fixed.Zero);

        Assert.All(Morale(state), m => Assert.Equal(50, m));
    }

    [Theory]
    [InlineData("\"casualty\":-1", "\"casualty\":1")]
    [InlineData("\"casualty-health-percent\":2", "\"casualty-health-percent\":0")]
    [InlineData("\"friendly-destroyed\":-10", "\"other\":-10")]
    [InlineData("\"enemy-destroyed\":5", "\"other\":5")]
    [InlineData("\"officer-death\":-10", "\"other\":-10")]
    [InlineData("\"nearby\":20", "\"other\":20")]
    [InlineData("\"P-PCH-01\":20", "\"other\":20")]
    public void P_MOR_05_P_PCH_01_a_missing_or_wrong_value_is_refused(string value, string wrong)
    {
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace(value, wrong)));
    }

    [Theory]
    [InlineData("\"casualty\":-1", "\"casualty\":-2")]
    [InlineData("\"casualty-health-percent\":2", "\"casualty-health-percent\":3")]
    [InlineData("\"friendly-destroyed\":-10", "\"friendly-destroyed\":-11")]
    [InlineData("\"enemy-destroyed\":5", "\"enemy-destroyed\":6")]
    [InlineData("\"officer-death\":-10", "\"officer-death\":-11")]
    [InlineData("\"nearby\":20", "\"nearby\":21")]
    [InlineData("\"P-PCH-01\":20", "\"P-PCH-01\":21")]
    public void MUL_015_a_log_made_with_other_morale_event_values_is_refused(string value, string other)
    {
        var log = BattleLogFile.Write(Battle());

        var error = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(log,
            BattleSettings.Parse(Json.Replace(value, other)), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));

        Assert.Equal(BattleLogError.DataMismatch, error.Error);
    }

    [Fact]
    public void MUL_017_the_hash_covers_who_fired_on_a_section_and_what_it_has_lost()
    {
        var healed = Battle();
        var before = healed.ComputeHash();
        Section(healed, 0).Damage(Fixed.FromRaw(1));
        Section(healed, 0).Restore(Fixed.One);
        Assert.NotEqual(before, healed.ComputeHash());

        var marked = Battle();
        Section(marked, 4).MarkFiredOnBy(0);
        Assert.NotEqual(before, marked.ComputeHash());
    }
}
