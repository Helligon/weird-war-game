using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>Bridge territory (MAP-059, #362), forming rejections (FOW-021, #368), unseen placement (CRD-032) and trenches against a base's attack (MAP-061).</summary>
public class Dec150AndBugTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // A bridged river hex next to the west HQ.
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{\"river\":[[0,0]]},\"bridges\":[[0,0]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[7,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);

    private static GameState NewGame()
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        return g;
    }

    private static string Reason(GameState g, ICommand command)
    {
        var hash = g.ComputeHash();
        var result = g.ApplyCommand(command);
        Assert.False(result.Accepted);
        Assert.Equal(hash, g.ComputeHash());
        return result.Reason!;
    }

    [Fact]
    public void MAP_059_a_bridge_hex_is_never_territory()
    {
        var g = NewGame();
        Assert.Equal(1, At(0).DistanceTo(At(0, 0)));
        Assert.DoesNotContain(At(0, 0), g.Territory!.HexesOf(g, "west"));
        Assert.Contains(At(1), g.Territory!.HexesOf(g, "west"));
    }

    [Theory]
    [InlineData("hq-east")]
    [InlineData("supply-1")]
    public void FOW_021_forming_at_a_location_not_your_own_base_gives_the_unknown_location_reason(string location)
    {
        var g = NewGame();
        Assert.Equal(Reason(g, new RollBrigadeCommand("west", "nowhere", 3)).Replace("nowhere", location),
            Reason(g, new RollBrigadeCommand("west", location, 3)));
    }

    // Every placement hex is on or next to an own Brigade, so always in view; an unseen hex is refused before its contents are read.
    [Theory]
    [InlineData("newFob")]
    [InlineData("fieldDepot")]
    [InlineData("bridgelayer")]
    public void CRD_032_placing_on_an_unseen_hex_gives_the_same_reason_with_or_without_an_enemy_there(string card)
    {
        var g = NewGame();
        var f = g.Factions.Single(x => x.Id == "west");
        f.Cp = 20;
        f._hand.Clear();
        f._hand.Add(card);
        var own = Of(g, "west");
        own.Position = At(4);
        var command = new PlayCardCommand("west", card, own.Id + " 7,1");
        var empty = Reason(g, command);
        Of(g, "east").Position = At(7);
        Assert.Equal(empty, Reason(g, command));
    }

    [Theory]
    [InlineData(false, "8,8,8")]
    [InlineData(true, "8,9,9")]
    public void MAP_061_CRD_028_a_trenched_Brigade_takes_less_from_a_base_attack(bool trenches, string healths)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson),
            ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        Of(g, "east").Position = At(1);
        if (trenches) g.AddTrenches(At(1));
        var result = g.ApplyCommand(new BaseAttackCommand("west", "hq-west", Of(g, "east").Id));
        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(healths, string.Join(",", Of(g, "east").Sections.Select(s => s.Health)));
    }
}
