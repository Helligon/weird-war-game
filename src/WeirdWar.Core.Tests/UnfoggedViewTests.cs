using System.Text.Json;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class UnfoggedViewTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // West HQ (0,0), east HQ (11,7), neutral major-1 (8,1). A mountain at (0,7), a bridged river at (3,3).
    private const string Map =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{\"mountain\":[[0,7]],\"river\":[[3,3]]},\"bridges\":[[3,3]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[8,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=2 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame() => StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
    private static HexCoord Hex(int c, int r) => HexCoord.FromOffset(c, r);
    private static UnfoggedView All(GameState g) => g.FogOfWar!.UnfoggedViewOf(g);
    private static string Seen(GameState g, string f) => JsonSerializer.Serialize(g.FogOfWar!.ViewFor(g, f));

    [Fact]
    public void SCR_014_the_unfogged_view_lists_every_brigade_and_location_hidden_or_not()
    {
        var g = NewGame();
        // Nothing of the other side is in sight at the start.
        Assert.Empty(g.FogOfWar!.ViewFor(g, "west").EnemyBrigades);
        Assert.DoesNotContain(g.FogOfWar!.ViewFor(g, "west").Locations, l => l.Id == "hq-east");

        var v = All(g);

        Assert.Equal(new[] { "hq-east", "hq-west", "major-1" }, v.Locations.Select(l => l.Id));
        Assert.Equal(new[] { Hex(11, 7), Hex(0, 0), Hex(8, 1) }, v.Locations.Select(l => l.Position));
        Assert.Equal(new string?[] { "east", "west", null }, v.Locations.Select(l => l.Owner));
        Assert.Equal(new[] { LocationType.Hq, LocationType.Hq, LocationType.Major }, v.Locations.Select(l => l.Type));
        Assert.Equal(2, v.Brigades.Count);
        foreach (var b in g.Brigades)
        {
            var shown = v.Brigades.Single(x => x.Id == b.Id);
            Assert.Equal((b.Faction, b.Position, b.Number), (shown.Faction, shown.Position, shown.Number));
            Assert.Equal(b.Sections.Select(s => (s.TypeId, s.Health)), shown.Sections.Select(s => (s.TypeId, s.Health)));
            Assert.Equal(g.BrigadeTitles!.TitleOf(b), shown.Title);
        }
    }

    [Fact]
    public void SCR_014_the_unfogged_view_holds_all_terrain_bridges_and_trenches()
    {
        var g = NewGame();
        g.AddTrenches(Hex(10, 6)); // out of west's sight

        var v = All(g);

        Assert.Equal(12 * 8, v.Terrain.Count);
        Assert.Equal(TerrainType.Mountain, v.Terrain.Single(h => h.Position == Hex(0, 7)).Terrain);
        Assert.Equal(new[] { Hex(3, 3) }, v.Bridges);
        Assert.Equal(new[] { Hex(10, 6) }, v.Trenches);
        Assert.Empty(g.FogOfWar!.ViewFor(g, "west").Trenches);
    }

    [Fact]
    public void SCR_014_reading_the_unfogged_view_changes_no_hash_view_or_memory()
    {
        var g = NewGame();
        var hash = g.ComputeHash();
        var west = Seen(g, "west");
        var east = Seen(g, "east");

        All(g);

        Assert.Equal(hash, g.ComputeHash()); // the hash covers each Faction's memory
        Assert.Equal(west, Seen(g, "west"));
        Assert.Equal(east, Seen(g, "east"));
    }

    [Fact]
    public void SCR_014_the_unfogged_view_is_a_copy_that_later_changes_do_not_alter()
    {
        var g = NewGame();
        var v = All(g);
        var brigade = g.Brigades.First();
        var health = brigade.Sections[0].Health;

        brigade.Sections[0].Health = health - 1;
        g.AddTrenches(Hex(5, 5));

        Assert.Equal(health, v.Brigades.Single(b => b.Id == brigade.Id).Sections[0].Health);
        Assert.Empty(v.Trenches);
    }

    [Fact]
    public void FOW_001_the_faction_view_still_hides_what_fog_hides_after_the_unfogged_view_is_read()
    {
        var g = NewGame();
        All(g);

        var v = g.FogOfWar!.ViewFor(g, "west");

        Assert.Empty(v.EnemyBrigades);
        Assert.Equal(new[] { "hq-west" }, v.Locations.Select(l => l.Id));
        Assert.Single(v.OwnBrigades);
    }
}
