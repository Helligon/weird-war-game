using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BrigadeTitleTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"rifle\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"sniper\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"shotgun\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"weird-inf\":{\"class\":\"Infantry\",\"strange\":true,\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"weird-heavy\":{\"class\":\"Heavy\",\"strange\":true,\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":50,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"heavy\":{\"class\":\"Heavy\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":50,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"gun\":{\"class\":\"Artillery\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":50,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"sapper\":{\"class\":\"Support\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":30,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private static BrigadeTitles Titles(string tag = "4")
        => new BrigadeTitles(SectionTypeTable.Parse(TypesJson), ParameterTable.Parse("P-TAG-01 = " + tag));

    private static Brigade B(params string[] types)
        => new Brigade(1, "east", 10, HexCoord.FromOffset(0, 0), types.Select(t => new Section(t, 10)).ToList());

    [Fact] public void BRG_030_three_artillery_of_four_is_an_Artillery_Brigade()
        => Assert.Equal(BrigadeTitle.Artillery, Titles().TitleOf(B("gun", "gun", "gun", "rifle")));

    [Fact] public void BRG_030_exactly_two_of_four_is_not_more_than_half()
    {
        var t = Titles().TitleOf(B("gun", "gun", "rifle", "heavy"));
        Assert.NotEqual(BrigadeTitle.Artillery, t);
        Assert.Equal(BrigadeTitle.Combined, t);
    }

    [Fact] public void BRG_030_two_of_four_with_one_other_class_is_not_a_type_title()
    {
        var t = Titles().TitleOf(B("gun", "gun", "rifle", "rifle"));
        Assert.NotEqual(BrigadeTitle.Artillery, t);
        Assert.NotEqual(BrigadeTitle.Infantry, t);
    }

    [Fact] public void BRG_030_three_different_classes_is_Combined()
        => Assert.Equal(BrigadeTitle.Combined, Titles().TitleOf(B("rifle", "heavy", "gun")));

    [Fact] public void BRG_030_equal_split_of_two_types_is_Combined()
        => Assert.Equal(BrigadeTitle.Combined, Titles().TitleOf(B("rifle", "rifle", "heavy", "heavy")));

    [Fact] public void BRG_030_three_Support_of_four_is_a_Support_Brigade()
        => Assert.Equal(BrigadeTitle.Support, Titles().TitleOf(B("sapper", "sapper", "sapper", "rifle")));

    [Fact] public void BRG_030_Support_counts_as_a_type_like_any_other()
        => Assert.Equal(BrigadeTitle.Combined, Titles().TitleOf(B("rifle", "heavy", "sapper")));

    [Fact] public void BRG_030_all_one_class_is_that_class_title()
        => Assert.Equal(BrigadeTitle.Heavy, Titles().TitleOf(B("heavy", "heavy", "heavy")));

    [Fact] public void TAG_004_four_Strange_of_five_is_a_Strange_Brigade()
        => Assert.Equal(BrigadeTitle.Strange, Titles().TitleOf(B("weird-inf", "weird-inf", "weird-inf", "weird-inf", "heavy")));

    [Fact] public void TAG_004_three_Strange_of_five_is_not_Strange()
        => Assert.NotEqual(BrigadeTitle.Strange, Titles().TitleOf(B("weird-inf", "weird-inf", "weird-inf", "heavy", "gun")));

    [Fact] public void TAG_004_four_Strange_of_four_is_Strange_without_the_more_than_half_rule()
        => Assert.Equal(BrigadeTitle.Strange, Titles().TitleOf(B("weird-inf", "weird-inf", "weird-inf", "weird-inf")));

    [Fact] public void P_TAG_01_threshold_comes_from_the_parameter()
    {
        Assert.Equal(BrigadeTitle.Strange, Titles("2").TitleOf(B("weird-inf", "weird-inf", "heavy", "gun")));
        Assert.Equal(4, Titles().StrangeThreshold);
    }

    [Fact] public void P_TAG_01_missing_or_bad_value_fails_at_construction()
    {
        Assert.Throws<MissingParameterException>(() => new BrigadeTitles(SectionTypeTable.Parse(TypesJson), ParameterTable.Parse("P-BRG-01 = min=3 max=5")));
        Assert.Throws<ParameterFormatException>(() => Titles("0"));
    }

    [Fact] public void P_TAG_01_shipped_parameter_is_4_and_decided()
    {
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(4, shipped.GetInt("P-TAG-01"));
        Assert.False(shipped.IsPlaceholder("P-TAG-01"));
    }

    [Fact] public void BRG_030_title_follows_the_Sections_when_they_change()
    {
        var titles = Titles();
        var b = B("rifle", "rifle", "rifle", "heavy");
        Assert.Equal(BrigadeTitle.Infantry, titles.TitleOf(b));
        b.RemoveSection(0); // what a transfer does (#115): [rifle, heavy]
        b.RemoveSection(0);
        Assert.Equal(BrigadeTitle.Combined, titles.TitleOf(b));
        b.RemoveSection(0); // [heavy]
        b.AddSection(new Section("gun", 10));
        b.AddSection(new Section("gun", 10));
        Assert.Equal(BrigadeTitle.Artillery, titles.TitleOf(b));
    }

    [Fact] public void BRG_030_precedence_Strange_beats_the_majority_class()
        => Assert.Equal(BrigadeTitle.Strange, Titles().TitleOf(B("weird-inf", "weird-inf", "weird-inf", "weird-inf", "rifle")));

    [Fact] public void BRG_030_precedence_Combined_beats_the_majority_class()
        => Assert.Equal(BrigadeTitle.Combined, Titles().TitleOf(B("rifle", "rifle", "rifle", "heavy", "gun")));

    [Fact] public void BRG_030_type_is_the_class_not_the_Section_type()
        => Assert.Equal(BrigadeTitle.Infantry, Titles().TitleOf(B("rifle", "rifle", "rifle", "sniper", "shotgun")));

    [Fact] public void BRG_030_precedence_Strange_beats_Combined()
        => Assert.Equal(BrigadeTitle.Strange, Titles().TitleOf(B("weird-inf", "weird-inf", "weird-heavy", "weird-heavy", "gun")));
}
