using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// The Hasty Repairs and Fortified Position Cards (MAP-040, CRD-001, CRD-010, CRD-025). Nothing damages a base yet, so tests set base
/// health directly in the state (the Story's interim). HQ maximum 40, FOB maximum 20 unless a test changes P-MAP-09.
/// </summary>
public class RepairCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":4,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"fob-east\",\"type\":\"supply\",\"at\":[8,2]}," +
        "{\"id\":\"fob-west\",\"type\":\"supply\",\"at\":[1,1]}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[5,1]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,3]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[7,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"hastyRepairs\":{\"name\":\"Hasty Repairs\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":1,\"repairShare\":0.25}," +
        "\"fortifiedPosition\":{\"name\":\"Fortified Position\",\"pool\":\"Core\",\"cpCost\":3,\"copies\":1,\"repairShare\":0.5}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=2 cpStep=3\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    private static GameState NewGame(string parameters = Params, string cards = CardsJson)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters), CardTable.Parse(cards));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static string Other(string f) => f == "east" ? "west" : "east";

    /// <summary>The active Faction holds both repair Cards and 10 CP; its HQ and its FOB are its own, at the given health.</summary>
    private static (GameState G, FactionState F, LocationState Hq, LocationState Fob) Setup(int hqHealth, int fobHealth, string parameters = Params)
    {
        var g = NewGame(parameters);
        var f = Active(g);
        var hq = Loc(g, "hq-" + f.Id);
        var fob = Loc(g, "fob-" + f.Id);
        // An FOB is an ST upgraded by its owner (MAP-009), so each Faction upgrades its own.
        foreach (var id in new[] { f.Id, Other(f.Id) })
        {
            var x = g.Factions.Single(y => y.Id == id);
            Loc(g, "fob-" + id).Owner = id;
            x.Reserve = 50; x.Cp = 20;
            var active = g.ActiveFaction;
            g.ActiveFaction = id;
            Assert.True(g.ApplyCommand(new UpgradeFobCommand(id, "fob-" + id)).Accepted);
            g.ActiveFaction = active;
        }
        Assert.Equal(LocationType.Fob, fob.Type);
        hq.Health = hqHealth; fob.Health = fobHealth;
        f._hand.Clear();
        f._hand.AddRange(new[] { "hastyRepairs", "fortifiedPosition", "alpha" });
        f.Cp = 10;
        return (g, f, hq, fob);
    }

    private static CommandResult Play(GameState g, string card, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, card, target));

    private static void Rejected(GameState g, string card, string target, string? mentions = null)
    {
        var before = g.ComputeHash();
        var r = Play(g, card, target);
        Assert.False(r.Accepted);
        if (mentions != null) Assert.Contains(mentions, r.Reason);
        Assert.Equal(before, g.ComputeHash());
    }

    [Fact]
    public void MAP_040_Hasty_Repairs_restores_25_percent_of_maximum_health_to_an_owned_HQ()
    {
        var (g, f, hq, _) = Setup(10, 20);
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(20, hq.Health);
    }

    [Fact]
    public void MAP_040_Fortified_Position_restores_50_percent_of_maximum_health_to_an_owned_HQ()
    {
        var (g, f, hq, _) = Setup(10, 20);
        Assert.True(Play(g, "fortifiedPosition", hq.Id).Accepted);
        Assert.Equal(30, hq.Health);
    }

    [Fact]
    public void MAP_040_both_Cards_work_on_an_owned_FOB_with_the_FOBs_own_maximum()
    {
        var (g, f, _, fob) = Setup(40, 4);                  // maximum 20: 25% = 5, 50% = 10
        Assert.True(Play(g, "hastyRepairs", fob.Id).Accepted);
        Assert.Equal(9, fob.Health);
        Assert.True(Play(g, "fortifiedPosition", fob.Id).Accepted);
        Assert.Equal(19, fob.Health);
    }

    [Fact]
    public void MAP_040_DEC_134_the_share_is_of_maximum_health_not_of_current_health()
    {
        var (g, f, hq, _) = Setup(20, 20);                  // 25% of current 20 would be 5; of maximum 40 it is 10
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(30, hq.Health);
    }

    [Fact]
    public void MAP_040_health_is_capped_at_the_maximum_and_never_goes_above()
    {
        var (g, f, hq, fob) = Setup(30, 20);                // 30 + 10 = 40 exactly
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(40, hq.Health);
        f._hand.Add("hastyRepairs");
        hq.Health = 38;                                     // less missing (2) than the share (10)
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(40, hq.Health);
        hq.Health = 1;
        Assert.True(Play(g, "fortifiedPosition", hq.Id).Accepted);
        Assert.Equal(21, hq.Health);
    }

    [Fact]
    public void MAP_040_interim_a_share_that_is_not_whole_is_rounded_up()
    {
        var (g, f, hq, _) = Setup(10, 20, Params.Replace("P-MAP-09 = hq=40 fob=20", "P-MAP-09 = hq=30 fob=20"));   // 25% of 30 = 7.5
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(18, hq.Health);
    }

    [Fact]
    public void MAP_040_interim_a_share_below_1_point_rounds_up_to_1()
    {
        var (g, f, _, fob) = Setup(40, 1, Params.Replace("P-MAP-09 = hq=40 fob=20", "P-MAP-09 = hq=40 fob=3"));   // 25% of 3 = 0.75
        Assert.True(Play(g, "hastyRepairs", fob.Id).Accepted);
        Assert.Equal(2, fob.Health);
    }

    [Fact]
    public void MAP_040_DEC_134_a_base_at_full_health_rejects_either_Card_and_no_CP_is_spent_and_the_Card_stays_in_hand()
    {
        var (g, f, hq, fob) = Setup(40, 20);
        foreach (var card in new[] { "hastyRepairs", "fortifiedPosition" })
            foreach (var target in new[] { hq.Id, fob.Id })
            {
                Rejected(g, card, target, "full health");
                Assert.Equal(10, f.Cp);
                Assert.Contains(card, f.Hand);
                Assert.DoesNotContain(card, f.Discard);
            }
    }

    [Fact]
    public void CRD_001_a_Faction_with_less_CP_than_the_Card_costs_cannot_play_it_and_nothing_changes()
    {
        var (g, f, hq, _) = Setup(10, 20);
        f.Cp = 1;                                           // Hasty Repairs costs 2
        Rejected(g, "hastyRepairs", hq.Id, "costs 2");
        Assert.Equal(10, hq.Health);
        Assert.Equal(1, f.Cp);
        f.Cp = 2;                                           // Fortified Position costs 3
        Rejected(g, "fortifiedPosition", hq.Id, "costs 3");
        Assert.Equal(10, hq.Health);
    }

    [Fact]
    public void CRD_001_playing_a_repair_Card_deducts_its_CP_cost()
    {
        var (g, f, hq, _) = Setup(10, 20);
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(8, f.Cp);
        Assert.True(Play(g, "fortifiedPosition", hq.Id).Accepted);
        Assert.Equal(5, f.Cp);
    }

    [Fact]
    public void CRD_010_MAP_040_interim_an_enemy_base_is_rejected_with_no_change()
    {
        var (g, f, _, _) = Setup(10, 5);
        var enemy = Other(f.Id);
        Loc(g, "hq-" + enemy).Health = 10;
        Loc(g, "fob-" + enemy).Health = 5;
        Rejected(g, "hastyRepairs", "hq-" + enemy, "not owned by " + f.Id);
        Rejected(g, "fortifiedPosition", "fob-" + enemy, "not owned by " + f.Id);
        Assert.Equal(10, Loc(g, "hq-" + enemy).Health);
        Assert.Equal(10, f.Cp);
    }

    [Fact]
    public void CRD_010_MAP_040_a_neutral_base_a_location_with_no_health_and_no_location_are_rejected_with_no_change()
    {
        var (g, f, _, _) = Setup(10, 5);
        Loc(g, "fob-" + Other(f.Id)).Owner = null;                      // a neutral FOB (one left by a Faction that lost it)
        Rejected(g, "hastyRepairs", "fob-" + Other(f.Id), "not owned by " + f.Id);
        foreach (var id in new[] { "supply-1", "command-1", "major-1" })
        {
            Loc(g, id).Owner = f.Id;                                    // owned, but an ST has no health (MAP-032)
            Rejected(g, "fortifiedPosition", id, "no health");
        }
        Rejected(g, "hastyRepairs", "nowhere", "needs the id");
        Rejected(g, "hastyRepairs", "", "needs the id");
        Assert.Equal(10, f.Cp);
    }

    [Fact]
    public void CRD_010_a_Card_not_in_hand_cannot_be_played()
    {
        var (g, f, hq, _) = Setup(10, 20);
        f._hand.Remove("hastyRepairs");
        Rejected(g, "hastyRepairs", hq.Id, "no hastyRepairs Card in hand");
        Assert.Equal(10, hq.Health);
    }

    [Fact]
    public void CRD_025_the_played_Card_leaves_the_hand_and_goes_to_the_discard_pile_after_the_health_is_restored()
    {
        var (g, f, hq, _) = Setup(10, 20);
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.Equal(20, hq.Health);
        Assert.DoesNotContain("hastyRepairs", f.Hand);
        Assert.Equal(new[] { "hastyRepairs" }, f.Discard);
        Assert.Contains("fortifiedPosition", f.Hand);
    }

    [Fact]
    public void TEC_018_TEC_019_the_share_is_a_fraction_in_the_Card_data_and_enters_the_hash_as_an_exact_decimal()
    {
        var cards = CardTable.Parse(CardsJson);
        Assert.True(cards.TryGet("hastyRepairs", out var hasty));
        Assert.True(cards.TryGet("fortifiedPosition", out var fortified));
        Assert.Equal(0.25m, hasty.RepairShare);
        Assert.Equal(0.5m, fortified.RepairShare);
        Assert.Contains("repair=0.25", cards.CanonicalText());
        Assert.Contains("repair=0.5", cards.CanonicalText());
        Assert.DoesNotContain("repair", CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}}}").CanonicalText());
        Assert.NotEqual(NewGame().ComputeHash(), NewGame(cards: CardsJson.Replace("0.25", "0.3")).ComputeHash());
    }

    [Theory]
    [InlineData("0", "above 0")]
    [InlineData("1.5", "at most 1")]
    [InlineData("-0.5", "above 0")]
    [InlineData("\"a quarter\"", "a number")]
    public void TEC_018_a_bad_repair_share_fails_on_load(string value, string mentions)
    {
        var e = Assert.Throws<CardFormatException>(() => CardTable.Parse(
            "{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"repairShare\":" + value + "}}}"));
        Assert.Contains("repairShare", e.Message);
        Assert.Contains(mentions, e.Message);
    }

    [Theory]
    [InlineData("hastyRepairs", "", "needs a")]
    [InlineData("fortifiedPosition", "", "needs a")]
    [InlineData("x", ",\"repairShare\":0.25", "only for the repair Cards")]
    [InlineData("hastyRepairs", ",\"repairShare\":1e-30", "above 0")]
    public void MAP_040_TEC_018_exactly_the_repair_Cards_need_a_share_above_0_checked_after_the_decimal_conversion(string id, string share, string mentions)
    {
        var e = Assert.Throws<CardFormatException>(() => CardTable.Parse(
            "{\"version\":1,\"cards\":{\"" + id + "\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1" + share + "}}}"));
        Assert.Contains("repairShare", e.Message);
        Assert.Contains(mentions, e.Message);
    }

    [Fact]
    public void CRD_011_MAP_040_the_shipped_data_has_both_Cards_in_the_Core_pool_with_the_decided_shares_and_effects()
    {
        var cards = CardTable.LoadShipped();
        Assert.True(cards.TryGet("hastyRepairs", out var hasty));
        Assert.True(cards.TryGet("fortifiedPosition", out var fortified));
        Assert.Equal((CardPool.Core, 0.25m, 0.5m), (hasty.Pool, hasty.RepairShare, fortified.RepairShare));
        Assert.NotNull(hasty.Effect);
        Assert.NotNull(fortified.Effect);
    }

    [Fact]
    public void DLV_013_TEC_008_replaying_the_command_log_of_a_game_with_a_repair_play_gives_the_same_hash()
    {
        // Health is set directly (nothing damages a base yet), so the replay game gets the same set-up before the logged commands run.
        static (GameState G, FactionState F, LocationState Hq, LocationState Fob) Start() => Setup(10, 4);
        var (g, f, hq, fob) = Start();
        var setupCommands = g.Log.Count;                               // the FOB upgrades made by Setup are in the log too; Start() makes them again
        Assert.True(Play(g, "hastyRepairs", hq.Id).Accepted);
        Assert.True(Play(g, "fortifiedPosition", fob.Id).Accepted);
        Assert.False(Play(g, "hastyRepairs", fob.Id).Accepted);       // not in hand any more: not logged
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(7, g.Log)).Log;
        var (g2, _, _, _) = Start();
        foreach (var entry in log.Entries.Skip(setupCommands)) Assert.True(g2.ApplyCommand(entry.Command).Accepted);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
        Assert.Equal((20, 14), (Loc(g2, hq.Id).Health, Loc(g2, fob.Id).Health));
    }
}
