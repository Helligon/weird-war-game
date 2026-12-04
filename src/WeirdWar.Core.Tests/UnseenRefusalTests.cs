using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>A refusal for an unseen location is the same whatever is there (FOW-023, DEC-155).</summary>
public class UnseenRefusalTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // Everything in the middle of the map is out of both HQs' sight.
    private const string Map =
        "{\"version\":1,\"width\":20,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[19,0],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[9,2]}," +
        "{\"id\":\"cmd-1\",\"type\":\"command\",\"at\":[10,4]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[11,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Cards =
        "{\"version\":1,\"cards\":{" +
        "\"sabotage\":{\"name\":\"Sabotage\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"hastyRepairs\":{\"name\":\"Repair\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"repairShare\":0.5}," +
        "\"continuousShelling\":{\"name\":\"Continuous Shelling\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=2 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10";

    private static GameState NewGame()
    {
        var g = StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params), CardTable.Parse(Cards));
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { "sabotage", "hastyRepairs", "continuousShelling" });
        f.Cp = 20;
        return g;
    }

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static string Enemy(GameState g) => g.ActiveFaction == "east" ? "west" : "east";

    /// <summary>
    /// A game and a location id for each case: unseen locations of every type, enemy's or neutral, and one that does not exist.
    /// There is no unseen own case: an own location is always in its owner's sight (FOW-007).
    /// </summary>
    private static IEnumerable<(GameState Game, string Id)> UnseenAndMissing()
    {
        foreach (var kind in new[] { "supply-1", "cmd-1", "major-1", "fob", "hq" })
            foreach (var enemys in new[] { false, true })
            {
                if (kind == "hq" && !enemys) continue;
                var g = NewGame();
                var id = kind == "hq" ? "hq-" + Enemy(g) : kind == "fob" ? "supply-1" : kind;
                var l = g.Locations.Single(x => x.Id == id);
                if (kind != "hq") l.Owner = enemys ? Enemy(g) : null;
                if (kind == "fob") l.Upgraded = true;
                Assert.DoesNotContain(l.Position, g.FogOfWar!.VisibleHexes(g, g.ActiveFaction!));
                yield return (g, id);
            }
        yield return (NewGame(), "st-nowhere");
    }

    private static void SameReasonForAll(Func<string, string, ICommand> command)
    {
        var reasons = UnseenAndMissing().Select(x =>
        {
            var hash = x.Game.ComputeHash();
            var result = x.Game.ApplyCommand(command(x.Game.ActiveFaction!, x.Id));
            Assert.False(result.Accepted);
            Assert.Equal(hash, x.Game.ComputeHash());
            // The id the player typed may be echoed back; it is all that may differ.
            return result.Reason!.Replace(x.Id, "?");
        }).ToList();
        Assert.Single(reasons.Distinct());
    }

    [Fact]
    public void FOW_023_CRD_024_Sabotage_on_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new PlayCardCommand(f, "sabotage", id));

    [Fact]
    public void FOW_023_Repair_on_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new PlayCardCommand(f, "hastyRepairs", id));

    [Fact]
    public void FOW_023_Continuous_Shelling_on_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new PlayCardCommand(f, "continuousShelling", id));

    [Fact]
    public void FOW_023_a_base_attack_from_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new BaseAttackCommand(f, id, 99));

    [Fact]
    public void FOW_023_a_bombardment_from_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new BombardCommand(f, id, HexCoord.FromOffset(5, 2)));

    [Fact]
    public void FOW_023_an_upgrade_of_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new UpgradeFobCommand(f, id));

    [Fact]
    public void FOW_023_forming_a_Brigade_at_an_unseen_location_gives_the_reason_for_a_missing_one()
        => SameReasonForAll((f, id) => new RollBrigadeCommand(f, id, 3));
}
