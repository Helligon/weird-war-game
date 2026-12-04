using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// The Continuous Shelling Card, HQ part (BOM-022, BOM-024, CRD-001, CRD-010, CRD-025). The HQs are 3 apart, so each sees the other
/// and the enemy HQ is a target that bombardment leaves unchanged for now. Cost 2 SP, cooldown 1 turn.
/// </summary>
public class ContinuousShellingCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":4,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[1,0]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"continuousShelling\":{\"name\":\"Continuous Shelling\",\"pool\":\"Core\",\"cpCost\":3,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=2 cpStep=3\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    private const string Card = "continuousShelling";
    private static readonly HexCoord EnemyHqFromWest = HexCoord.FromOffset(3, 1);
    private static readonly HexCoord EnemyHqFromEast = HexCoord.FromOffset(0, 1);

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static string Own(GameState g) => "hq-" + g.ActiveFaction;
    private static string Enemy(GameState g) => g.ActiveFaction == "west" ? "east" : "west";

    /// <summary>The active Faction holds two Continuous Shellings, 10 CP and the given reserve.</summary>
    private static GameState Setup(int reserve = 10)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { Card, Card, "alpha" });
        f.Cp = 10;
        f.Reserve = reserve;
        return g;
    }

    private static CommandResult Fire(GameState g) =>
        g.ApplyCommand(new BombardCommand(g.ActiveFaction, Own(g), g.ActiveFaction == "west" ? EnemyHqFromWest : EnemyHqFromEast));

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, Card, target));

    private static void Rejected(GameState g, Func<CommandResult> act, string mentions)
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = act();
        Assert.False(r.Accepted);
        Assert.Contains(mentions, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    [Fact]
    public void BOM_022_an_HQ_on_cooldown_bombards_again_at_once_after_Continuous_Shelling()
    {
        var g = Setup();
        Assert.True(Fire(g).Accepted);
        Rejected(g, () => Fire(g), "reloading");
        Assert.True(Play(g, Own(g)).Accepted);
        Assert.True(Fire(g).Accepted);
    }

    [Fact]
    public void BOM_024_the_second_shot_costs_P_BOM_03_SP_from_the_reserve()
    {
        var g = Setup(reserve: 10);
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        Assert.Equal(8, Active(g).Reserve);                 // the Card itself costs no SP
        Assert.True(Fire(g).Accepted);
        Assert.Equal(6, Active(g).Reserve);
    }

    [Fact]
    public void BOM_024_the_second_shot_is_rejected_if_the_reserve_cannot_pay()
    {
        var g = Setup(reserve: 3);
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        Rejected(g, () => Fire(g), "BOM-024");
    }

    [Fact]
    public void BOM_022_BOM_012_the_cooldown_starts_again_after_the_second_shot()
    {
        var g = Setup();
        var turn = g.TurnNumber;
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        Assert.True(Fire(g).Accepted);
        Assert.Equal(turn + 4, Loc(g, Own(g)).BombardReadyTurn);    // 2 Factions, 1 turn skipped
        Rejected(g, () => Fire(g), "reloading");
    }

    [Fact]
    public void CRD_001_CRD_025_playing_it_spends_CP_and_discards_the_Card()
    {
        var g = Setup();
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        var f = Active(g);
        Assert.Equal(7, f.Cp);
        Assert.Equal(new[] { Card, "alpha" }, f.Hand);
        Assert.Equal(new[] { Card }, f.Discard);
    }

    [Fact]
    public void BOM_031_an_HQ_not_on_cooldown_rejects_the_Card_and_no_CP_is_spent()
    {
        var g = Setup();
        Rejected(g, () => Play(g, Own(g)), "BOM-031");
        Assert.Equal(10, Active(g).Cp);
        Assert.Equal(new[] { Card, Card, "alpha" }, Active(g).Hand);
        Assert.Empty(Active(g).Discard);
    }

    [Fact]
    public void BOM_031_a_second_Card_on_an_HQ_already_reloaded_is_rejected()
    {
        var g = Setup();
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        Rejected(g, () => Play(g, Own(g)), "BOM-031");
    }

    [Fact]
    public void BOM_031_an_HQ_whose_cooldown_has_run_out_rejects_the_Card()
    {
        var g = Setup();
        Assert.True(Fire(g).Accepted);
        Loc(g, Own(g)).BombardReadyTurn = g.TurnNumber;   // the turn on which it may fire again
        Rejected(g, () => Play(g, Own(g)), "BOM-031");
    }

    [Fact]
    public void BOM_022_CRD_010_a_target_that_is_not_the_players_own_HQ_is_rejected()
    {
        var g = Setup();
        Loc(g, "supply-1").Owner = g.ActiveFaction;
        Rejected(g, () => Play(g, "hq-" + Enemy(g)), "not owned by");
        Rejected(g, () => Play(g, "supply-1"), "not an HQ");
        Rejected(g, () => Play(g, "nowhere"), "your HQ");
        Rejected(g, () => Play(g, ""), "your HQ");
    }

    [Fact]
    public void BOM_022_TEC_008_the_play_is_logged_and_replays_to_the_same_hash()
    {
        var g = Setup();
        Assert.True(Fire(g).Accepted);
        Assert.True(Play(g, Own(g)).Accepted);
        Assert.True(Fire(g).Accepted);
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(7, g.Log)).Log;
        var replay = Setup();
        foreach (var entry in log.Entries) Assert.True(replay.ApplyCommand(entry.Command).Accepted);
        Assert.Equal(3, replay.Log.Count);
        Assert.Equal(g.ComputeHash(), replay.ComputeHash());
    }

    [Fact]
    public void CRD_011_BOM_022_the_shipped_data_has_the_Card_in_the_Core_pool_with_its_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet(Card, out var card));
        Assert.Equal(("Continuous Shelling", CardPool.Core, false), (card.Name, card.Pool, card.SingleUse));
        Assert.NotNull(card.Effect);
    }
}
