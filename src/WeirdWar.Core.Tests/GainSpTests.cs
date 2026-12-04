using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class GainSpTests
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
        "\"gainSp\":{\"name\":\"Gain SP\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private static string Params(int sp = 10)
        => "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
           "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
           "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = " + sp;

    private static GameState NewGame(int sp = 10)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params(sp)), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    private static (GameState g, FactionState f) Setup(int sp = 10, int cp = 5)
    {
        var g = NewGame(sp);
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { "gainSp", "alpha" });
        f.Cp = cp;
        return (g, f);
    }

    private static CommandResult Play(GameState g) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "gainSp", ""));

    [Fact]
    public void RES_007_P_RES_07_playing_pays_the_cp_and_raises_the_reserve_by_10()
    {
        var (g, f) = Setup();
        var (sp, brigadeSp) = (f.Reserve, g.Brigades.Where(b => b.Faction == f.Id).Sum(b => b.SP));
        Assert.True(Play(g).Accepted);
        Assert.Equal(sp + 10, f.Reserve);
        Assert.Equal(3, f.Cp);
        Assert.Equal(brigadeSp, g.Brigades.Where(b => b.Faction == f.Id).Sum(b => b.SP));
    }

    [Fact]
    public void RES_007_P_RES_07_with_the_data_changed_to_15_the_reserve_rises_by_15()
    {
        var (g, f) = Setup(15);
        var sp = f.Reserve;
        Assert.True(Play(g).Accepted);
        Assert.Equal(sp + 15, f.Reserve);
    }

    [Fact]
    public void RES_007_the_sp_goes_into_the_reserve_not_to_a_brigade()
    {
        var (g, f) = Setup();
        var before = g.Brigades.Select(b => b.SP).ToList();
        Play(g);
        Assert.Equal(before, g.Brigades.Select(b => b.SP).ToList());
    }

    [Fact]
    public void RES_008_no_accepted_command_leaves_cp_higher_because_sp_was_spent()
    {
        var (g, f) = Setup();
        var brigade = g.Brigades.First(b => b.Faction == f.Id);
        var (cp, sp) = (f.Cp, f.Reserve);
        Assert.True(g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "gainSp", "")).Accepted);
        Assert.True(f.Cp <= cp);
        Assert.True(f.Reserve > sp);
        // spending SP (resupply from the reserve) leaves CP as it was
        cp = f.Cp; sp = f.Reserve;
        var r = g.ApplyCommand(new DistributeSpCommand(g.ActiveFaction, brigade.Id, 1));
        Assert.True(r.Accepted);
        Assert.True(f.Reserve < sp);
        Assert.True(f.Cp <= cp);
    }

    [Fact]
    public void RES_007_CRD_001_not_enough_cp_is_rejected_and_the_reserve_is_unchanged()
    {
        var (g, f) = Setup(10, 1);
        var (hash, logged, sp) = (g.ComputeHash(), g.Log.Count, f.Reserve);
        var r = Play(g);
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(logged, g.Log.Count);
        Assert.Equal(sp, f.Reserve);
    }

    [Fact]
    public void RES_007_P_RES_07_a_missing_parameter_fails_at_game_start()
    {
        var text = Params().Replace("\nP-RES-07 = 10", "");
        Assert.Throws<MissingParameterException>(() => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(text), CardTable.Parse(CardsJson)));
    }

    [Fact]
    public void RES_007_P_RES_07_the_shipped_data_has_the_card_and_the_parameter_as_a_placeholder()
    {
        Assert.True(CardTable.LoadShipped().TryGet("gainSp", out var card));
        Assert.NotNull(card.Effect);
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(10, shipped.GetInt("P-RES-07"));
        Assert.True(shipped.IsPlaceholder("P-RES-07"));
    }

    [Fact]
    public void RES_007_P_RES_07_a_game_with_the_shipped_data_plays_the_card()
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(typeof(ParameterTable).Assembly.Location)!, "Data", "parameters.txt")).Replace("P-CRD-01 = 5", "P-CRD-01 = 1")), CardTable.LoadShipped());
        var f = Active(g);
        f._hand.Clear(); f._hand.Add("gainSp");
        f.Cp = 9;
        var sp = f.Reserve;
        Assert.True(Play(g).Accepted);
        Assert.Equal(sp + 10, f.Reserve);
    }

    [Fact]
    public void RES_007_TEC_008_replay_from_the_command_log_of_a_game_with_a_gain_sp_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        // Find a seed where the deal and draws put Gain SP in the first Faction's hand by its second turn, so the play needs no state changes outside commands.
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params()), CardTable.Parse(CardsJson));
            g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            if (Active(g).Hand.Contains("gainSp") && Active(g).Cp >= 2) break;
        }
        var f = Active(g);
        Assert.Contains("gainSp", f.Hand);
        Assert.True(Play(g).Accepted);
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params()), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }
}
