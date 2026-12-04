using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ResupplyCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"resupply\":{\"name\":\"Resupply\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    // The Brigade is 3 hexes from its own HQ, so the ordinary command cannot reach it. It has `room` SP of room.
    private static (GameState g, FactionState f, Brigade b) Setup(int room = 20, int reserve = 50, int cp = 5)
    {
        var g = NewGame();
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { "resupply", "alpha" });
        f.Cp = cp;
        f.Reserve = reserve;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.Position = new HexCoord(5, 3);
        b.SP = g.Supply!.CapacityOf(b) - room;
        return (g, f, b);
    }

    private static CommandResult Play(GameState g, Brigade b, int amount)
        => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "resupply", b.Id + " " + amount));

    [Theory]
    [InlineData(5, 20, 50, 5)]   // the amount asked is the smallest
    [InlineData(30, 8, 50, 8)]   // the room is the smallest
    [InlineData(30, 20, 6, 6)]   // the reserve is the smallest
    public void CRD_021_SUP_028_the_card_moves_the_smallest_of_the_amount_the_room_and_the_reserve(int amount, int room, int reserve, int moved)
    {
        var (g, f, b) = Setup(room, reserve);
        var sp = b.SP;
        Assert.True(Play(g, b, amount).Accepted);
        Assert.Equal(sp + moved, b.SP);
        Assert.Equal(reserve - moved, f.Reserve);
        Assert.Equal(4, f.Cp);
    }

    [Fact]
    public void CRD_021_a_brigade_not_near_any_resupply_point_is_resupplied_while_the_command_is_rejected()
    {
        var (g, f, b) = Setup();
        var hash = g.ComputeHash();
        Assert.False(g.ApplyCommand(new DistributeSpCommand(f.Id, b.Id, 5)).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.True(Play(g, b, 5).Accepted);
    }

    [Fact]
    public void CRD_021_an_enemy_brigade_on_or_next_to_the_brigade_or_the_hq_does_not_block_the_card()
    {
        var (g, f, b) = Setup();
        var enemy = g.Brigades.First(x => x.Faction != f.Id);
        enemy.Position = b.Position.Neighbours().First();
        Assert.True(Play(g, b, 5).Accepted);
        var (g2, f2, b2) = Setup();
        b2.Position = g2.Locations.Single(l => l.Id == "hq-" + f2.Id).Position;
        g2.Brigades.First(x => x.Faction != f2.Id).Position = b2.Position;
        Assert.False(g2.ApplyCommand(new DistributeSpCommand(f2.Id, b2.Id, 5)).Accepted);
        Assert.True(Play(g2, b2, 5).Accepted);
    }

    [Theory]
    [InlineData(0, 50)]   // a full Brigade
    [InlineData(20, 0)]   // an empty reserve
    public void SUP_028_a_play_that_would_move_nothing_is_rejected_and_the_state_is_unchanged(int room, int reserve)
    {
        var (g, f, b) = Setup(room, reserve);
        var (hash, logged) = (g.ComputeHash(), g.Log.Count);
        var r = Play(g, b, 5);
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(logged, g.Log.Count);
        Assert.Contains("resupply", f.Hand);
    }

    [Fact]
    public void CRD_001_CRD_021_not_enough_cp_is_rejected_and_the_brigade_is_unchanged()
    {
        var (g, f, b) = Setup(cp: 0);
        var (hash, sp) = (g.ComputeHash(), b.SP);
        Assert.False(Play(g, b, 5).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(sp, b.SP);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("{0} 0")]   // {0} is the active Faction's own Brigade, so only the amount check can reject these
    [InlineData("{0} -3")]
    [InlineData("99 5")]
    public void CRD_021_a_bad_target_is_rejected_and_the_state_is_unchanged(string target)
    {
        var (g, f, b) = Setup();
        target = target.Replace("{0}", b.Id.ToString());
        var hash = g.ComputeHash();
        Assert.False(g.ApplyCommand(new PlayCardCommand(f.Id, "resupply", target)).Accepted);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void CRD_021_the_card_cannot_resupply_an_enemy_brigade()
    {
        var (g, f, _) = Setup();
        var enemy = g.Brigades.First(x => x.Faction != f.Id);
        enemy.SP = 0;
        var hash = g.ComputeHash();
        Assert.False(g.ApplyCommand(new PlayCardCommand(f.Id, "resupply", enemy.Id + " 5")).Accepted);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void CRD_021_P_CRD_08_the_shipped_data_has_the_card_with_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("resupply", out var card));
        Assert.NotNull(card.Effect);
    }

    [Fact]
    public void CRD_021_TEC_008_replay_from_the_command_log_of_a_game_with_a_resupply_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewGame(seed);
            g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            if (Active(g).Hand.Contains("resupply") && Active(g).Cp >= 1) break;
        }
        var f = Active(g);
        Assert.Contains("resupply", f.Hand);
        // The play needs room in the Brigade and SP in the reserve, which the game has by then without any change outside commands.
        var b = g.Brigades.First(x => x.Faction == f.Id);
        Assert.True(g.Supply!.CapacityOf(b) > b.SP);
        Assert.True(f.Reserve > 0);
        Assert.True(g.ApplyCommand(new PlayCardCommand(f.Id, "resupply", b.Id + " 5")).Accepted);
        Assert.Contains(g.Log.Entries, e => e.Command is PlayCardCommand);
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }
}
