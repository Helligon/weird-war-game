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
        Type("idle", 0), Type("medic", 0), Type("big", 100), Type("ten", 10), Type("wall", 1, defence: "1"),
        Type("idle", 0).Replace("\"idle\"", "\"huge\"").Replace("100", "1000")) + "}}");

    private static ParameterTable Parameters(string variation = "0.20", int rounds = 6) =>
        ParameterTable.Parse("P-HIE-03 = 0.25\nP-BIN-04 = " + variation + "\nP-BIN-05 = " + rounds + "\n" + MoraleParameters);

    private const string MoraleParameters = "P-MOR-02 = 20\nP-MOR-03 = 5\nP-BIN-06 = 10\nP-ROS-02 = 1\nP-VIC-01 = 0.25";

    private static AutoResolveRules Rules(string variation = "0.20", int rounds = 6) => new(Parameters(variation, rounds), Types);

    private static AutoResolveBrigade[] Side(params (string Type, int Health)[] sections) => new[] { Brigade(100, sections) };

    private static AutoResolveBrigade Brigade(int morale, params (string Type, int Health)[] sections) =>
        new(sections.Select(s => new Section(s.Type, s.Health)).ToArray(), morale);

    [Fact]
    public void BIN_019_rounds_run_until_one_side_loses_and_report_remaining_health()
    {
        var first = Side(("rifle", 20));
        var second = Side(("rifle", 8));

        var result = Rules(variation: "0").Resolve(first, second, new SeededRandom(1));

        Assert.Equal(AutoResolveOutcome.FirstWins, result.Outcome);
        Assert.Equal(new[] { 12 }, result.FirstHealth);
        Assert.Equal(new[] { 0 }, result.SecondHealth);
        Assert.Equal(20, first[0].Sections[0].Health); // the calculation changes nothing
        Assert.Equal(8, second[0].Sections[0].Health);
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

    // One round, no variation: "ten" does exactly 10 to a Section of full health 100.
    private static AutoResolveResult OneRound(AutoResolveBrigade[] first, AutoResolveBrigade[] second, ulong seed = 1) =>
        Rules(variation: "0", rounds: 1).Resolve(first, second, new SeededRandom(seed));

    [Fact]
    public void MOR_004_every_Section_starts_with_its_Brigades_morale()
    {
        var result = OneRound(new[] { Brigade(70, ("idle", 10), ("idle", 10)), Brigade(35, ("idle", 10)) }, new[] { Brigade(55, ("idle", 10)) });

        Assert.Equal(new[] { 70, 70, 35 }, result.FirstMorale);
        Assert.Equal(new[] { 55 }, result.SecondMorale);
    }

    [Theory]
    [InlineData("big", 25, 75)] // 100 damage is capped at the 25 health there is: a quarter of full health
    [InlineData("ten", 100, 90)]
    public void BIN_026_morale_falls_in_proportion_to_the_health_lost(string shooter, int health, int expected)
    {
        var result = OneRound(Side((shooter, 100)), new[] { Brigade(100, ("idle", health), ("idle", 0)) });

        Assert.Equal(expected, result.SecondMorale[0]);
    }

    [Fact]
    public void BIN_026_a_destroyed_Section_costs_each_other_friendly_Section_morale()
    {
        var result = OneRound(Side(("ten", 100)), new[] { Brigade(100, ("idle", 1)), Brigade(100, ("idle", 100)) }, SeedHitting(0));

        Assert.Equal(0, result.SecondHealth[0]);
        Assert.Equal(90, result.SecondMorale[1]); // the other Brigade of the side too
        Assert.Equal(new[] { 100 }, result.FirstMorale);
    }

    /// <summary>A seed on which a lone shooter picks the target at <paramref name="index"/> of two.</summary>
    private static ulong SeedHitting(int index)
    {
        for (ulong seed = 0; ; seed++)
        {
            var random = new SeededRandom(seed);
            random.NextInt(10001);
            random.NextInt(10001);
            if (random.NextInt(2) == index) return seed;
        }
    }

    [Fact]
    public void BIN_026_morale_stays_at_or_above_0()
    {
        var result = OneRound(Side(("big", 100)), new[] { Brigade(5, ("idle", 100), ("idle", 0)) });

        Assert.Equal(0, result.SecondMorale[0]);
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(100, 0)]
    [InlineData(19, 5)]
    [InlineData(10, 50)]
    [InlineData(0, 100)]
    public void MOR_008_rout_chance_is_100_less_5_times_morale_below_the_threshold(int morale, int chance) =>
        Assert.Equal(chance, Rules().RoutChance(morale));

    /// <summary>How many of 1000 seeds rout a Section that takes 10 damage and so ends the round on <paramref name="morale"/>.</summary>
    private static int Routs(int morale) => Enumerable.Range(0, 1000).Count(seed =>
        OneRound(Side(("ten", 100)), new[] { Brigade(morale + 10, ("idle", 100)) }, (ulong)seed).SecondRouted[0]);

    [Fact]
    public void MOR_007_at_or_above_the_threshold_a_Section_never_routs() => Assert.Equal(0, Routs(20));

    [Fact]
    public void MOR_008_the_rout_roll_is_drawn_from_the_seeded_source()
    {
        Assert.InRange(Routs(19), 25, 80);
        Assert.InRange(Routs(10), 450, 550);
        Assert.Equal(1000, Routs(0));
    }

    [Fact]
    public void MOR_010_with_no_morale_changing_event_there_is_no_rout_roll()
    {
        var random = new SeededRandom(1);
        var result = Rules(rounds: 1).Resolve(new[] { Brigade(0, ("idle", 10)) }, new[] { Brigade(0, ("idle", 10)) }, random);
        var expected = new SeededRandom(1);
        expected.NextInt(10001);
        expected.NextInt(10001);
        expected.NextInt(1);
        expected.NextInt(1);

        Assert.False(result.FirstRouted[0]);
        Assert.False(result.SecondRouted[0]);
        Assert.Equal(expected.Position, random.Position); // variation and target draws only
    }

    [Fact]
    public void MOR_010_damage_too_small_to_cost_a_morale_point_does_not_roll()
    {
        // 1 damage on a full health of 1000 rounds to no points (BIN-026); at morale 0 any roll would rout.
        var random = new SeededRandom(1);
        var result = Rules(variation: "0", rounds: 1).Resolve(Side(("wall", 100)), new[] { Brigade(0, ("huge", 1000)) }, random);
        var expected = new SeededRandom(1);
        expected.NextInt(10001);
        expected.NextInt(10001);
        expected.NextInt(1);
        expected.NextInt(1);

        Assert.Equal(999, result.SecondHealth[0]);
        Assert.False(result.SecondRouted[0]);
        Assert.Equal(expected.Position, random.Position);
    }

    [Theory]
    [InlineData("big", 100, "FirstWins")] // destroyed
    [InlineData("ten", 10, "FirstWins")]  // routed
    public void BIN_021_a_side_with_every_Section_destroyed_or_routed_loses(string shooter, int morale, string expected)
    {
        var result = Rules(variation: "0").Resolve(Side((shooter, 5)), new[] { Brigade(morale, ("idle", 100)) }, new SeededRandom(1));

        Assert.Equal(expected, result.Outcome.ToString()); // although it may have far more health left
    }

    [Fact]
    public void VIC_007_both_sides_routed_in_one_round_is_a_draw()
    {
        var result = Rules(variation: "0").Resolve(new[] { Brigade(1, ("ten", 100)) }, new[] { Brigade(1, ("ten", 50)) }, new SeededRandom(1));

        Assert.True(result.FirstRouted[0]);
        Assert.True(result.SecondRouted[0]);
        Assert.Equal(AutoResolveOutcome.Draw, result.Outcome);
    }

    [Fact]
    public void BIN_021_a_routed_Section_neither_fires_nor_is_targeted_and_is_not_destroyed()
    {
        // The Section on morale 5 routs after round 1; its friend fights on.
        var second = new[] { Brigade(5, ("ten", 100)), Brigade(100, ("idle", 100)) };
        var seed = SeedHitting(0);

        var one = Rules(variation: "0", rounds: 1).Resolve(Side(("ten", 100)), second, new SeededRandom(seed));
        var six = Rules(variation: "0").Resolve(Side(("ten", 100)), second, new SeededRandom(seed));

        Assert.True(one.SecondRouted[0]);
        Assert.Equal(one.FirstHealth, six.FirstHealth); // it fired in round 1 only
        Assert.Equal(25, six.SecondHealth[0]);          // never hit again; cut only by VIC-003
        Assert.Equal(50, six.SecondHealth[1]);          // the other five shots
    }

    [Theory]
    [InlineData(100, 25)]
    [InlineData(30, 20)] // already below the cap: no more is lost
    public void VIC_003_a_routed_Section_survives_with_low_health(int health, int expected)
    {
        var result = OneRound(Side(("ten", 100)), new[] { Brigade(1, ("idle", health)) });

        Assert.True(result.SecondRouted[0]);
        Assert.Equal(expected, result.SecondHealth[0]);
    }

    [Theory]
    [InlineData(9, 3)] // a quarter is 2.25: the same value as after a real-time battle
    [InlineData(3, 2)] // hit down below the cap: not healed up to it
    public void VIC_003_P_VIC_01_a_routed_Section_keeps_at_most_the_share_rounded_up(int health, int expected)
    {
        var shipped = new AutoResolveRules(Parameters(variation: "0", rounds: 1), SectionTypeTable.LoadShipped());

        // Every seed on which the field gun, hit once for 1, then routs.
        var results = Enumerable.Range(1, 200)
            .Select(seed => shipped.Resolve(Side(("medic", 6)), new[] { Brigade(1, ("field-gun", health)) }, new SeededRandom((ulong)seed)))
            .Where(r => r.SecondRouted[0]).ToArray();

        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.Equal(expected, r.SecondHealth[0]));
    }

    [Fact]
    public void BIN_027_a_Medic_in_the_Brigade_heals_an_unhurt_Section()
    {
        // The shooter lasts all four rounds; the other side cannot hurt it.
        var second = new[] { Brigade(100, ("idle", 100), ("medic", 100), ("medic", 100)) };
        var result = Rules(variation: "0", rounds: 4).Resolve(Side(("ten", 10)), second, new SeededRandom(1));
        var withoutMedic = Rules(variation: "0", rounds: 4).Resolve(
            Side(("ten", 10)), new[] { Brigade(100, ("idle", 100), ("idle", 100), ("idle", 100)) }, new SeededRandom(1));

        Assert.Equal(260, withoutMedic.SecondHealth.Sum()); // no Medic: nothing regained
        // Four hits of 10. Each damaged Section regains 1 in each later round it is left alone; two Medics do not stack.
        var random = new SeededRandom(1);
        var health = new[] { 100, 100, 100 };
        for (var round = 0; round < 4; round++)
        {
            random.NextInt(10001);
            random.NextInt(10001);
            var hit = random.NextInt(3);
            for (var i = 0; i < 3; i++) random.NextInt(1);
            health[hit] -= 10;
            for (var i = 0; i < 3; i++) if (i != hit) health[i] = Math.Min(100, health[i] + 1);
        }
        Assert.Equal(health, result.SecondHealth);
    }

    [Fact]
    public void BIN_027_a_Medic_in_another_Brigade_does_not_heal()
    {
        // Hit in round 1, then left alone in some later round: any regain would leave a number that is not a whole ten.
        var result = Rules(variation: "0").Resolve(
            Side(("ten", 100)), new[] { Brigade(100, ("idle", 100)), Brigade(100, ("medic", 100)) }, new SeededRandom(SeedHitting(0)));

        Assert.InRange(result.SecondHealth[0], 50, 90);
        Assert.True(result.SecondHealth[1] < 100); // the Medic was hit instead in at least one round
        Assert.Equal(0, result.SecondHealth[0] % 10);
    }

    [Fact]
    public void BIN_027_a_Section_that_took_damage_regains_nothing()
    {
        var result = Rules(variation: "0").Resolve(Side(("ten", 100)), Side(("medic", 100)), new SeededRandom(1));

        Assert.Equal(new[] { 40 }, result.SecondHealth);
    }

    [Fact]
    public void ROS_009_healing_never_passes_starting_health_and_never_revives()
    {
        var result = Rules().Resolve(
            Side(("idle", 10)), new[] { Brigade(100, ("medic", 100), ("idle", 50), ("idle", 0)) }, new SeededRandom(1));

        Assert.Equal(new[] { 100, 50, 0 }, result.SecondHealth);
    }

    [Fact]
    public void ROS_009_a_Section_destroyed_in_the_battle_is_not_revived()
    {
        // Two rounds: destroyed in the first, and not there to be hit again in the second.
        var result = Rules(variation: "0", rounds: 2).Resolve(
            Side(("ten", 100)), new[] { Brigade(100, ("medic", 100), ("idle", 1)) }, new SeededRandom(SeedHitting(1)));

        Assert.Equal(0, result.SecondHealth[1]);
    }

    [Fact]
    public void MOR_008_each_rout_roll_takes_the_next_draw_of_the_seeded_source()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var random = new SeededRandom(seed);
            var result = Rules(variation: "0", rounds: 1).Resolve(Side(("ten", 100)), new[] { Brigade(20, ("idle", 100)) }, random);
            var expected = new SeededRandom(seed);
            expected.NextInt(10001);
            expected.NextInt(10001);
            expected.NextInt(1);
            expected.NextInt(1);

            Assert.Equal(expected.NextInt(100) < 50, result.SecondRouted[0]);
            Assert.Equal(expected.Position, random.Position);
        }
    }

    [Theory]
    [InlineData(15, 0)]
    [InlineData(10, 0)]
    [InlineData(9, 55)]
    public void MOR_011_the_rout_threshold_is_read_from_the_data(int morale, int chance)
    {
        var parameters = ParameterTable.Parse("P-HIE-03 = 0.25\nP-BIN-04 = 0\nP-BIN-05 = 1\n" + MoraleParameters.Replace("P-MOR-02 = 20", "P-MOR-02 = 10"));

        Assert.Equal(chance, new AutoResolveRules(parameters, Types).RoutChance(morale));
    }

    [Fact]
    public void VIC_003_a_routed_Section_of_the_first_side_is_cut_too()
    {
        var result = OneRound(new[] { Brigade(1, ("idle", 100)) }, Side(("ten", 100)));

        Assert.True(result.FirstRouted[0]);
        Assert.Equal(25, result.FirstHealth[0]);
    }

    [Theory]
    [InlineData("P-MOR-02", "20", false)]
    [InlineData("P-MOR-03", "5", false)]
    [InlineData("P-BIN-06", "10", true)]
    [InlineData("P-ROS-02", "1", true)]
    [InlineData("P-VIC-01", "0.25", true)]
    public void MOR_011_the_shipped_data_has_the_morale_values(string id, string value, bool placeholder)
    {
        var shipped = ParameterTable.LoadShipped();

        Assert.Equal(value, shipped.Get(id));
        Assert.Equal(placeholder, shipped.IsPlaceholder(id));
    }

    [Theory]
    [InlineData("P-BIN-04")]
    [InlineData("P-BIN-05")]
    [InlineData("P-MOR-02")]
    [InlineData("P-MOR-03")]
    [InlineData("P-BIN-06")]
    [InlineData("P-ROS-02")]
    [InlineData("P-VIC-01")]
    public void BIN_019_a_missing_parameter_is_an_error(string id)
    {
        var text = string.Join("\n", ("P-HIE-03 = 0.25\nP-BIN-04 = 0.20\nP-BIN-05 = 6\n" + MoraleParameters).Split('\n').Where(l => !l.StartsWith(id)));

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
