using System;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-306: the Dig in Card places trenches (CRD-001, CRD-010, CRD-025, CRD-028, P-CRD-10, DLV-013, DLV-014, TEC-008, TEC-019).</summary>
public class DigInCardTests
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

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"digIn\":{\"name\":\"Dig in\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 10\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2";

    private static GameState NewGame(ulong seed = 7, string cards = CardsJson)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(cards));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    // The own Brigade has three 10-health Sections (maximum 30); 50% is 15.
    private static (GameState, Brigade) Ready(string cards = CardsJson)
    {
        var g = NewGame(7, cards);
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("digIn");
        f._hand.Add("digIn");
        f.Cp = 10;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.Position = At(5, 3);
        return (g, b);
    }

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static string Target(HexCoord hex) { var (c, r) = hex.ToOffset(); return c + "," + r; }
    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "digIn", target));

    private static string Rejected(GameState g, string target)
    {
        var hash = g.ComputeHash();
        var log = g.Log.Count;
        var cp = Active(g).Cp;
        var hand = Active(g).Hand.Count;
        var r = Play(g, target);
        Assert.False(r.Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(log, g.Log.Count);
        Assert.Equal(cp, Active(g).Cp);
        Assert.Equal(hand, Active(g).Hand.Count);
        return r.Reason!;
    }

    [Fact]
    public void CRD_028_the_hex_with_an_own_Brigade_gets_trenches_recorded_with_no_owner()
    {
        var (g, b) = Ready();
        Assert.Empty(g.Trenches);
        Assert.DoesNotContain("trench=", g.CanonicalText());
        Assert.True(Play(g, "5,3").Accepted);
        Assert.Equal(new[] { b.Position }, g.Trenches);
        Assert.True(g.HasTrenches(At(5, 3)));
        Assert.Contains("\ntrench=5,3\n", g.CanonicalText());   // the whole line: a hex and no Faction
    }

    [Fact]
    public void CRD_028_a_hex_with_no_own_Brigade_is_rejected_whether_empty_enemy_held_or_already_dug()
    {
        var (g, _) = Ready();
        var enemy = g.Brigades.First(x => x.Faction != g.ActiveFaction);
        enemy.Position = At(8, 4);
        var empty = Rejected(g, "7,4");
        // The reason is the same whatever the player may not see on the hex.
        Assert.Equal(empty.Replace(At(7, 4).ToString(), At(8, 4).ToString()), Rejected(g, "8,4"));
        g.AddTrenches(At(8, 4));
        Assert.Equal(empty.Replace(At(7, 4).ToString(), At(8, 4).ToString()), Rejected(g, "8,4"));
    }

    [Fact]
    public void CRD_010_a_target_that_is_not_a_hex_or_is_off_the_map_is_rejected()
    {
        var (g, _) = Ready();
        Rejected(g, "");
        Rejected(g, "nowhere");
        Rejected(g, "5,3,1");
        Rejected(g, "50,50");
    }

    [Fact]
    public void CRD_028_a_hex_that_already_has_trenches_is_rejected_and_nothing_is_spent()
    {
        var (g, _) = Ready();
        Assert.True(Play(g, "5,3").Accepted);
        Assert.Contains("already has trenches", Rejected(g, "5,3"));
        Assert.Single(g.Trenches);
    }

    [Fact]
    public void CRD_028_P_CRD_10_CRD_025_the_CP_cost_is_spent_and_the_Card_is_discarded()
    {
        var (g, _) = Ready();
        var f = Active(g);
        var discard = f.Discard.Count;
        Assert.True(Play(g, "5,3").Accepted);
        Assert.Equal(8, f.Cp);
        Assert.Single(f._hand);
        Assert.Equal(discard + 1, f.Discard.Count);
    }

    [Fact]
    public void CRD_028_P_CRD_10_without_enough_CP_it_is_rejected()
    {
        var (g, _) = Ready();
        Active(g).Cp = 1;
        Rejected(g, "5,3");
        Assert.Empty(g.Trenches);
    }

    [Fact]
    public void DLV_014_P_CRD_10_the_cost_follows_the_data_and_the_shipped_cost_is_1()
    {
        var (g, _) = Ready(CardsJson.Replace("\"cpCost\":2", "\"cpCost\":4"));
        Assert.True(Play(g, "5,3").Accepted);
        Assert.Equal(6, Active(g).Cp);
        Assert.True(CardTable.LoadShipped().TryGet("digIn", out var card));
        Assert.Equal(1, card.CpCost);
    }

    [Fact]
    public void CRD_028_trenches_stay_when_the_Brigade_leaves_turns_pass_the_hex_changes_owner_and_the_Brigade_is_destroyed()
    {
        var (g, b) = Ready();
        b.Position = At(6, 3);
        Assert.True(Play(g, "6,3").Accepted);
        var moved = g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, new[] { At(5, 3) }));
        Assert.True(moved.Accepted, moved.Reason);
        for (var i = 0; i < 4; i++) Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        Assert.True(g.HasTrenches(At(6, 3)));
        // Trenches have no owner; territory is derived from locations and never touches them.
        var supply = g.Locations.Single(l => l.Id == "supply-1");
        supply.Owner = g.Factions[0].Id;
        supply.Owner = g.Factions[1].Id;
        Assert.True(g.HasTrenches(At(6, 3)));
        var standing = g.Brigades.First(x => x.Id == b.Id);
        standing.Position = At(6, 3);
        g.WipeOut(standing);                                // destroyed on the trench hex
        Assert.DoesNotContain(g.Brigades, x => x.Id == b.Id);
        Assert.Equal(new[] { At(6, 3) }, g.Trenches);
        Assert.Contains("\ntrench=6,3\n", g.CanonicalText());
    }

    [Fact]
    public void TEC_008_TEC_019_trenches_are_listed_by_column_then_row_whatever_order_they_were_dug_in()
    {
        var (g, b) = Ready();
        Assert.True(Play(g, "5,3").Accepted);
        b.Position = At(2, 4);
        Assert.True(Play(g, "2,4").Accepted);
        Assert.Equal(new[] { At(2, 4), At(5, 3) }, g.Trenches);
        Assert.Contains("\ntrench=2,4\ntrench=5,3\n", g.CanonicalText());
    }

    [Fact]
    public void DLV_013_TEC_008_replaying_the_log_of_a_game_with_a_Dig_in_play_gives_the_same_trenches_and_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        for (ulong seed = 1; seed < 50; seed++)
        {
            var g = NewGame(seed);
            if (!Active(g).Hand.Contains("digIn")) continue;
            var own = g.Brigades.First(x => x.Faction == g.ActiveFaction);
            // The start hex is the HQ, which cannot be dug (CRD-028): step off it first.
            var off = Enumerable.Range(0, 10).SelectMany(c => Enumerable.Range(0, 6).Select(r => At(c, r))).First(n => n.DistanceTo(own.Position) == 1 && g.Map!.IsPassable(n) && g.Locations.All(l => l.Position != n));
            Assert.True(g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, own.Id, new[] { off })).Accepted);
            Assert.True(Play(g, Target(off)).Accepted);
            var log = registry.ReadLog(registry.WriteLog(seed, g.Log)).Log;
            var g2 = StartedGame.Replay(seed, log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
            Assert.Equal(g.Trenches, g2.Trenches);
            Assert.Equal(g.ComputeHash(), g2.ComputeHash());
            return;
        }
        Assert.Fail("No seed dealt the Card");
    }

    [Theory]
    [InlineData("supply")]
    [InlineData("command")]
    [InlineData("major")]
    [InlineData("fob")]
    [InlineData("hq")]
    public void CRD_028_a_hex_with_an_HQ_FOB_or_ST_is_rejected_and_nothing_is_spent(string type)
    {
        var (g, b) = Ready();
        var kind = Enum.Parse<LocationType>(type, ignoreCase: true);
        foreach (var owner in new[] { null, b.Faction, g.Factions.First(x => x.Id != b.Faction).Id })
        {
            g.Locations.Single(l => l.Id == "supply-1").Owner = owner;
            g.Locations.Single(l => l.Id == "supply-1").Location = new Location("supply-1", kind, At(4, 3), null);
            b.Position = At(4, 3);
            Assert.Contains("HQ, FOB or ST", Rejected(g, "4,3"));
        }
        Assert.Empty(g.Trenches);
    }

    [Theory]
    [InlineData("river", true)]
    [InlineData("river", false)]
    [InlineData("mountain", false)]
    [InlineData("sea", false)]
    public void CRD_028_a_bridged_river_or_impassable_hex_is_rejected_and_nothing_is_spent(string terrain, bool bridged)
    {
        var map = MapJson.Replace("\"terrain\":{}", "\"terrain\":{\"" + terrain + "\":[[5,3]]}");
        var g = StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("digIn");
        f.Cp = 10;
        g.Brigades.First(x => x.Faction == f.Id).Position = At(5, 3);
        if (bridged) g.AddBridge(At(5, 3));
        Assert.Contains("passable terrain", Rejected(g, "5,3"));
        Assert.Empty(g.Trenches);
    }

    [Fact]
    public void CRD_028_FOW_021_with_no_own_Brigade_there_a_location_an_impassable_and_an_empty_hex_get_the_same_reason()
    {
        var map = MapJson.Replace("\"terrain\":{}", "\"terrain\":{\"mountain\":[[2,1]]}");
        var g = StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("digIn");
        f.Cp = 10;
        var empty = Rejected(g, "7,4");
        Assert.Contains("None of your Brigades", empty);
        foreach (var (c, r) in new[] { (4, 3), (2, 1) })   // supply-1, then the mountain: the own-Brigade check comes first
            Assert.Equal(empty.Replace(At(7, 4).ToString(), At(c, r).ToString()), Rejected(g, c + "," + r));
    }

    [Fact]
    public void CRD_028_P_CRD_08_the_shipped_deck_holds_2_copies_at_1_CP()
    {
        Assert.True(CardTable.LoadShipped().TryGet("digIn", out var card));
        Assert.Equal((1, 2), (card.CpCost, card.Copies));
    }
}
