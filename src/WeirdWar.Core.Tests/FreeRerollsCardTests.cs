using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-272: the Free re-rolls Card (BRG-024, BRG-003, BRG-037, CRD-001, CRD-025, DLV-013, DLV-014, TEC-008).</summary>
public class FreeRerollsCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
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
        "\"freeRerolls\":{\"name\":\"Free re-rolls\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2";

    private static GameState NewGame(ulong seed = 7, string? p = null)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(p ?? Params), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static string Hq(GameState g) => "hq-" + g.ActiveFaction;

    private static GameState Ready(int cp = 10, int copies = 1, string? p = null)
    {
        var g = NewGame(7, p);
        var f = Active(g);
        f._hand.Clear();
        for (var i = 0; i < copies; i++) f._hand.Add("freeRerolls");
        f.Cp = cp;
        f.Reserve = 100;
        return g;
    }

    private static void Ok(GameState g, ICommand c) { var r = g.ApplyCommand(c); Assert.True(r.Accepted, r.Reason); }
    private static void Play(GameState g) => Ok(g, new PlayCardCommand(g.ActiveFaction, "freeRerolls"));
    private static void Roll(GameState g) => Ok(g, new RollBrigadeCommand(g.ActiveFaction, Hq(g), 3));
    private static void Reroll(GameState g) => Ok(g, new RerollBrigadeCommand(g.ActiveFaction));

    [Fact]
    public void BRG_024_the_card_gives_P_BRG_08_free_rerolls_that_cost_no_cp_and_then_re_rolls_cost_cp()
    {
        var g = Ready(cp: 10);
        Play(g);                       // 2 CP
        Roll(g);
        var f = Active(g);
        Assert.Equal(2, f.FreeRerolls);
        Assert.Equal(8, f.Cp);
        Reroll(g); Reroll(g);
        Assert.Equal(8, f.Cp);         // two free re-rolls, no CP
        Assert.Equal(0, f.FreeRerolls);
        Reroll(g);                     // BRG-003: the third re-roll made costs base + 2 * step = 3
        Assert.Equal(5, f.Cp);
    }

    [Fact]
    public void BRG_024_a_free_reroll_is_allowed_with_no_cp_and_a_paid_one_is_then_refused()
    {
        var g = Ready(cp: 2);
        Play(g);                       // CP now 0
        Roll(g);
        Reroll(g); Reroll(g);
        var r = g.ApplyCommand(new RerollBrigadeCommand(g.ActiveFaction));
        Assert.False(r.Accepted);
        Assert.Contains("BRG-003", r.Reason);
    }

    [Fact]
    public void BRG_024_BRG_003_a_free_reroll_still_counts_so_the_next_paid_cost_rises()
    {
        var g = Ready(cp: 10);
        Play(g);
        Roll(g);
        Reroll(g); Reroll(g);
        Assert.Equal(2, Active(g).PendingRoll!.RerollCount);
        var cp = Active(g).Cp;
        Reroll(g);
        Assert.Equal(cp - 3, Active(g).Cp);
    }

    [Fact]
    public void BRG_024_free_rerolls_left_at_confirm_are_lost_and_do_not_carry_to_the_next_forming()
    {
        var g = Ready(cp: 10);
        Play(g);
        Roll(g);
        Reroll(g);                     // one free left
        Ok(g, new ConfirmBrigadeCommand(g.ActiveFaction));
        Assert.Equal(0, Active(g).FreeRerolls);
        Roll(g);
        var cp = Active(g).Cp;
        Reroll(g);
        Assert.Equal(cp - 1, Active(g).Cp);   // paid at the base cost
    }

    [Fact]
    public void BRG_024_the_card_can_be_played_before_a_roll_and_the_free_rerolls_wait_for_it()
    {
        var g = Ready();
        Play(g);
        Assert.Equal(2, Active(g).FreeRerolls);
        Roll(g);
        Assert.Equal(2, Active(g).FreeRerolls);
    }

    [Fact]
    public void CRD_001_CRD_025_the_play_spends_the_cp_and_discards_the_card()
    {
        var g = Ready(cp: 10);
        Play(g);
        Assert.Equal(8, Active(g).Cp);
        Assert.DoesNotContain("freeRerolls", Active(g)._hand);
        Assert.Contains("freeRerolls", Active(g)._discard);
        var poor = Ready(cp: 1);
        var r = poor.ApplyCommand(new PlayCardCommand(poor.ActiveFaction, "freeRerolls"));
        Assert.False(r.Accepted);
        Assert.Equal(0, Active(poor).FreeRerolls);
    }

    [Fact]
    public void BRG_024_only_the_faction_that_played_the_card_gets_free_rerolls()
    {
        var g = Ready();
        Play(g);
        Assert.Equal(0, g.Factions.Single(f => f.Id != g.ActiveFaction).FreeRerolls);
        Assert.Equal(2, Active(g).FreeRerolls);
    }

    [Fact]
    public void DLV_014_BRG_024_P_BRG_08_in_data_sets_the_number_and_a_missing_value_fails_at_game_start()
    {
        var g = Ready(p: Params.Replace("P-BRG-08 = 2", "P-BRG-08 = 3"));
        Play(g);
        Assert.Equal(3, Active(g).FreeRerolls);
        var e = Assert.Throws<MissingParameterException>(() => NewGame(7, Params.Replace("\nP-BRG-08 = 2", "")));
        Assert.Contains("P-BRG-08", e.Message);
        Assert.Throws<ParameterFormatException>(() => NewGame(7, Params.Replace("P-BRG-08 = 2", "P-BRG-08 = -1")));
    }

    [Fact]
    public void DLV_014_the_shipped_data_has_the_card_and_a_placeholder_P_BRG_08()
    {
        Assert.True(CardTable.LoadShipped().TryGet("freeRerolls", out var card));
        Assert.NotNull(card.Effect);
        Assert.True(card.CpCost >= 1 && card.Copies >= 1);
        var shipped = ParameterTable.LoadShipped();
        Assert.True(shipped.GetInt("P-BRG-08") >= 0);
        Assert.True(shipped.IsPlaceholder("P-BRG-08"));
    }

    [Fact]
    public void TEC_008_free_rerolls_are_in_the_hash_and_the_same_commands_replay_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewGame(seed);
            if (Active(g).Hand.Contains("freeRerolls") && Active(g).Cp >= 2) break;
        }
        Assert.Contains("freeRerolls", Active(g).Hand);
        var none = g.ComputeHash();
        Play(g);
        Assert.Contains("freererolls=" + g.ActiveFaction + " 2", g.CanonicalText());
        Roll(g);
        var two = g.ComputeHash();
        Reroll(g);
        Assert.Contains("freererolls=" + g.ActiveFaction + " 1", g.CanonicalText());
        Assert.NotEqual(two, g.ComputeHash());
        Assert.NotEqual(none, two);
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(1, replayed.Factions.Single(f => f.Id == g.ActiveFaction).FreeRerolls);
    }
}
