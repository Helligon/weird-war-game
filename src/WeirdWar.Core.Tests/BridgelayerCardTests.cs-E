using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BridgelayerCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}}}";

    // 14x10, odd-q. River hexes: (6,4) has plain on all six sides; (9,4) already has a bridge; (2,4) has mountains N, SW and SE, so its
    // neighbours NE (3,3), NW (1,3) and S (2,5) are land but no two are opposite; (6,7) has a river N (6,6) and mountains SW and SE;
    // (10,7) has a bridged river N (10,6) and mountains SW (9,7) and SE (11,7). (12,0) is a river hex on the map edge whose opposite
    // neighbours are partly off the map. (3,8) is plain, not a river hex.
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":10,\"terrain\":{\"mountain\":[[2,3],[1,4],[3,4],[5,7],[7,7],[9,7],[11,7]]," +
        "\"river\":[[6,4],[9,4],[2,4],[6,7],[6,6],[10,7],[10,6],[12,0]]},\"bridges\":[[9,4],[10,6]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[6,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"bridgelayer\":{\"name\":\"Bridgelayer\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = 5\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = 3";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    private static (GameState g, FactionState f, Brigade b) Setup(int cp = 5)
    {
        var g = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        g.ActiveFaction = "east";
        var f = g.Factions.Single(x => x.Id == "east");
        f._hand.Clear();
        f._hand.AddRange(new[] { "bridgelayer", "alpha" });
        f.Cp = cp;
        var b = g.Brigades.First(x => x.Faction == "east");
        b.Position = At(6, 5);
        return (g, f, b);
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand("east", "bridgelayer", target));

    private static void AssertRejected(GameState g, FactionState f, CommandResult r, string hash)
    {
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
        Assert.Contains("bridgelayer", f.Hand);
    }

    [Fact]
    public void CRD_019_a_river_hex_with_opposite_passable_land_gets_a_bridge_a_brigade_can_cross_TRN_024()
    {
        var (g, f, b) = Setup();
        var cross = new MoveBrigadeCommand("east", b.Id, new[] { At(6, 4), At(6, 3) });
        Assert.False(g.ApplyCommand(cross).Accepted);
        Assert.Equal(At(6, 5), b.Position);

        var r = Play(g, "6,4");

        Assert.True(r.Accepted, r.Reason);
        Assert.True(g.HasBridge(At(6, 4)));
        Assert.Equal(4, f.Cp);
        var moved = g.ApplyCommand(cross);
        Assert.True(moved.Accepted, moved.Reason);
        Assert.Equal(At(6, 3), b.Position);
    }

    [Fact]
    public void CRD_019_a_river_hex_with_no_pair_of_opposite_passable_land_neighbours_is_rejected_and_nothing_changes()
    {
        var (g, f, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, "2,4"), hash);   // land on three sides, none opposite
        AssertRejected(g, f, Play(g, "12,0"), hash);  // partly off the map
        Assert.False(g.HasBridge(At(2, 4)));
    }

    [Fact]
    public void CRD_019_a_river_or_bridged_river_neighbour_is_not_passable_land()
    {
        var (g, f, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, "6,7"), hash);    // N is an unbridged river
        AssertRejected(g, f, Play(g, "10,7"), hash);   // N is a bridged river
    }

    [Theory]
    [InlineData("3,8")]    // plain
    [InlineData("2,3")]    // mountain
    [InlineData("6,9")]    // an HQ
    [InlineData("20,20")]  // off the map
    public void CRD_019_a_hex_that_is_not_a_river_hex_is_rejected_and_nothing_changes(string hex)
    {
        var (g, f, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, hex), hash);
    }

    [Fact]
    public void CRD_019_a_river_hex_that_already_has_a_bridge_is_rejected_and_nothing_changes()
    {
        var (g, f, _) = Setup();
        Assert.True(g.HasBridge(At(9, 4)));
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, "9,4"), hash);
        Assert.True(Play(g, "6,4").Accepted);
        f._hand.Add("bridgelayer");
        hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, "6,4"), hash);   // the one this Card made
    }

    [Theory]
    [InlineData("")]
    [InlineData("6")]
    [InlineData("6,4,1")]
    [InlineData("a,4")]
    [InlineData("-6,4")]
    [InlineData("1 6,4")]
    public void CRD_019_a_bad_target_is_rejected_and_nothing_changes(string target)
    {
        var (g, f, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, target), hash);
    }

    [Fact]
    public void CRD_019_the_card_adds_exactly_one_bridge()
    {
        var (g, _, _) = Setup();
        var before = g.Bridges.ToList();
        Assert.True(Play(g, "6,4").Accepted);
        Assert.Equal(before.Count + 1, g.Bridges.Count);
        Assert.Equal(new[] { At(6, 4) }, g.Bridges.Except(before).ToArray());
    }

    [Fact]
    public void MAP_054_the_bridge_is_not_a_location_so_it_gives_no_income_and_cannot_be_captured()
    {
        var (g, _, _) = Setup();
        var locations = g.Locations.Select(l => l.Id).ToList();
        var income = g.IncomeRules!.Calculate(g, "east");
        Assert.True(Play(g, "6,4").Accepted);
        Assert.Equal(locations, g.Locations.Select(l => l.Id).ToList());
        Assert.DoesNotContain(g.Locations, l => l.Position == At(6, 4));
        var after = g.IncomeRules!.Calculate(g, "east");
        Assert.Equal(income.Sp, after.Sp);
        Assert.Equal(income.Cp, after.Cp);
    }

    [Fact]
    public void MAP_056_a_bridged_river_hex_costs_the_same_to_enter_as_an_open_hex()
    {
        var (g, _, _) = Setup();
        Assert.Null(g.TerrainCostFactor(At(6, 4)));
        Assert.True(Play(g, "6,4").Accepted);
        Assert.Equal(g.TerrainCostFactor(At(6, 3)), g.TerrainCostFactor(At(6, 4)));
        Assert.Equal(1, g.TerrainCostFactor(At(6, 4)));
    }

    [Fact]
    public void CRD_001_not_enough_cp_is_rejected_and_nothing_changes()
    {
        var (g, f, _) = Setup(cp: 0);
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, "6,4"), hash);
        Assert.False(g.HasBridge(At(6, 4)));
    }

    [Fact]
    public void CRD_019_the_shipped_data_has_the_card_with_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("bridgelayer", out var card));
        Assert.NotNull(card.Effect);
        Assert.False(card.SingleUse);
    }

    [Fact]
    public void DLV_013_TEC_008_replay_from_the_command_log_of_a_game_with_a_bridgelayer_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, _) = Setup();
        Assert.True(Play(g, "6,4").Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        Assert.Contains(run.Log.Entries, e => e.Command is PlayCardCommand p && p.Target == "6,4");
        var (g2, _, _) = Setup();
        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
        Assert.True(g2.HasBridge(At(6, 4)));
    }
}
