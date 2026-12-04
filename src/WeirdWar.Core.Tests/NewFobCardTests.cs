using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class NewFobCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // 14x10. East's HQ is at (6,5) with territory radius 2 (P-FOW-03 hq=3, minus 1). Around the Brigade's usual hex (6,4): (5,3) is an
    // unbridged river, (7,3) a bridged river, (5,4) a mountain, (6,3) and (7,4) are plain and inside the territory, (6,6) is two hexes
    // away. (6,2) is plain and outside the territory, next to (6,3).
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":10,\"terrain\":{\"mountain\":[[5,4]],\"river\":[[5,3],[7,3]]},\"bridges\":[[7,3]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[6,5],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"newFob\":{\"name\":\"New FOB\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"singleUse\":true}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = 3";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    private static HexCoord Hex(string hex) => At(int.Parse(hex.Split(',')[0]), int.Parse(hex.Split(',')[1]));

    private static (GameState g, FactionState f, Brigade b, Brigade enemy) Setup(int cp = 5, int brigadeRow = 4)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        g.ActiveFaction = "east";
        var f = g.Factions.Single(x => x.Id == "east");
        f._hand.Clear();
        f._hand.AddRange(new[] { "newFob", "alpha" });
        f.Cp = cp;
        var b = g.Brigades.First(x => x.Faction == "east");
        b.Position = At(6, brigadeRow);
        return (g, f, b, g.Brigades.First(x => x.Faction == "west"));
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand("east", "newFob", target));

    private static void AssertRejected(GameState g, FactionState f, CommandResult r, string hash)
    {
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
        Assert.Contains("newFob", f.Hand);
    }

    [Theory]
    [InlineData("6,4")]   // on the Brigade's hex
    [InlineData("6,3")]   // next to it, two hexes from the HQ
    [InlineData("7,4")]
    public void MAP_011_CRD_023_the_card_places_an_fob_owned_by_the_player_on_or_next_to_an_own_brigade_within_the_territory(string hex)
    {
        var (g, f, b, _) = Setup();
        var r = Play(g, b.Id + " " + hex);
        Assert.True(r.Accepted, r.Reason);
        var fob = g.Locations.Single(l => l.Id.StartsWith("fob-"));
        Assert.Equal("east", fob.Owner);
        Assert.Equal(LocationType.Fob, fob.Type);
        Assert.Equal(Hex(hex), fob.Position);
        Assert.Equal(4, f.Cp);
    }

    [Fact]
    public void MAP_012_MAP_011_an_fob_placed_by_the_card_starts_at_the_fob_maximum_health()
    {
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b.Id + " 6,4").Accepted);
        Assert.Equal(20, g.Locations.Single(l => l.Id.StartsWith("fob-")).Health);
    }

    [Fact]
    public void MAP_011_a_hex_outside_the_territory_is_rejected_and_nothing_changes()
    {
        var (g, f, b, _) = Setup(brigadeRow: 3);
        var hash = g.ComputeHash();
        Assert.DoesNotContain(At(6, 2), g.Territory!.HexesOf(g, "east"));
        AssertRejected(g, f, Play(g, b.Id + " 6,2"), hash);
        Assert.Equal(5, f.Cp);
    }

    [Theory]
    [InlineData("6,6")]   // in the territory but two hexes from the Brigade
    [InlineData("6,5")]   // the HQ's hex, a location
    [InlineData("5,4")]   // a mountain
    public void CRD_023_a_hex_not_next_to_the_brigade_or_with_a_location_or_impassable_is_rejected_and_nothing_changes(string hex)
    {
        var (g, f, b, _) = Setup();
        var hash = g.ComputeHash();
        Assert.Contains(Hex(hex), g.Territory!.HexesOf(g, "east"));
        AssertRejected(g, f, Play(g, b.Id + " " + hex), hash);
    }

    [Fact]
    public void CRD_023_a_hex_with_an_enemy_brigade_is_rejected_and_nothing_changes()
    {
        var (g, f, b, enemy) = Setup();
        enemy.Position = At(7, 4);
        var hash = g.ComputeHash();
        AssertRejected(g, f, Play(g, b.Id + " 7,4"), hash);
    }

    [Theory]
    [InlineData("5,3")]   // a river hex with no bridge
    [InlineData("7,3")]   // a bridged river hex
    public void MED_007_CRD_023_a_river_hex_bridged_or_not_is_rejected_and_nothing_changes(string hex)
    {
        var (g, f, b, _) = Setup();
        var hash = g.ComputeHash();
        Assert.Equal(hex == "5,3", g.Territory!.HexesOf(g, "east").Contains(Hex(hex))); // MAP-059: the bridged one is not territory
        AssertRejected(g, f, Play(g, b.Id + " " + hex), hash);
    }

    [Fact]
    public void CRD_023_the_card_cannot_use_an_enemy_brigade_or_a_bad_target()
    {
        var (g, f, b, enemy) = Setup();
        enemy.Position = At(7, 4); // next to the target, so only the ownership check can reject it
        var hash = g.ComputeHash();
        Assert.Equal(1, enemy.Position.DistanceTo(At(6, 4)));
        AssertRejected(g, f, Play(g, enemy.Id + " 6,4"), hash);
        Assert.Equal("There is no Brigade " + enemy.Id, Play(g, enemy.Id + " 6,4").Reason);
        AssertRejected(g, f, Play(g, b.Id + " 6"), hash);
        AssertRejected(g, f, Play(g, ""), hash);
    }

    [Fact]
    public void MAP_011_the_played_card_is_in_no_pile_and_never_returns()
    {
        var (g, f, b, _) = Setup();
        f._deck.RemoveAll(c => c == "newFob");
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        Assert.DoesNotContain("newFob", f.Hand);
        Assert.DoesNotContain("newFob", f.Discard);
        Assert.DoesNotContain("newFob", f.Deck);
    }

    [Fact]
    public void MAP_011_the_card_costs_its_own_cp_not_the_rising_upgrade_cost()
    {
        var (g, f, b, _) = Setup();
        f.FobUpgrades = 3; // the next upgrade would cost 1 + 3 CP (P-MAP-03)
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        Assert.Equal(4, f.Cp);
        Assert.Equal(3, f.FobUpgrades); // a placed FOB is not an upgrade
    }

    [Fact]
    public void MAP_010_a_card_placed_fob_cannot_be_captured_by_an_enemy_brigade_standing_on_it()
    {
        var (g, _, b, enemy) = Setup();
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        enemy.Position = At(6, 3);
        TurnPhases.EndOfTurn(g, "west");
        var fob = g.Locations.Single(l => l.Id == "fob-6-3");
        Assert.Null(fob.Capturing);
        Assert.Equal("east", fob.Owner);
        TurnPhases.StartOfTurn(g, "west");
        Assert.Equal("east", fob.Owner);
    }

    [Fact]
    public void MAP_031_the_new_fob_pays_sp_at_the_owners_income_like_an_upgraded_fob()
    {
        var (g, _, b, _) = Setup();
        var before = g.IncomeRules!.Calculate(g, "east");
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        var after = g.IncomeRules!.Calculate(g, "east");
        Assert.Equal(before.Sp + 1, after.Sp);   // P-MAP-14, not the Supply ST bonus P-RES-04 (3)
        Assert.Equal(before.Cp, after.Cp);
    }

    [Fact]
    public void MAP_031_the_new_fob_gives_territory_like_any_fob()
    {
        var (g, _, b, _) = Setup(brigadeRow: 3);
        Assert.DoesNotContain(At(6, 2), g.Territory!.HexesOf(g, "east"));
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        Assert.Contains(At(6, 2), g.Territory!.HexesOf(g, "east")); // the FOB's radius is sight 2 minus 1
    }

    [Fact]
    public void MAP_031_the_new_fob_works_as_a_resupply_point()
    {
        var (g, f, b, _) = Setup(brigadeRow: 3); // two hexes from the HQ: out of its resupply range
        f.Reserve = 50;
        b.SP = g.Supply!.CapacityOf(b) - 10;
        var hash = g.ComputeHash();
        Assert.False(g.ApplyCommand(new DistributeSpCommand("east", b.Id, 5)).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        var sp = b.SP;
        Assert.True(g.ApplyCommand(new DistributeSpCommand("east", b.Id, 5)).Accepted);
        Assert.Equal(sp + 5, b.SP);
    }

    [Fact]
    public void MAP_011_TEC_008_the_new_fob_is_in_the_hash()
    {
        var (g, _, b, _) = Setup();
        var before = g.ComputeHash();
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        Assert.Contains("location=fob-6-3 owner=east\n", g.CanonicalText());
        Assert.NotEqual(before, g.ComputeHash());
    }

    [Fact]
    public void MAP_011_the_shipped_data_has_the_card_as_single_use_with_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("newFob", out var card));
        Assert.True(card.SingleUse);
        Assert.NotNull(card.Effect);
    }

    [Fact]
    public void DLV_013_TEC_008_replay_from_the_command_log_of_a_game_with_a_new_fob_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b.Id + " 6,3").Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        Assert.Contains(run.Log.Entries, e => e.Command is PlayCardCommand p && p.Target == b.Id + " 6,3");
        var (g2, _, _, _) = Setup();
        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }
}
