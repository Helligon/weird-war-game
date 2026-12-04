using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>FW1-168: FOW-013 (DEC-120). A Brigade spots locations in every hex along its path, not only where its move ends.</summary>
public class FogOfWarPathTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // West HQ (5,4), east HQ (11,7), a Supply ST at (3,1) that east owns, far from both HQs.
    private const string Map =
        "{\"version\":1,\"width\":14,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[5,4],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[3,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame()
    {
        var g = StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
        g.Locations.Single(l => l.Id == "supply-1").Owner = "east";   // an enemy ST (an ST starts neutral, MAP-021)
        return g;
    }
    private static HexCoord Hex(int c, int r) => HexCoord.FromOffset(c, r);
    private static void Do(GameState g, ICommand c) { var r = g.ApplyCommand(c); Assert.True(r.Accepted, r.Reason); }

    private static Brigade AddScout(GameState g, string faction, HexCoord at, int sp = 30)
    {
        var b = new Brigade(g.TakeBrigadeId(), faction, sp, at, new List<Section> { new Section("a", 10), new Section("a", 10), new Section("a", 10) });
        g.AddBrigade(b);
        return b;
    }

    /// <summary>The hexes entered walking along one row of the map from a column to another (the start hex is not listed).</summary>
    private static List<HexCoord> PathTo(HexCoord from, HexCoord target)
    {
        var (c0, r) = from.ToOffset();
        var (c1, _) = target.ToOffset();
        var path = new List<HexCoord>();
        for (var c = c0; c != c1; c += c1 > c0 ? 1 : -1) path.Add(Hex(c + (c1 > c0 ? 1 : -1), r));
        Assert.All(path.Zip(path.Skip(1), (x, y) => x.DistanceTo(y)), d => Assert.Equal(1, d));
        return path;
    }

    private static List<string> Known(GameState g, string faction) => g.CanonicalText().Split('\n').Where(l => l.StartsWith("known=" + faction)).ToList();
    private static bool Remembers(GameState g, string faction, string id) => Known(g, faction).Any(l => l.StartsWith("known=" + faction + " " + id));

    private static (GameState g, Brigade scout) WithScout(int sp = 30, int fromCol = 6)
    {
        var g = NewGame();   // seed 7: west moves first
        return (g, AddScout(g, "west", Hex(fromCol, 1), sp));
    }

    [Fact]
    public void FOW_013_an_ST_passed_within_sight_and_left_behind_is_spotted_and_remembered()
    {
        var (g, scout) = WithScout();
        Assert.False(Remembers(g, "west", "supply-1"));
        Do(g, new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(0, 1))));
        Assert.Equal(Hex(0, 1), scout.Position);
        Assert.True(scout.Position.DistanceTo(Hex(3, 1)) > 1);                 // the move ends outside sight of the ST
        Assert.DoesNotContain(Hex(3, 1), g.FogOfWar!.VisibleHexes(g, "west"));
        Assert.Contains("known=west supply-1", string.Join("\n", Known(g, "west")));   // FOW-009: remembered
        Assert.Contains("east", string.Join("\n", Known(g, "west").Where(l => l.StartsWith("known=west supply-1"))));
    }

    [Fact]
    public void FOW_013_a_one_hex_move_spots_the_same_as_before()
    {
        var (g, scout) = WithScout(fromCol: 5);
        Do(g, new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(4, 1))));
        Assert.True(Remembers(g, "west", "supply-1"));                          // the end hex is within sight of the ST
        var (g2, far) = WithScout(fromCol: 9);
        Do(g2, new MoveBrigadeCommand("west", far.Id, PathTo(far.Position, Hex(8, 1))));
        Assert.False(Remembers(g2, "west", "supply-1"));                        // nothing in sight at the end hex, nothing spotted
    }

    [Fact]
    public void FOW_013_a_move_stopped_early_by_low_SP_spots_only_the_hexes_it_entered()
    {
        var (g, scout) = WithScout(sp: 6, fromCol: 7);   // a hex costs 3 SP here
        Do(g, new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(0, 1))));
        Assert.Equal(2, scout.Position.DistanceTo(Hex(7, 1)));                  // paid for two hexes, stopped there
        Assert.True(scout.Position.DistanceTo(Hex(3, 1)) > 1);
        Assert.False(Remembers(g, "west", "supply-1"));                         // the ordered path reached the ST's sight, the walked path did not
    }

    [Fact]
    public void FOW_013_TRN_008_an_attack_spots_only_the_hexes_walked()
    {
        var (g, scout) = WithScout(fromCol: 9);
        var path = PathTo(scout.Position, Hex(0, 1)).Take(2).ToArray();
        var foe = AddScout(g, "east", path[1]);                                 // the order's last hex: an attack from path[0]
        g.AddReconReveal("west", foe.Position); // TRN-041: the enemy must be in view for this
        Do(g, new MoveBrigadeCommand("west", scout.Id, path));
        Assert.Single(g.Battles);
        Assert.Equal(path[0], scout.Position);
        Assert.Equal(1, scout.Position.DistanceTo(foe.Position));
        Assert.True(scout.Position.DistanceTo(Hex(3, 1)) > 1);
        Assert.False(Remembers(g, "west", "supply-1"));
    }

    [Fact]
    public void FOW_013_TRN_023_a_rejected_move_spots_nothing_and_changes_nothing()
    {
        var (g, scout) = WithScout();
        AddScout(g, "east", Hex(1, 1));                                         // an enemy across the path, beyond the ST
        g.AddReconReveal("west", Hex(1, 1)); // TRN-041: the enemy must be in view for this
        var before = g.ComputeHash();
        var knownBefore = Known(g, "west");
        var r = g.ApplyCommand(new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(0, 1))));
        Assert.False(r.Accepted);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(knownBefore, Known(g, "west"));
        Assert.False(Remembers(g, "west", "supply-1"));                         // the path went through the ST's sight, but nothing was walked
    }

    [Fact]
    public void FOW_013_MUL_014_spotting_along_the_path_changes_only_the_moving_Factions_record()
    {
        var (g, scout) = WithScout();
        var (control, far) = WithScout(fromCol: 12);      // the same game, with a move that spots nothing
        Do(control, new MoveBrigadeCommand("west", far.Id, PathTo(far.Position, Hex(11, 1))));
        Do(g, new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(0, 1))));
        Assert.Equal(Known(control, "east"), Known(g, "east"));
        Assert.True(Remembers(g, "west", "supply-1"));
    }

    [Fact]
    public void TEC_008_FOW_013_the_same_log_replays_to_the_same_remembered_locations_and_hash()
    {
        var (g, scout) = WithScout();
        Do(g, new MoveBrigadeCommand("west", scout.Id, PathTo(scout.Position, Hex(0, 1))));
        var log = CommandRegistry.CreateDefault().WriteLog(7, g.Log);

        var replayed = NewGame();
        AddScout(replayed, "west", Hex(6, 1));
        foreach (var e in CommandRegistry.CreateDefault().ReadLog(log).Log.Entries) Do(replayed, e.Command);
        Assert.Equal(Known(g, "west"), Known(replayed, "west"));
        Assert.Equal(g.CanonicalText(), replayed.CanonicalText());
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }
}
