using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>VW1-390: each Brigade has a stable number per side (SCR-020, TEC-008).</summary>
public class BrigadeNumberTests
{
    // Four types in id order: a-inf 3, b-hvy 7, c-sup 4, d-art 9 SP.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"b-hvy\":{\"class\":\"Heavy\",\"spCost\":7,\"healthPerUnit\":2,\"maxUnits\":4,\"health\":8,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"c-sup\":{\"class\":\"Support\",\"spCost\":4,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[6,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState Started() => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson),
        ParameterTable.Parse(Params.Replace("P-RES-05 = 50", "P-RES-05 = 500")));

    private static void Form(GameState g)
    {
        var faction = g.ActiveFaction!;
        var roll = g.ApplyCommand(new RollBrigadeCommand(faction, "hq-" + faction, 3));
        Assert.True(roll.Accepted, roll.Reason);
        var confirm = g.ApplyCommand(new ConfirmBrigadeCommand(faction));
        Assert.True(confirm.Accepted, confirm.Reason);
    }

    private static int[] Numbers(GameState g, string faction) => g.Brigades.Where(b => b.Faction == faction).Select(b => b.Number).ToArray();

    [Fact]
    public void SCR_020_a_side_with_no_brigades_numbers_them_1_2_3_from_one_count_across_titles()
    {
        var g = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Empty(g.Brigades);
        var types = new[] { "a-inf", "b-hvy", "d-art" };
        foreach (var type in types)
            g.AddBrigade(new Brigade(g.TakeBrigadeId(), "west", 1, HexCoord.FromOffset(0, 2), new List<Section> { new Section(type, 6) }));

        Assert.Equal(new[] { 1, 2, 3 }, Numbers(g, "west"));
        Assert.Equal(3, g.Brigades.Select(b => g.BrigadeTitles!.TitleOf(b.Sections.Select(s => s.TypeId).ToList())).Distinct().Count());
    }

    [Fact]
    public void SCR_020_BRG_038_the_brigade_rolled_and_confirmed_in_setup_is_number_1()
    {
        var g = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params.Replace("P-RES-05 = 50", "P-RES-05 = 500")));
        foreach (var faction in new[] { "west", "east" })
        {
            var roll = g.ApplyCommand(new RollBrigadeCommand(faction, "hq-" + faction, 3));
            Assert.True(roll.Accepted, roll.Reason);
            var confirm = g.ApplyCommand(new ConfirmBrigadeCommand(faction));
            Assert.True(confirm.Accepted, confirm.Reason);
        }

        Assert.Equal(new[] { 1 }, Numbers(g, "west"));
        Assert.Equal(new[] { 1 }, Numbers(g, "east"));
    }

    [Fact]
    public void SCR_020_each_faction_has_its_own_count_and_confirming_a_roll_takes_the_next_number()
    {
        var g = Started();
        Assert.Equal(new[] { 1 }, Numbers(g, "west")); // setup
        Assert.Equal(new[] { 1 }, Numbers(g, "east"));

        Form(g);
        Assert.Equal(new[] { 1, 2 }, Numbers(g, "west"));
        Assert.Equal(new[] { 1 }, Numbers(g, "east"));
        Assert.Equal(new[] { 1, 2 }, g.FogOfWar!.ViewFor(g, "west").OwnBrigades.Select(b => b.Number));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SCR_020_a_lost_brigades_number_is_not_reused_and_the_others_keep_theirs(bool wipedOut)
    {
        var g = Started();
        Form(g);
        var first = g.Brigades.Single(b => b.Faction == "west" && b.Number == 1);
        while (first.Sections.Count > 0) g.RemoveSectionFromBrigade(first, 0, wipedOut);
        Assert.DoesNotContain(first, g.Brigades);
        Form(g);

        Assert.Equal(new[] { 2, 3 }, Numbers(g, "west"));
    }

    [Fact]
    public void SCR_020_a_change_of_title_does_not_change_the_number()
    {
        var g = Started();
        var b = g.Brigades.Single(x => x.Faction == "west");
        string Title() => g.BrigadeTitles!.TitleOf(b.Sections.Select(s => s.TypeId).ToList()).ToString();
        var before = Title();
        var old = b.Sections.Count;
        for (var i = 0; i < 3; i++) b.AddSection(new Section("d-art", 6));
        for (var i = 0; i < old; i++) g.RemoveSectionFromBrigade(b, 0);

        Assert.NotEqual(before, Title());
        Assert.Equal(1, b.Number);
    }

    [Fact]
    public void SCR_020_TEC_008_the_numbers_and_the_count_are_in_the_hash()
    {
        var g = Started();
        Assert.Contains(g.CanonicalText().Split('\n'), l => l.StartsWith("faction=west ") && l.EndsWith(" brigades=1"));
        Assert.Contains(g.CanonicalText().Split('\n'), l => l.StartsWith("brigade=") && l.Contains(" faction=west number=1 "));
    }

    [Fact]
    public void SCR_020_TEC_008_a_saved_and_replayed_game_has_the_same_numbers_and_hash()
    {
        var game = SaveTests.Played();
        var registry = CommandRegistry.CreateDefault();
        var loaded = registry.LoadSave(registry.WriteSave(game, "front.json"), MapImporter.Parse(SaveTests.MapJson),
            SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Cards());

        Assert.NotEmpty(game.Brigades);
        Assert.All(game.Brigades, b => Assert.True(b.Number > 0));
        Assert.Equal(game.Brigades.Select(b => (b.Faction, b.Number)), loaded.Brigades.Select(b => (b.Faction, b.Number)));
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
    }
}
