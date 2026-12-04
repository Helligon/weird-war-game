using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD1-232: a captured location is no longer paused (CRD-024, DEC-130). Three Factions are built directly, because MapImporter takes exactly two (MAP-003).</summary>
public class SabotageCaptureTests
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

    private static GameState NewGame()
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    // Turn order is by id: east (saboteur A), north (capturer C), west (owner B). The state is built directly with the third Faction added.
    private static (GameState g, FactionState a, FactionState c, FactionState b) Setup(bool fob)
    {
        var g = NewGame();
        ((List<FactionState>)g.Factions).Add(new FactionState("north", 0, 0));
        ((List<FactionState>)g.Factions).Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
        g.ActiveFaction = "east";
        foreach (var l in g.Locations.Where(l => l.Type != LocationType.Hq && l.Id != "st-mid")) l.Owner = l.Id.EndsWith("west") ? "west" : "east";
        g.Locations.Single(l => l.Id == "st-west").Upgraded = fob;
        var a = g.Factions.Single(f => f.Id == "east");
        a._hand.Clear();
        a._hand.AddRange(new[] { "sabotage", "alpha" });
        a.Cp = 5;
        return (g, a, g.Factions.Single(f => f.Id == "north"), g.Factions.Single(f => f.Id == "west"));
    }

    private static void Sabotage(GameState g)
        => Assert.True(g.ApplyCommand(new PlayCardCommand("east", "sabotage", "st-west")).Accepted);

    // North's Brigade stands on the ST and has started the capture, so it completes at the start of north's turn (TRN-009).
    private static void NorthCaptures(GameState g)
    {
        var st = g.Locations.Single(l => l.Id == "st-west");
        var b = new Brigade(g.TakeBrigadeId(), "north", 55, st.Position, new List<Section> { new Section("infantry", 10) });
        g.AddBrigade(b);
        st.Capturing = "north";
        st.CapturingBrigade = b.Id;
    }

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public void CRD_024_capturing_a_sabotaged_ST_or_FOB_before_its_owners_Income_phase_ends_the_pause_and_pays_the_new_owner(bool fob, int bonusSp)
    {
        var (g, _, c, b) = Setup(fob);
        var st = g.Locations.Single(l => l.Id == "st-west");
        Assert.Equal(fob ? LocationType.Fob : LocationType.Supply, st.Type);
        Sabotage(g);
        Assert.True(st.IncomePaused);
        NorthCaptures(g);
        var (sp, cp) = (c.Reserve, c.Cp);
        EndTurn(g);
        Assert.Equal("north", g.ActiveFaction);
        Assert.Equal("north", st.Owner);
        Assert.False(st.IncomePaused);
        Assert.DoesNotContain(" paused", g.CanonicalText());
        // The new owner is paid the HQ-less base plus the location's normal bonus.
        Assert.Equal(sp + 5 + bonusSp, c.Reserve);
        Assert.Equal(cp + 2, c.Cp);
        // The old owner's other locations still pay (its far command post: 3 CP).
        Assert.Equal(new IncomeAmount(5, 2 + 3), g.IncomeRules!.Calculate(g, b.Id));
    }

    [Fact]
    public void CRD_024_a_sabotaged_location_that_is_not_captured_stays_paused_until_its_owners_Income_phase()
    {
        var (g, _, _, b) = Setup(false);
        var st = g.Locations.Single(l => l.Id == "st-west");
        Sabotage(g);
        EndTurn(g); // north's turn: not the owner's Income phase
        Assert.Equal("north", g.ActiveFaction);
        Assert.True(st.IncomePaused);
        var sp = b.Reserve;
        EndTurn(g);
        Assert.Equal("west", g.ActiveFaction);
        Assert.False(st.IncomePaused);
        Assert.Equal(sp + 5, b.Reserve); // paid without the paused ST on this Income phase
        Assert.Equal(new IncomeAmount(5 + 3, 2 + 3), g.IncomeRules!.Calculate(g, "west"));
    }

    [Fact]
    public void TEC_019_CRD_024_the_same_setup_twice_gives_the_same_hash_and_it_differs_from_keeping_the_pause()
    {
        string Run(bool keepPause)
        {
            var (g, _, _, _) = Setup(false);
            Sabotage(g);
            NorthCaptures(g);
            EndTurn(g);
            if (keepPause) g.Locations.Single(l => l.Id == "st-west").IncomePaused = true;
            return g.ComputeHash();
        }
        Assert.Equal(Run(false), Run(false));
        Assert.NotEqual(Run(false), Run(true));
    }
}
