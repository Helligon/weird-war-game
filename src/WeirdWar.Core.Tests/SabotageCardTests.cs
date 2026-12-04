using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class SabotageCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"st-west\",\"type\":\"supply\",\"at\":[10,6]},{\"id\":\"st-east\",\"type\":\"supply\",\"at\":[1,1]}," +
        "{\"id\":\"far-west\",\"type\":\"command\",\"at\":[11,0]},{\"id\":\"far-east\",\"type\":\"command\",\"at\":[0,7]}," +
        "{\"id\":\"st-mid\",\"type\":\"supply\",\"at\":[5,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"sabotage\":{\"name\":\"Sabotage\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    // STs start neutral (MAP-021), so each Faction's two STs are handed to it directly here; the replay test below earns them by capture.
    // Each Faction sees the other's "st-" ST from its own HQ, and does not see the other's "far-" ST.
    private static string Enemy(GameState g) => g.ActiveFaction == "east" ? "west" : "east";

    private static (GameState g, FactionState f, string enemy) Setup(int cp = 5)
    {
        var g = NewGame();
        foreach (var l in g.Locations.Where(l => l.Type != LocationType.Hq && l.Id != "st-mid")) l.Owner = l.Id.EndsWith("west") ? "west" : "east";
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { "sabotage", "alpha" });
        f.Cp = cp;
        return (g, f, Enemy(g));
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "sabotage", target));

    private static IncomeAmount Pays(GameState g, string faction) => g.IncomeRules!.Calculate(g, faction);

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    [Fact]
    public void CRD_024_a_visible_enemy_ST_pays_its_owner_no_income_until_the_owners_next_Income_phase()
    {
        var (g, f, enemy) = Setup();
        Assert.Equal(new IncomeAmount(5 + 3, 2 + 3), Pays(g, enemy));
        Assert.True(Play(g, "st-" + enemy).Accepted);
        Assert.True(g.Locations.Single(l => l.Id == "st-" + enemy).IncomePaused);
        Assert.Equal(new IncomeAmount(5, 2 + 3), Pays(g, enemy));
        Assert.Equal(4, f.Cp);
        Assert.Contains("sabotage", f.Discard);
        // The owner's Income phase runs when its turn begins and pays without the ST.
        var owner = g.Factions.Single(x => x.Id == enemy);
        var (sp, cp) = (owner.Reserve, owner.Cp);
        EndTurn(g);
        Assert.Equal(enemy, g.ActiveFaction);
        Assert.Equal(sp + 5, owner.Reserve);
        Assert.Equal(cp + 2 + 3, owner.Cp);
    }

    [Fact]
    public void CRD_024_once_that_Income_phase_has_passed_the_marker_is_cleared_and_the_location_pays_again()
    {
        var (g, _, enemy) = Setup();
        Assert.True(Play(g, "st-" + enemy).Accepted);
        EndTurn(g);
        Assert.False(g.Locations.Single(l => l.Id == "st-" + enemy).IncomePaused);
        Assert.Equal(new IncomeAmount(5 + 3, 2 + 3), Pays(g, enemy));
        // A full round later it still pays: nothing sets the marker again.
        EndTurn(g);
        EndTurn(g);
        Assert.Equal(enemy, g.ActiveFaction);
        Assert.False(g.Locations.Single(l => l.Id == "st-" + enemy).IncomePaused);
        Assert.DoesNotContain(" paused", g.CanonicalText());
    }

    [Fact]
    public void CRD_024_an_enemy_FOB_can_be_sabotaged_and_pays_nothing_until_the_owners_next_Income_phase()
    {
        var (g, _, enemy) = Setup();
        var st = g.Locations.Single(l => l.Id == "st-" + enemy);
        st.Upgraded = true;
        Assert.Equal(LocationType.Fob, st.Type);
        Assert.Equal(new IncomeAmount(5 + 1, 2 + 3), Pays(g, enemy));
        Assert.True(Play(g, st.Id).Accepted);
        Assert.Equal(new IncomeAmount(5, 2 + 3), Pays(g, enemy));
        EndTurn(g);
        Assert.False(st.IncomePaused);
        Assert.Equal(new IncomeAmount(5 + 1, 2 + 3), Pays(g, enemy));
    }

    [Fact]
    public void CRD_024_FOW_003_an_enemy_location_the_player_cannot_see_is_rejected()
    {
        var (g, f, enemy) = Setup();
        var far = g.Locations.Single(l => l.Id == "far-" + enemy);
        Assert.DoesNotContain(far.Position, g.FogOfWar!.VisibleHexes(g, f.Id));
        var hash = g.ComputeHash();
        var result = Play(g, far.Id);
        Assert.False(result.Accepted);
        Assert.Contains("FOW-003", result.Reason);
        Assert.Equal(hash, g.ComputeHash());
        Assert.False(far.IncomePaused);
        Assert.Equal(5, f.Cp);
    }

    [Fact]
    public void TRN_016_a_sabotaged_location_leaves_the_owners_other_locations_and_HQ_paying()
    {
        var (g, _, enemy) = Setup();
        Assert.True(Play(g, "st-" + enemy).Accepted);
        Assert.False(g.Locations.Single(l => l.Id == "far-" + enemy).IncomePaused);
        Assert.False(g.Locations.Single(l => l.Id == "hq-" + enemy).IncomePaused);
        // The HQ's base (5 SP, 2 CP) and the other ST's bonus (3 CP) are still paid.
        Assert.Equal(new IncomeAmount(5, 2 + 3), Pays(g, enemy));
    }

    [Theory]
    [InlineData("own")]
    [InlineData("neutral")]
    [InlineData("hq")]
    [InlineData("missing")]
    [InlineData("")]
    public void CRD_024_a_location_the_player_owns_or_nobody_owns_or_an_HQ_or_no_location_is_rejected(string kind)
    {
        var (g, f, enemy) = Setup();
        var target = kind switch { "own" => "st-" + f.Id, "neutral" => "st-mid", "hq" => "hq-" + enemy, "missing" => "st-nowhere", _ => "" };
        if (kind == "hq")
        {
            // The enemy HQ must be in sight, or FOW-003 would reject it first and the HQ check would never run.
            var hq = g.Locations.Single(l => l.Id == target).Position;
            g.Brigades.First(b => b.Faction == f.Id).Position = hq.Neighbours().First(g.Map!.Contains);
            Assert.Contains(hq, g.FogOfWar!.VisibleHexes(g, f.Id));
        }
        var hash = g.ComputeHash();
        var result = Play(g, target);
        Assert.False(result.Accepted);
        if (kind == "hq") Assert.Contains("is an HQ", result.Reason);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(5, f.Cp);
        Assert.Contains("sabotage", f.Hand);
    }

    [Fact]
    public void CRD_001_Sabotage_with_not_enough_CP_is_rejected()
    {
        var (g, f, enemy) = Setup(cp: 0);
        var hash = g.ComputeHash();
        Assert.False(Play(g, "st-" + enemy).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.False(g.Locations.Single(l => l.Id == "st-" + enemy).IncomePaused);
    }

    [Fact]
    public void CRD_024_the_paused_marker_is_in_the_hash_only_while_it_is_set()
    {
        var (g, _, enemy) = Setup();
        var before = g.ComputeHash();
        Assert.DoesNotContain(" paused", g.CanonicalText());
        var st = g.Locations.Single(l => l.Id == "st-" + enemy);
        st.IncomePaused = true;
        Assert.Contains("location=st-" + enemy + " owner=" + enemy + " paused", g.CanonicalText());
        Assert.NotEqual(before, g.ComputeHash());
        st.IncomePaused = false;
        Assert.Equal(before, g.ComputeHash());
    }

    [Fact]
    public void CRD_024_the_shipped_Card_data_has_Sabotage()
    {
        Assert.True(CardTable.LoadShipped().TryGet("sabotage", out var card));
        Assert.Equal("Sabotage", card.Name);
        Assert.NotNull(card.Effect);
    }

    private const string SmallMapJson =
        "{\"version\":1,\"width\":4,\"height\":1,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,0],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"st-west\",\"type\":\"supply\",\"at\":[1,0]},{\"id\":\"st-east\",\"type\":\"supply\",\"at\":[2,0]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private static GameState NewSmall(ulong seed) => StartedGame.New(seed, MapImporter.Parse(SmallMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    // Each Faction walks its Brigade onto the ST next to its HQ and keeps it there, so it captures it at the start of its next turn (TRN-009).
    private static void StepOntoOwnST(GameState g)
    {
        var f = g.ActiveFaction;
        var to = HexCoord.FromOffset(f == "west" ? 1 : 2, 0);
        Assert.True(g.ApplyCommand(new MoveBrigadeCommand(f, g.Brigades.First(b => b.Faction == f).Id, new[] { to })).Accepted);
        EndTurn(g);
    }

    [Fact]
    public void CRD_024_TEC_008_replay_from_the_command_log_of_a_game_with_a_Sabotage_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewSmall(seed);
            StepOntoOwnST(g);
            StepOntoOwnST(g);
            EndTurn(g); // the first Faction captures its ST at its next start of turn, then ends the turn
            // The second Faction now captures its own ST at its start of turn and can sabotage the first Faction's ST.
            if (Active(g).Hand.Contains("sabotage") && Active(g).Cp >= 1) break;
        }
        var f = Active(g);
        Assert.Contains("sabotage", f.Hand);
        Assert.Equal(Enemy(g), g.Locations.Single(l => l.Id == "st-" + Enemy(g)).Owner);
        Assert.True(g.ApplyCommand(new PlayCardCommand(f.Id, "sabotage", "st-" + Enemy(g))).Accepted);
        Assert.Contains(" paused", g.CanonicalText());
        EndTurn(g);
        Assert.DoesNotContain(" paused", g.CanonicalText());
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(SmallMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }
}
