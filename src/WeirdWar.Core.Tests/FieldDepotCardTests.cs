using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class FieldDepotCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // 12x8. The active Faction's Brigade stands at (5,3) (an odd column: its neighbours are (5,2) mountain, (5,4) river with no bridge,
    // (6,3) bridged river, (4,3) sea, (6,4) free and (4,4) a neutral Supply ST).
    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{\"mountain\":[[5,2]],\"river\":[[6,3],[5,4]],\"sea\":[[4,3]]},\"bridges\":[[6,3]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"st-a\",\"type\":\"supply\",\"at\":[4,4]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"fieldDepot\":{\"name\":\"Field depot\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"singleUse\":true}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = 3";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    private static (GameState g, FactionState f, Brigade b, Brigade enemy) Setup(int cp = 5)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
        f._hand.Clear();
        f._hand.AddRange(new[] { "fieldDepot", "alpha" });
        f.Cp = cp;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.Position = At(5, 3);
        return (g, f, b, g.Brigades.First(x => x.Faction != f.Id));
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "fieldDepot", target));

    private static void AssertRejected(GameState g, CommandResult r, string hash)
    {
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
    }

    [Theory]
    [InlineData("5,3")]   // on the Brigade's hex
    [InlineData("6,4")]   // next to it
    public void SUP_014_CRD_023_the_card_places_a_supply_st_owned_by_the_player_on_or_next_to_an_own_brigade(string hex)
    {
        var (g, f, b, _) = Setup();
        Assert.True(Play(g, b.Id + " " + hex).Accepted);
        var depot = g.Locations.Single(l => l.Id.StartsWith("depot-"));
        Assert.Equal(f.Id, depot.Owner);
        Assert.Equal(LocationType.Supply, depot.Type);
        var parts = hex.Split(',');
        Assert.Equal(At(int.Parse(parts[0]), int.Parse(parts[1])), depot.Position);
        Assert.Equal(4, f.Cp);
    }

    [Fact]
    public void SUP_014_the_locations_stay_sorted_by_id_after_a_depot_is_added()
    {
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.Equal(g.Locations.Select(l => l.Id).OrderBy(x => x, StringComparer.Ordinal), g.Locations.Select(l => l.Id));
    }

    [Theory]
    [InlineData("7,3")]
    [InlineData("4,4")]
    [InlineData("0,0")]
    [InlineData("5,2")]
    [InlineData("4,3")]
    public void CRD_023_a_hex_not_next_to_the_brigade_or_with_a_location_or_impassable_is_rejected_and_nothing_changes(string hex)
    {
        var (g, f, b, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " " + hex), hash);
        Assert.Contains("fieldDepot", f.Hand);
        Assert.Equal(5, f.Cp);
    }

    [Fact]
    public void CRD_023_a_hex_with_an_enemy_brigade_is_rejected_and_nothing_changes()
    {
        var (g, _, b, enemy) = Setup();
        enemy.Position = At(6, 4);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " 6,4"), hash);
    }

    [Theory]
    [InlineData("6,3")]   // a bridged river hex
    [InlineData("5,4")]   // a river hex with no bridge
    public void MED_007_CRD_023_a_river_hex_bridged_or_not_is_rejected_and_nothing_changes(string hex)
    {
        var (g, _, b, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " " + hex), hash);
    }

    [Fact]
    public void MED_007_CRD_023_a_brigade_standing_on_a_bridged_river_hex_cannot_place_a_depot_on_it()
    {
        var (g, _, b, _) = Setup();
        b.Position = At(6, 3);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " 6,3"), hash);
    }

    [Fact]
    public void CRD_023_a_hex_beyond_the_map_edge_is_rejected()
    {
        var (g, _, b, _) = Setup();
        b.Position = At(11, 3);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " 12,3"), hash);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{0}")]
    [InlineData("{0} abc")]
    [InlineData("{0} 6")]
    [InlineData("{0} 6,4 7,4")]
    [InlineData("{0} -6,4")]
    [InlineData("{0} 99999999999,3")]
    [InlineData("99 6,4")]
    public void CRD_023_a_bad_target_is_rejected_and_the_state_is_unchanged(string target)
    {
        var (g, _, b, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, string.Format(target, b.Id)), hash);
    }

    [Fact]
    public void CRD_023_the_card_cannot_use_an_enemy_brigade()
    {
        var (g, _, _, enemy) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, enemy.Id + " " + "11,6"), hash);
    }

    [Fact]
    public void CRD_001_CRD_023_not_enough_cp_is_rejected_and_no_depot_is_placed()
    {
        var (g, _, b, _) = Setup(cp: 0);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b.Id + " 6,4"), hash);
    }

    [Fact]
    public void SUP_014_the_played_card_is_in_no_pile_and_never_returns()
    {
        var (g, f, b, _) = Setup();
        f._deck.RemoveAll(c => c == "fieldDepot"); // the set-up replaced the dealt hand, so the one copy is the one in hand
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.DoesNotContain("fieldDepot", f.Hand);
        Assert.DoesNotContain("fieldDepot", f.Discard);
        Assert.DoesNotContain("fieldDepot", f.Deck);
    }

    [Fact]
    public void SUP_014_the_new_st_is_permanent_and_an_enemy_brigade_can_capture_it_like_any_st()
    {
        var (g, f, b, enemy) = Setup();
        var other = enemy.Faction;
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.True(g.ApplyCommand(new EndTurnCommand(f.Id)).Accepted);
        Assert.Equal(other, g.ActiveFaction);
        Assert.Equal(f.Id, g.Locations.Single(l => l.Id == "depot-6-4").Owner); // still there and owned after the turn passes
        enemy.Position = At(6, 4); // TRN-009: end the turn on it, then hold it to the start of the next turn
        Assert.True(g.ApplyCommand(new EndTurnCommand(other)).Accepted);
        Assert.True(g.ApplyCommand(new EndTurnCommand(f.Id)).Accepted);
        Assert.Equal(other, g.ActiveFaction);
        Assert.Equal(other, g.Locations.Single(l => l.Id == "depot-6-4").Owner);
    }

    [Fact]
    public void SUP_026_the_new_st_pays_sp_at_the_owners_income_like_another_supply_st()
    {
        var (g, f, b, _) = Setup();
        var before = g.IncomeRules!.Calculate(g, f.Id);
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        var after = g.IncomeRules!.Calculate(g, f.Id);
        Assert.Equal(before.Sp + 3, after.Sp);   // P-RES-04, as a Supply ST on the map
        Assert.Equal(before.Cp, after.Cp);       // RES-010: a Supply ST adds SP only
    }

    [Fact]
    public void SUP_026_the_enemy_does_not_gain_from_the_new_st_and_an_enemy_brigade_on_it_blocks_the_income()
    {
        var (g, f, b, enemy) = Setup();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        var income = g.IncomeRules!.Calculate(g, f.Id);
        Assert.Equal(5, g.IncomeRules.Calculate(g, enemy.Faction).Sp);
        enemy.Position = At(6, 4);
        Assert.Equal(income.Sp - 3, g.IncomeRules.Calculate(g, f.Id).Sp); // TRN-016
    }

    [Fact]
    public void SUP_026_a_brigade_next_to_the_new_st_can_resupply_there()
    {
        var (g, f, b, _) = Setup();
        f.Reserve = 50;
        b.SP = g.Supply!.CapacityOf(b) - 10;
        var hash = g.ComputeHash();
        Assert.False(g.ApplyCommand(new DistributeSpCommand(f.Id, b.Id, 5)).Accepted); // no resupply point within range yet
        Assert.Equal(hash, g.ComputeHash());
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        var sp = b.SP;
        Assert.True(g.ApplyCommand(new DistributeSpCommand(f.Id, b.Id, 5)).Accepted);
        Assert.Equal(sp + 5, b.SP);
    }

    [Fact]
    public void SUP_026_a_brigade_on_the_new_st_can_resupply_there()
    {
        var (g, f, b, _) = Setup();
        f.Reserve = 50;
        b.SP = g.Supply!.CapacityOf(b) - 10;
        var before = g.ComputeHash();
        var early = g.ApplyCommand(new DistributeSpCommand(f.Id, b.Id, 5));
        Assert.False(early.Accepted); // no owned location in reach until the depot exists
        Assert.Equal(before, g.ComputeHash());
        Assert.True(Play(g, b.Id + " 5,3").Accepted);
        Assert.True(g.ApplyCommand(new DistributeSpCommand(f.Id, b.Id, 5)).Accepted);
    }

    [Fact]
    public void MAP_015_the_new_location_is_of_the_ordinary_supply_type_and_there_is_no_depot_type()
    {
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.Equal(LocationType.Supply, g.Locations.Single(l => l.Id == "depot-6-4").Type);
        Assert.DoesNotContain(Enum.GetNames(typeof(LocationType)), n => n.Contains("depot", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SUP_014_TEC_008_the_new_st_is_in_the_hash()
    {
        var (g, _, b, _) = Setup();
        var before = g.ComputeHash();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.Contains("location=depot-6-4 owner=" + g.Locations.Single(l => l.Id == "depot-6-4").Owner + "\n", g.CanonicalText());
        Assert.NotEqual(before, g.ComputeHash());
    }

    [Fact]
    public void CRD_023_the_shipped_data_has_the_card_as_single_use_with_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("fieldDepot", out var card));
        Assert.True(card.SingleUse);
        Assert.NotNull(card.Effect);
    }

    [Fact]
    public void DLV_013_TEC_008_replay_from_the_command_log_of_a_game_with_a_field_depot_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        Assert.Contains(run.Log.Entries, e => e.Command is PlayCardCommand p && p.Target == b.Id + " 6,4");
        var (g2, _, _, _) = Setup();
        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }
}
