using WeirdWar.Core;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class AutoResolveTests
{
    private static string Type(string id, int attack, string target = "soft", string weapon = "ordinary", string defence = "0") =>
        "\"" + id + "\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":100,\"health\":100,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,"
        + "\"attack\":" + attack + ",\"target\":\"" + target + "\",\"weapon\":\"" + weapon + "\",\"defence\":" + defence + "}";

    private static readonly SectionTypeTable Types = SectionTypeTable.Parse("{\"version\":1,\"sectionTypes\":{" + string.Join(",",
        Type("rifle", 4), Type("gun", 4, weapon: "anti-armour"), Type("tank", 4, target: "armoured"),
        Type("idle", 0), Type("big", 100), Type("ten", 10), Type("wall", 1, defence: "1")) + "}}");

    private static ParameterTable Parameters(string variation = "0.20", int rounds = 6) =>
        ParameterTable.Parse("P-HIE-03 = 0.25\nP-BIN-04 = " + variation + "\nP-BIN-05 = " + rounds);

    private static AutoResolveRules Rules(string variation = "0.20", int rounds = 6) => new(Parameters(variation, rounds), Types);

    private static Section[] Side(params (string Type, int Health)[] sections) =>
        sections.Select(s => new Section(s.Type, s.Health)).ToArray();

    [Fact]
    public void BIN_019_rounds_run_until_one_side_loses_and_report_remaining_health()
    {
        var first = Side(("rifle", 20));
        var second = Side(("rifle", 8));

        var result = Rules(variation: "0").Resolve(first, second, new SeededRandom(1));

        Assert.Equal(AutoResolveOutcome.FirstWins, result.Outcome);
        Assert.Equal(new[] { 12 }, result.FirstHealth);
        Assert.Equal(new[] { 0 }, result.SecondHealth);
        Assert.Equal(20, first[0].Health); // the calculation changes nothing
        Assert.Equal(8, second[0].Health);
    }

    [Fact]
    public void BIN_019_every_standing_Section_deals_damage_each_round()
    {
        var result = Rules(variation: "0", rounds: 1).Resolve(
            Side(("rifle", 20), ("rifle", 20), ("rifle", 0)), Side(("rifle", 20)), new SeededRandom(1));

        Assert.Equal(new[] { 12 }, result.SecondHealth);
        Assert.Equal(36, result.FirstHealth.Sum());
    }

    [Fact]
    public void VIC_007_both_sides_emptied_in_one_round_is_a_draw()
    {
        var result = Rules().Resolve(Side(("big", 5)), Side(("big", 5)), new SeededRandom(1));

        Assert.Equal(AutoResolveOutcome.Draw, result.Outcome);
        Assert.Equal(new[] { 0 }, result.FirstHealth);
        Assert.Equal(new[] { 0 }, result.SecondHealth);
    }

    [Fact]
    public void BIN_020_same_sides_and_seed_give_the_same_result_and_random_position()
    {
        var first = Side(("rifle", 30), ("gun", 30), ("tank", 30));
        var second = Side(("tank", 30), ("rifle", 30), ("gun", 30));
        var a = new SeededRandom(42);
        var b = new SeededRandom(42);

        var one = Rules().Resolve(first, second, a);
        var two = Rules().Resolve(first, second, b);

        Assert.Equal(one.Outcome, two.Outcome);
        Assert.Equal(one.FirstHealth, two.FirstHealth);
        Assert.Equal(one.SecondHealth, two.SecondHealth);
        Assert.Equal(a.Position, b.Position);
        Assert.NotEqual(42UL, a.Position);
    }

    [Fact]
    public void BIN_020_damage_is_scaled_within_the_variation_either_way()
    {
        var seen = new HashSet<int>();
        for (ulong seed = 0; seed < 300; seed++)
        {
            var result = Rules(rounds: 1).Resolve(Side(("ten", 100)), Side(("ten", 100)), new SeededRandom(seed));
            seen.Add(100 - result.FirstHealth[0]);
            seen.Add(100 - result.SecondHealth[0]);
        }

        Assert.Equal(new[] { 8, 9, 10, 11, 12 }, seen.OrderBy(d => d));
    }

    private static HashSet<int> Picked(string shooter, params string[] targets)
    {
        var random = new SeededRandom(5);
        var types = targets.Select(Types.Get).ToList();
        return Enumerable.Range(0, 200).Select(_ => AutoResolveRules.PickTarget(Types.Get(shooter), types, random)).ToHashSet();
    }

    [Fact]
    public void BIN_024_anti_armour_picks_an_armoured_target_at_random_among_them() =>
        Assert.Equal(new[] { 1, 3 }, Picked("gun", "rifle", "tank", "rifle", "tank").OrderBy(i => i));

    [Fact]
    public void BIN_024_ordinary_picks_a_soft_target() =>
        Assert.Equal(new[] { 0, 2 }, Picked("rifle", "rifle", "tank", "rifle", "tank").OrderBy(i => i));

    [Theory]
    [InlineData("gun", "rifle")]
    [InlineData("rifle", "tank")]
    public void BIN_024_with_no_preferred_target_any_enemy_is_picked(string shooter, string target) =>
        Assert.Equal(new[] { 0, 1 }, Picked(shooter, target, target).OrderBy(i => i));

    [Theory]
    [InlineData(30, 28, 6, 4, "FirstWins")]
    [InlineData(28, 30, 4, 6, "SecondWins")]
    public void BIN_025_after_the_most_rounds_the_side_with_less_health_loses(int first, int second, int firstLeft, int secondLeft, string expected)
    {
        var result = Rules(variation: "0").Resolve(Side(("rifle", first)), Side(("rifle", second)), new SeededRandom(1));

        Assert.Equal(new[] { firstLeft }, result.FirstHealth);
        Assert.Equal(new[] { secondLeft }, result.SecondHealth);
        Assert.Equal(expected, result.Outcome.ToString());
    }

    [Fact]
    public void BIN_025_equal_totals_are_a_draw()
    {
        var result = Rules().Resolve(Side(("idle", 10)), Side(("idle", 4), ("idle", 6)), new SeededRandom(1));

        Assert.Equal(AutoResolveOutcome.Draw, result.Outcome);
    }

    private static int Whole(decimal hit, string target = "rifle", decimal bonus = 0m) =>
        new HitRules(Parameters()).WholeDamage(hit, WeaponKind.Ordinary, Types.Get(target), bonus);

    [Theory]
    [InlineData("2.4", 2)]
    [InlineData("2.5", 3)]
    [InlineData("2.6", 3)]
    public void BIN_028_damage_rounds_to_the_nearest_whole_point(string hit, int expected) =>
        Assert.Equal(expected, Whole(decimal.Parse(hit, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void BIN_028_a_hit_that_gets_through_does_at_least_1()
    {
        Assert.Equal(1, Whole(0.4m));
        Assert.Equal(1, Whole(1m, "tank"));
        Assert.Equal(1, Whole(10m, "wall"));
        Assert.Equal(1, Whole(10m, "wall", 0.10m));
        Assert.Equal(1, Whole(10m, bonus: 1m));
    }

    [Fact]
    public void BIN_028_no_attack_is_not_a_hit_and_negative_inputs_are_refused()
    {
        Assert.Equal(0, Whole(0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Whole(-1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Whole(1m, bonus: -0.1m));
    }

    [Theory]
    [InlineData("P-BIN-04")]
    [InlineData("P-BIN-05")]
    public void BIN_019_a_missing_parameter_is_an_error(string id)
    {
        var text = string.Join("\n", new[] { "P-HIE-03 = 0.25", "P-BIN-04 = 0.20", "P-BIN-05 = 6" }.Where(l => !l.StartsWith(id)));

        var e = Assert.Throws<MissingParameterException>(() => new AutoResolveRules(ParameterTable.Parse(text), Types));
        Assert.Equal(id, e.ParameterId);
    }

    [Fact]
    public void BIN_019_the_shipped_data_has_the_placeholder_values()
    {
        var shipped = ParameterTable.LoadShipped();

        Assert.Equal(0.20m, shipped.GetDecimal("P-BIN-04"));
        Assert.Equal(6, shipped.GetInt("P-BIN-05"));
        Assert.True(shipped.IsPlaceholder("P-BIN-04"));
        Assert.True(shipped.IsPlaceholder("P-BIN-05"));
    }
}
