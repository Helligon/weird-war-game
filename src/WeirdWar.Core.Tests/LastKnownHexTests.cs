using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class LastKnownHexTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}}}";

    // West HQ (5,4) sees radius 3 (P-FOW-03 hq=3). East HQ (11,7).
    private const string Map =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[5,4],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-01 = min=2 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3";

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

    // In view of the west HQ (distance 3), outside any west Brigade's sight 1 (its own starting Brigade stands on the HQ).
    private static readonly HexCoord Seen = Hex(5, 2), Seen2 = Hex(6, 2), Far = Hex(0, 0);

    [Fact]
    public void FOW_020_FOW_012_a_brigade_seen_by_a_location_stays_at_its_last_known_hex_after_it_leaves_the_view()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        Assert.Equal(Seen, View(g, "west").EnemyBrigades.Single().Position);

        b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(Seen, e.Position);
        Assert.Equal(Seen, Fac(g, "west").LastKnownHexes[3]);
    }

    [Fact]
    public void FOW_020_FOW_017_a_brigade_seen_by_an_own_brigade_stays_at_its_last_known_hex()
    {
        var g = NewGame();
        var near = Fac(g, "west").Id == "west" ? g.Brigades.Single(x => x.Faction == "west").Position : default;
        var b = Add(g, 3, "east", near.Neighbours().First());
        var at = b.Position;
        EndTurn(g);
        Assert.True(View(g, "west").EnemyBrigades.Single().InIdentifyingRange);

        b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.False(e.InIdentifyingRange);
        Assert.Equal(at, e.Position);
    }

    [Fact]
    public void FOW_020_a_remembered_brigade_spotted_at_a_new_hex_is_listed_at_the_new_hex_only()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        b.Position = Seen2;
        EndTurn(g);

        var list = View(g, "west").EnemyBrigades;
        Assert.Equal(Seen2, list.Single().Position);
        Assert.Equal(Seen2, Fac(g, "west").LastKnownHexes[3]);
    }

    [Fact]
    public void FOW_020_a_remembered_brigade_that_moves_out_of_view_keeps_its_last_known_hex()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);
        b.Position = Hex(0, 1);
        EndTurn(g);

        Assert.Equal(Seen, View(g, "west").EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_020_Q81_the_hex_stays_when_the_viewer_sees_it_empty_interim()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        b.Position = Far;
        EndTurn(g); // west still sees Seen (in HQ view) and the Brigade is not there

        Assert.Contains(Seen, g.FogOfWar!.VisibleHexes(g, "west"));
        Assert.Equal(Seen, View(g, "west").EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_012_FOW_019_a_never_identified_brigade_out_of_view_shows_label_faction_and_hex_only()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal("east 1", e.Label);
        Assert.Equal("east", e.Faction);
        Assert.Equal(Seen, e.Position);
        Assert.Null(e.Sections);
        Assert.Null(e.Title);
        Assert.Null(e.Name);
        Assert.Equal(0, e.SectionCount);
        Assert.False(e.IsEnemy);
    }

    [Fact]
    public void FOW_012_a_never_identified_brigade_destroyed_out_of_view_is_still_listed_at_its_last_known_hex()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Seen);
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);
        ((List<Brigade>)g.Brigades).Remove(b);
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(Seen, e.Position);
        Assert.Null(e.Sections);
    }

    [Fact]
    public void FOW_017_FOW_019_an_identified_brigade_out_of_view_shows_last_seen_values_and_last_known_hex()
    {
        var g = NewGame();
        var home = g.Brigades.Single(x => x.Faction == "west").Position;
        var b = Add(g, 3, "east", home.Neighbours().First());
        var at = b.Position;
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(at, e.Position);
        Assert.Equal(3, e.SectionCount);
        Assert.Equal(new[] { "a", "a", "a" }, e.Sections!.Select(s => s.TypeId));
        Assert.NotNull(e.Name);
    }

    [Fact]
    public void FOW_003_MUL_014_a_brigade_never_seen_is_not_listed_and_has_no_hex_record()
    {
        var g = NewGame();
        Add(g, 3, "east", Far);
        EndTurn(g);

        Assert.Empty(View(g, "west").EnemyBrigades);
        Assert.Empty(Fac(g, "west").LastKnownHexes);
        Assert.DoesNotContain(g.CanonicalText().Split('\n'), l => l.StartsWith("lastknown=west"));
        Assert.All(Fac(g, "west").LastKnownHexes.Keys, k => Assert.Equal("west", Fac(g, "west").Id)); // only west's own record
    }

    [Fact]
    public void TEC_019_the_last_known_hex_is_in_the_hash_only_when_set_and_two_states_differing_in_one_hex_hash_differently()
    {
        var a = NewGame();
        var b = NewGame();
        Assert.DoesNotContain("lastknown=", a.CanonicalText());
        var ba = Add(a, 3, "east", Seen);
        var bb = Add(b, 3, "east", Seen2);
        EndTurn(a);
        EndTurn(b);
        Assert.Contains("lastknown=west 3 5,2\n", a.CanonicalText());
        Assert.Contains("lastknown=west 3 6,2\n", b.CanonicalText());
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
        Assert.NotNull(ba); Assert.NotNull(bb);
    }

    [Fact]
    public void TEC_019_the_hash_lines_are_ordered_by_viewer_then_brigade_id_not_by_insertion()
    {
        string Run(int first, int second)
        {
            var g = NewGame();
            Add(g, first, "east", first == 3 ? Seen : Seen2);
            Add(g, second, "east", second == 3 ? Seen : Seen2);
            EndTurn(g);
            return string.Join("|", g.CanonicalText().Split('\n').Where(l => l.StartsWith("lastknown=")));
        }
        Assert.Equal("lastknown=west 3 5,2|lastknown=west 4 6,2", Run(3, 4));
        Assert.Equal(Run(3, 4), Run(4, 3));
    }

    [Fact]
    public void TEC_019_replaying_the_same_commands_twice_gives_the_same_last_known_hexes_and_hash()
    {
        string Run()
        {
            var g = NewGame();
            var b = Add(g, 3, "east", Seen);
            EndTurn(g);
            b.Position = Far;
            EndTurn(g);
            EndTurn(g);
            return string.Join("|", Fac(g, "west").LastKnownHexes.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value.ToOffset())) + "#" + g.ComputeHash();
        }
        var first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("3=(5, 2)", first);
    }
}
