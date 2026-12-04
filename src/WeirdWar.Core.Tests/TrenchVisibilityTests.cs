using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-325: who sees trenches (CRD-028, MAP-016, MAP-027, MAP-059, FOW-001, FOW-009, FOW-013, TEC-008).</summary>
public class TrenchVisibilityTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"x-odd\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":5,\"health\":5,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 10\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2";


    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static readonly HexCoord Trench = At(4, 3);

    private static GameState NewGame(string parameters = Params, string map = MapJson)
        => StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));

    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);
    private static FactionView View(GameState g, string faction) => g.FogOfWar!.ViewFor(g, faction);
    private static LocationState Hq(GameState g, string faction) => g.Locations.Single(l => l.Id == "hq-" + faction);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    // The Brigades start on their HQs, so neither Faction sees the trench hex until a test moves something.
    private static GameState Dug(string parameters = Params)
    {
        var g = NewGame(parameters);
        g.AddTrenches(Trench);
        return g;
    }

    [Fact]
    public void CRD_028_MAP_016_MAP_027_trenches_in_a_Factions_territory_are_shown_even_beyond_its_sight()
    {
        // Territory radius 5, beyond the HQ's sight of 3.
        var g = Dug(Params.Replace("P-MAP-02 = minus=1 min=1", "P-MAP-02 = minus=0 min=5"));
        Assert.DoesNotContain(Trench, g.FogOfWar!.VisibleHexes(g, "west"));
        Assert.Contains(Trench, g.Territory!.HexesOf(g, "west"));
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
        EndTurn(g);
        Hq(g, "west").Owner = null;   // out of territory: still remembered (FOW-009, DEC-146)
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
    }

    [Fact]
    public void CRD_028_trenches_in_a_Factions_sight_range_are_shown()
    {
        var g = Dug();
        Of(g, "west").Position = At(3, 3);
        Assert.DoesNotContain(Trench, g.Territory!.HexesOf(g, "west"));
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
        Assert.Empty(View(g, "east").Trenches);
    }

    [Fact]
    public void CRD_028_FOW_005_trenches_shown_by_Recon_are_seen_and_remembered()
    {
        var g = Dug();
        g.AddReconReveal("west", Trench);
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
        for (var i = 0; i < 4; i++) EndTurn(g);
        Assert.Empty(g.ReconReveals);
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
    }

    [Fact]
    public void CRD_028_a_Faction_that_never_had_the_hex_in_territory_or_sight_is_shown_nothing_and_told_nothing()
    {
        var dug = Dug();
        var plain = NewGame();
        EndTurn(dug);
        EndTurn(plain);
        foreach (var f in new[] { "east", "west" })
        {
            Assert.Empty(View(dug, f).Trenches);
            Assert.Equal(View(plain, f).Terrain.Select(h => h.Terrain), View(dug, f).Terrain.Select(h => h.Terrain));
        }
        Assert.DoesNotContain("knowntrench=", dug.CanonicalText());
    }

    [Fact]
    public void CRD_028_FOW_009_trenches_once_seen_are_remembered_out_of_territory_and_sight_by_that_Faction_only()
    {
        var g = Dug();
        var b = Of(g, "west");
        var home = b.Position;
        b.Position = At(3, 3);
        EndTurn(g);
        b.Position = home;
        EndTurn(g);
        Assert.DoesNotContain(Trench, g.FogOfWar!.VisibleHexes(g, "west"));
        Assert.Equal(new[] { Trench }, View(g, "west").Trenches);
        Assert.Empty(View(g, "east").Trenches);
        Assert.Contains("\nknowntrench=west 4,3\n", g.CanonicalText());
        Assert.DoesNotContain("knowntrench=east", g.CanonicalText());
    }

    [Fact]
    public void CRD_028_the_digging_Faction_follows_the_same_rule_so_trenches_it_has_not_seen_are_hidden_from_it()
    {
        // No owner is recorded, so whoever stands there sees them and nobody else does, whichever Faction dug.
        foreach (var (near, far) in new[] { ("west", "east"), ("east", "west") })
        {
            var g = NewGame();
            Of(g, near).Position = Trench;
            g.AddTrenches(Trench);
            Assert.Equal(new[] { Trench }, View(g, near).Trenches);
            Assert.Empty(View(g, far).Trenches);
        }
    }

    [Fact]
    public void CRD_028_FOW_013_a_Brigade_remembers_trenches_it_passes_on_its_way()
    {
        var g = Dug();
        var faction = g.ActiveFaction!;
        var b = Of(g, faction);
        var home = b.Position;
        b.Position = At(3, 3);
        g.UpdateKnowledge(faction);   // the call a move makes for each hex it enters
        b.Position = home;
        Assert.Equal(new[] { Trench }, View(g, faction).Trenches);
    }

    [Fact]
    public void CRD_028_MAP_059_a_bridge_hex_is_not_territory_so_its_trenches_need_sight()
    {
        var map = MapJson.Replace("\"terrain\":{}", "\"terrain\":{\"river\":[[4,3]]},\"bridges\":[[4,3]]")
            .Replace(",{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}", "");
        var g = NewGame(Params.Replace("P-MAP-02 = minus=1 min=1", "P-MAP-02 = minus=0 min=5"), map);
        g.AddTrenches(Trench);
        Assert.Empty(View(g, "west").Trenches);
    }

    [Fact]
    public void TEC_008_the_view_is_a_copy_so_later_trenches_do_not_appear_in_it()
    {
        var g = Dug();
        Of(g, "west").Position = At(3, 3);
        var view = View(g, "west");
        g.AddTrenches(At(3, 4));
        Assert.Equal(new[] { Trench }, view.Trenches);
        Assert.Equal(new[] { At(3, 4), Trench }.OrderBy(h => h.ToOffset().Column), View(g, "west").Trenches);
    }
}
