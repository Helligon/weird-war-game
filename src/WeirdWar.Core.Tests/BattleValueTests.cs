using WeirdWar.Core;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleValueTests
{
    private static readonly Dictionary<string, string> Full = new()
    {
        ["attack"] = "4", ["target"] = "\"soft\"", ["weapon"] = "\"ordinary\"", ["defence"] = "0.10",
    };

    private static string Types(string? omit = null, string? key = null, string? value = null)
    {
        var values = new Dictionary<string, string>(Full);
        if (omit != null) values.Remove(omit);
        if (key != null) values[key] = value!;
        return "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,"
            + string.Join(",", values.Select(v => "\"" + v.Key + "\":" + v.Value)) + "}}}";
    }

    private static SectionType Target(string armour = "soft", string defence = "0.10") =>
        SectionTypeTable.Parse(Types(key: "target", value: "\"" + armour + "\"").Replace("\"defence\":0.10", "\"defence\":" + defence)).Get("a");

    private static HitRules Rules() => new(ParameterTable.Parse("P-HIE-03 = 0.25 # placeholder (open)"));

    [Fact]
    public void HIE_011_every_shipped_type_has_a_defence_value()
    {
        var shipped = SectionTypeTable.LoadShipped();
        var expected = new Dictionary<string, (int Attack, decimal Defence)>
        {
            ["riflemen"] = (4, 0.10m), ["shotgunners"] = (5, 0.10m), ["snipers"] = (3, 0.05m), ["sappers"] = (3, 0.10m),
            ["heavy-infantry"] = (5, 0.30m), ["medic"] = (1, 0.05m), ["field-gun"] = (5, 0.00m),
        };
        Assert.Equal(expected.Count, shipped.All.Count());
        foreach (var t in shipped.All) Assert.Equal(expected[t.Id], (t.Attack, t.Defence));
    }

    [Theory]
    [InlineData("defence")]
    [InlineData("attack")]
    public void HIE_011_a_type_without_a_battle_value_fails_to_load(string key)
    {
        var e = Assert.Throws<SectionTypeFormatException>(() => SectionTypeTable.Parse(Types(omit: key)));
        Assert.Contains(key, e.Message);
    }

    [Theory]
    [InlineData("defence", "1.5")]
    [InlineData("defence", "-0.1")]
    [InlineData("defence", "\"0.1\"")]
    [InlineData("target", "\"hard\"")]
    [InlineData("weapon", "\"armoured\"")]
    public void HIE_011_an_invalid_battle_value_fails_to_load(string key, string value)
    {
        Assert.Throws<SectionTypeFormatException>(() => SectionTypeTable.Parse(Types(key: key, value: value)));
    }

    [Fact]
    public void HIE_011_higher_defence_takes_less_damage_from_the_same_hit()
    {
        var low = Rules().Damage(10, WeaponKind.Ordinary, Target(defence: "0.10"));
        var high = Rules().Damage(10, WeaponKind.Ordinary, Target(defence: "0.30"));
        Assert.True(high < low);
    }

    [Fact]
    public void HIE_013_shipped_types_have_both_kinds()
    {
        var shipped = SectionTypeTable.LoadShipped().All.ToList();
        Assert.Equal(new[] { "heavy-infantry" }, shipped.Where(t => t.Target == TargetKind.Armoured).Select(t => t.Id));
        Assert.Equal(new[] { "field-gun", "sappers" }, shipped.Where(t => t.Weapon == WeaponKind.AntiArmour).Select(t => t.Id));
    }

    [Theory]
    [InlineData("target")]
    [InlineData("weapon")]
    public void HIE_013_a_type_missing_either_kind_fails_to_load(string key)
    {
        var e = Assert.Throws<SectionTypeFormatException>(() => SectionTypeTable.Parse(Types(omit: key)));
        Assert.Contains(key, e.Message);
    }

    [Fact]
    public void HIE_013_ordinary_weapon_against_armoured_target_is_reduced()
    {
        Assert.Equal(2.5m, Rules().Damage(10, WeaponKind.Ordinary, Target("armoured", "0")));
    }

    [Theory]
    [InlineData(WeaponKind.AntiArmour, "armoured")]
    [InlineData(WeaponKind.AntiArmour, "soft")]
    [InlineData(WeaponKind.Ordinary, "soft")]
    public void HIE_013_other_pairings_are_not_reduced(WeaponKind weapon, string armour)
    {
        Assert.Equal(10m, Rules().Damage(10, weapon, Target(armour, "0")));
    }

    [Fact]
    public void HIE_014_defence_takes_a_share_off_without_rounding()
    {
        Assert.Equal(4.5m, Rules().Damage(5, WeaponKind.Ordinary, Target(defence: "0.10")));
    }

    [Fact]
    public void HIE_014_bonus_points_are_added_to_defence()
    {
        Assert.Equal(8m, Rules().Damage(10, WeaponKind.Ordinary, Target(defence: "0.10"), 0.10m));
    }

    [Fact]
    public void HIE_014_defence_over_the_whole_hit_does_no_damage()
    {
        Assert.Equal(0m, Rules().Damage(10, WeaponKind.Ordinary, Target(defence: "0.95"), 0.10m));
    }
}
