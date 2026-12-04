using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class LastKnownHexTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // West HQ (5,4) sees radius 1. East HQ (11,7). A Supply ST at (2,0), neutral (no view) until a test gives it to west.
    private const string Map =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[5,4],\"faction\":\"west\"}," +
        "{\"id\":\"st-1\",\"type\":\"supply\",\"at\":[2,0]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-01 = min=2 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=1 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame() => StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
    private static HexCoord Hex(int c, int r) => HexCoord.FromOffset(c, r);
    private static FactionView View(GameState g, string f) => g.FogOfWar!.ViewFor(g, f);
    private static FactionState Fac(GameState g, string f) => g.Factions.Single(x => x.Id == f);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction!)).Accepted);

    private static Brigade Add(GameState g, int id, string faction, HexCoord at)
    {
        var b = new Brigade(id, faction, 40, at, new List<Section> { new Section("a", 10), new Section("a", 10), new Section("a", 10) });
        ((List<Brigade>)g.Brigades).Add(b);
        return b;
    }

    // Own-sight scene: West's starting Brigade goes to Obs; the enemy stands next to it (identified). Away sees nothing of Obs.
    private static readonly HexCoord Obs = Hex(8, 1), Away = Hex(8, 7), Elsewhere = Hex(11, 0), Hidden = Hex(10, 4);
    private static HexCoord Spot => Obs.Neighbours().First();
    private static HexCoord Spot2 => Obs.Neighbours().Skip(1).First();
    private static Brigade WestBrigade(GameState g) => g.Brigades.Single(x => x.Faction == "west");

    // Location-only scene: st-1 (2,0) owned by west sees (1,0); no west Brigade is within sight 1 of it.
    private static readonly HexCoord StSpot = Hex(1, 0);
    private static LocationState St(GameState g) => g.Locations.Single(l => l.Id == "st-1");
    private static GameState StScene(out Brigade enemy)
    {
        var g = NewGame();
        St(g).Owner = "west";
        enemy = Add(g, 3, "east", StSpot);
        EndTurn(g);
        return g;
    }
    private static void LoseSt(GameState g) { St(g).Owner = null; EndTurn(g); }

    private static GameState ObsScene(out Brigade enemy)
    {
        var g = NewGame();
        WestBrigade(g).Position = Obs;
        enemy = Add(g, 3, "east", Spot);
        EndTurn(g);
        return g;
    }

    [Fact]
    public void FOW_020_FOW_012_a_brigade_seen_by_a_location_stays_at_its_last_known_hex_after_it_leaves_the_view()
    {
        var g = StScene(out var b);
        Assert.Equal(StSpot, View(g, "west").EnemyBrigades.Single().Position);
        Assert.False(View(g, "west").EnemyBrigades.Single().InIdentifyingRange);

        b.Position = Elsewhere; // the ST's view is lost in the same turn, so the empty hex is never seen
        LoseSt(g);
        Assert.Equal(StSpot, View(g, "west").EnemyBrigades.Single().Position);
        Assert.Equal(StSpot, Fac(g, "west").LastKnownHexes[3]);
    }

    [Fact]
    public void FOW_020_FOW_017_a_brigade_seen_by_an_own_brigade_stays_at_its_last_known_hex()
    {
        var g = ObsScene(out var b);
        Assert.True(View(g, "west").EnemyBrigades.Single().InIdentifyingRange);
        b.Position = Elsewhere;
        WestBrigade(g).Position = Away;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.False(e.InIdentifyingRange);
        Assert.Equal(Spot, e.Position);
    }

    [Fact]
    public void FOW_020_a_remembered_brigade_spotted_at_a_new_hex_is_listed_at_the_new_hex_only()
    {
        var g = ObsScene(out var b);
        b.Position = Spot2; // still in view
        EndTurn(g);

        Assert.Equal(Spot2, View(g, "west").EnemyBrigades.Single().Position);
        Assert.Equal(Spot2, Fac(g, "west").LastKnownHexes[3]);
    }

    [Fact]
    public void FOW_020_a_remembered_brigade_that_moves_while_out_of_view_keeps_its_last_known_hex()
    {
        var g = ObsScene(out var b);
        WestBrigade(g).Position = Away;
        EndTurn(g);
        b.Position = Hidden;
        EndTurn(g);
        b.Position = Elsewhere;
        EndTurn(g);

        Assert.Equal(Spot, View(g, "west").EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_020_DEC_132_the_hex_clears_when_the_viewer_sees_it_and_the_brigade_is_not_there()
    {
        var g = ObsScene(out var b);
        b.Position = Elsewhere; // the observer still sees Spot
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Null(e.Position);
        Assert.Equal("east 1", e.Label);
        Assert.Equal("east", e.Faction);
        Assert.Equal(3, e.SectionCount); // identified: last-seen values stay
        Assert.NotNull(e.Sections);
        Assert.Empty(Fac(g, "west").LastKnownHexes);
        Assert.Contains("label=west 3 east 1\n", g.CanonicalText());
        Assert.DoesNotContain("lastknown=west", g.CanonicalText());
    }

    [Fact]
    public void FOW_020_DEC_132_the_hex_stays_when_the_viewer_sees_it_and_the_brigade_is_there()
    {
        var g = ObsScene(out _);
        EndTurn(g);
        EndTurn(g);
        Assert.Equal(Spot, Fac(g, "west").LastKnownHexes[3]);
        WestBrigade(g).Position = Away;
        EndTurn(g);
        Assert.Equal(Spot, View(g, "west").EnemyBrigades.Single().Position);
        WestBrigade(g).Position = Obs; // sees the hex again, the Brigade is there
        EndTurn(g);
        Assert.Equal(Spot, View(g, "west").EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_020_DEC_132_a_hex_seen_empty_stays_clear_until_the_brigade_is_spotted_again()
    {
        var g = ObsScene(out var b);
        b.Position = Elsewhere;
        EndTurn(g);
        Assert.Null(View(g, "west").EnemyBrigades.Single().Position);

        b.Position = Spot2; // spotted again
        EndTurn(g);
        Assert.Equal(Spot2, View(g, "west").EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_020_DEC_132_a_brigade_seen_elsewhere_is_not_cleared_by_the_old_hex()
    {
        var g = ObsScene(out var b);
        WestBrigade(g).Position = Away;
        EndTurn(g);
        var hq = Hex(5, 4).Neighbours().First();
        b.Position = hq;
        EndTurn(g);
        Assert.Equal(hq, View(g, "west").EnemyBrigades.Single().Position);
        Assert.Equal(hq, Fac(g, "west").LastKnownHexes[3]);
    }

    [Fact]
    public void FOW_020_DEC_132_a_brigade_disbanded_out_of_sight_clears_once_its_last_hex_is_seen()
    {
        var g = ObsScene(out var b);
        WestBrigade(g).Position = Away;
        EndTurn(g);
        ((List<Brigade>)g.Brigades).Remove(b);
        EndTurn(g);
        Assert.Equal(Spot, View(g, "west").EnemyBrigades.Single().Position); // not seen yet

        WestBrigade(g).Position = Obs;
        EndTurn(g);
        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Null(e.Position);
        Assert.Equal("east 1", e.Label);
        Assert.NotNull(e.Sections);
    }

    [Fact]
    public void FOW_012_FOW_019_DEC_132_a_never_identified_brigade_out_of_view_shows_label_faction_and_hex_and_no_section_count()
    {
        var g = StScene(out var b);
        Assert.Equal(3, View(g, "west").EnemyBrigades.Single().SectionCount); // spotted in view: the count
        b.Position = Elsewhere;
        LoseSt(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal("east 1", e.Label);
        Assert.Equal("east", e.Faction);
        Assert.Equal(StSpot, e.Position);
        Assert.Null(e.Sections);
        Assert.Null(e.Title);
        Assert.Null(e.Name);
        Assert.Null(e.SectionCount);
        Assert.False(e.IsEnemy);
    }

    [Fact]
    public void FOW_012_DEC_132_a_never_identified_brigade_shows_label_and_faction_only_once_its_hex_is_seen_empty()
    {
        var g = StScene(out var b);
        b.Position = Elsewhere;
        LoseSt(g);
        St(g).Owner = "west"; // the ST sees (1,0) again, empty
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Null(e.Position);
        Assert.Equal("east 1", e.Label);
        Assert.Equal("east", e.Faction);
        Assert.Null(e.SectionCount);
        Assert.Null(e.Sections);
    }

    [Fact]
    public void FOW_003_MUL_014_a_brigade_never_seen_is_not_listed_and_has_no_hex_record()
    {
        var g = NewGame();
        Add(g, 3, "east", Hidden);
        EndTurn(g);

        Assert.Empty(View(g, "west").EnemyBrigades);
        Assert.Empty(Fac(g, "west").LastKnownHexes);
        Assert.DoesNotContain("lastknown=", g.CanonicalText());
    }

    [Fact]
    public void TEC_019_the_last_known_hex_is_in_the_hash_only_when_set_and_two_states_differing_in_one_hex_hash_differently()
    {
        var a = NewGame();
        var b = NewGame();
        Assert.DoesNotContain("lastknown=", a.CanonicalText());
        WestBrigade(a).Position = Obs; WestBrigade(b).Position = Obs;
        Add(a, 3, "east", Spot);
        Add(b, 3, "east", Spot2);
        EndTurn(a);
        EndTurn(b);
        var (c1, r1) = Spot.ToOffset();
        var (c2, r2) = Spot2.ToOffset();
        Assert.Contains($"lastknown=west 3 {c1},{r1}\n", a.CanonicalText());
        Assert.Contains($"lastknown=west 3 {c2},{r2}\n", b.CanonicalText());
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
    }

    [Fact]
    public void TEC_019_DEC_132_a_cleared_hex_is_left_out_of_the_hash_text_and_the_hash_changes()
    {
        var g = ObsScene(out var b);
        var before = g.ComputeHash();
        Assert.Contains("lastknown=west 3 ", g.CanonicalText());
        b.Position = Elsewhere;
        EndTurn(g);
        Assert.DoesNotContain("lastknown=west", g.CanonicalText()); // east's own record of west's Brigade is separate
        Assert.NotEqual(before, g.ComputeHash());
    }

    [Fact]
    public void TEC_019_the_hash_lines_are_ordered_by_viewer_then_brigade_id_not_by_insertion()
    {
        string Run(bool threeFirst)
        {
            var g = NewGame();
            WestBrigade(g).Position = Obs;
            var ns = Obs.Neighbours().ToList();
            if (threeFirst) { Add(g, 3, "east", ns[0]); Add(g, 4, "east", ns[1]); }
            else { Add(g, 4, "east", ns[1]); Add(g, 3, "east", ns[0]); }
            EndTurn(g);
            return string.Join("|", g.CanonicalText().Split('\n').Where(l => l.StartsWith("lastknown=west")));
        }
        var lines = Run(true);
        Assert.StartsWith("lastknown=west 3 ", lines);
        Assert.Contains("|lastknown=west 4 ", lines);
        Assert.Equal(lines, Run(false));
    }

    [Fact]
    public void TEC_019_replaying_the_same_commands_twice_gives_the_same_last_known_hexes_and_hash()
    {
        string Run()
        {
            var g = ObsScene(out var b);
            WestBrigade(g).Position = Away;
            EndTurn(g);
            b.Position = Elsewhere;
            EndTurn(g);
            return string.Join("|", Fac(g, "west").LastKnownHexes.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value.ToOffset())) + "#" + g.ComputeHash();
        }
        var first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("3=", first);
    }
}
