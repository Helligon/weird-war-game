using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-305: the Rousing Speech Card (CRD-001, CRD-010, CRD-025, CRD-030, MOR-016, P-CRD-07, DLV-013, DLV-014, TEC-008).</summary>
public class RousingSpeechCardTests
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
        "\"rousingSpeech\":{\"name\":\"Rousing Speech\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2\nP-CRD-07 = 12";

    private static GameState NewGame(ulong seed = 7, string p = Params)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(p), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    // The own Brigade has three 10-health Sections (maximum 30); 50% is 15.
    private static (GameState, Brigade) Ready(int? morale = null, string p = Params)
    {
        var g = NewGame(7, p);
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("rousingSpeech");
        f._hand.Add("rousingSpeech");
        f.Cp = 10;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.ChangedMorale = morale;
        return (g, b);
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "rousingSpeech", target));

    private static string Rejected(GameState g, string target)
    {
        var hash = g.ComputeHash();
        var log = g.Log.Count;
        var r = Play(g, target);
        Assert.False(r.Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(log, g.Log.Count);
        return r.Reason!;
    }

    [Fact]
    public void CRD_030_an_own_Brigade_below_100_gains_P_CRD_07_base_morale()
    {
        var (g, b) = Ready();                               // default 50
        var before = g.ComputeHash();
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(62, g.MoraleOf(b));
        Assert.NotEqual(before, g.ComputeHash());
    }

    [Fact]
    public void MOR_016_a_rise_past_100_is_capped()
    {
        var (g, b) = Ready(95);
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(100, g.MoraleOf(b));
    }

    [Fact]
    public void CRD_030_a_Brigade_at_100_is_rejected_and_nothing_is_spent()
    {
        var (g, b) = Ready(100);
        Assert.Contains("100%", Rejected(g, b.Id.ToString()));
        Assert.Equal(10, Active(g).Cp);
        Assert.Equal(2, Active(g).Hand.Count);
    }

    [Fact]
    public void CRD_030_another_Factions_Brigade_is_rejected_with_the_same_reason_as_an_unknown_id()
    {
        var (g, _) = Ready();
        var enemy = g.Brigades.First(x => x.Faction != g.ActiveFaction);
        var unknown = Rejected(g, "999");
        Assert.Equal(unknown, Rejected(g, enemy.Id.ToString()));
        enemy.ChangedMorale = 100;                          // nor does the enemy's morale change the reason
        Assert.Equal(unknown, Rejected(g, enemy.Id.ToString()));
        Assert.Equal(unknown, Rejected(g, ""));
        Assert.Equal(unknown, Rejected(g, "nowhere"));
        Assert.Equal(100, g.MoraleOf(enemy));
    }

    [Fact]
    public void CRD_001_CRD_025_CP_is_spent_and_the_Card_is_discarded_after_the_effect()
    {
        var (g, b) = Ready();
        var f = Active(g);
        var discard = f.Discard.Count;
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(8, f.Cp);
        Assert.Single(f._hand);
        Assert.Equal(discard + 1, f.Discard.Count);
    }

    [Fact]
    public void CRD_001_not_enough_CP_is_rejected_and_nothing_changes()
    {
        var (g, b) = Ready();
        Active(g).Cp = 1;
        Rejected(g, b.Id.ToString());
        Assert.Equal(50, g.MoraleOf(b));
    }

    [Fact]
    public void DLV_014_the_bonus_follows_the_data_and_a_missing_or_negative_value_is_an_error()
    {
        var (g, b) = Ready(p: Params.Replace("P-CRD-07 = 12", "P-CRD-07 = 3"));
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(53, g.MoraleOf(b));
        var e = Assert.Throws<MissingParameterException>(() => NewGame(7, Params.Replace("\nP-CRD-07 = 12", "")));
        Assert.Contains("P-CRD-07", e.Message);
        Assert.Throws<ParameterFormatException>(() => NewGame(7, Params.Replace("P-CRD-07 = 12", "P-CRD-07 = -1")));
        var shipped = ParameterTable.LoadShipped();
        Assert.True(shipped.GetInt("P-CRD-07") >= 0);
        Assert.True(shipped.IsPlaceholder("P-CRD-07"));
    }

    [Fact]
    public void DLV_013_TEC_008_replaying_the_log_of_a_game_with_a_Rousing_Speech_play_gives_the_same_hash()
    {
        // Seeds are tried until the first player's dealt hand holds the Card, so that nothing but CP is set outside the log.
        var registry = CommandRegistry.CreateDefault();
        for (ulong seed = 1; seed < 50; seed++)
        {
            var g = NewGame(seed);
            if (!Active(g).Hand.Contains("rousingSpeech")) continue;
            var own = g.Brigades.First(x => x.Faction == g.ActiveFaction);
            Active(g).Cp = 10;
            var start = g.Log.Count;
            Assert.True(Play(g, own.Id.ToString()).Accepted);
            var log = registry.ReadLog(registry.WriteLog(seed, g.Log)).Log;
            var g2 = NewGame(seed);
            Active(g2).Cp = 10;
            foreach (var e in log.Entries.Skip(start)) Assert.True(g2.ApplyCommand(e.Command).Accepted);
            Assert.Equal(g.ComputeHash(), g2.ComputeHash());
            return;
        }
        Assert.Fail("No seed dealt the Card");
    }

    [Fact]
    public void P_CRD_07_P_CRD_08_the_shipped_bonus_is_a_placeholder_20_and_the_deck_holds_2_copies_at_1_CP()
    {
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(20, shipped.GetInt("P-CRD-07"));
        Assert.True(shipped.IsPlaceholder("P-CRD-07"));
        Assert.True(CardTable.LoadShipped().TryGet("rousingSpeech", out var card));
        Assert.Equal((1, 2), (card.CpCost, card.Copies));
    }
}
