using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The hexes a Brigade can move to or attack (SCR-015).</summary>
public class ReachTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 3\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    // The active Faction's Brigade stands at (5,3) with sight 1; the enemy Brigade is far off at (11,0). Sea at (5,2), mountain at (4,3).
    private static (GameState g, Brigade b, Brigade enemy) Setup(int sp = 9, string section = "infantry")
    {
        var sections = "{\"brigade\":{\"sections\":[\"" + section + "\",\"" + section + "\",\"" + section + "\"]}}";
        var map = "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{\"sea\":[[5,2]],\"mountain\":[[4,3]]},\"factions\":[\"east\",\"west\"],\"locations\":[" +
            "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"},{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
            "\"setup\":{\"east\":" + sections + ",\"west\":" + sections + "}}";
        var g = StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        var b = g.Brigades.First(x => x.Faction == g.ActiveFaction);
        b.Position = At(5, 3);
        b.SP = sp;
        var enemy = g.Brigades.First(x => x.Faction != g.ActiveFaction);
        enemy.Position = At(11, 0);
        return (g, b, enemy);
    }

    private static Brigade Friend(GameState g, HexCoord at)
    {
        var friend = new Brigade(3, g.ActiveFaction!, 40, at, new List<Section> { new Section("infantry", 10) });
        g.AddBrigade(friend);
        return friend;
    }

    private static BrigadeReach Query(GameState g, Brigade b) => Reach.Of(g, g.ActiveFaction!, b.Id);
    private static MoveBrigadeCommand Order(GameState g, Brigade b, IEnumerable<HexCoord> path) => new MoveBrigadeCommand(g.ActiveFaction, b.Id, path);
    private static HexCoord[] Hexes(IEnumerable<ReachedHex> list) => list.Select(h => h.Hex).ToArray();
    private static string[] Text(IEnumerable<ReachedHex> list) => list.Select(h => h.Hex + ":" + string.Join(">", h.Path)).ToArray();

    private static void AssertNothing(BrigadeReach reach)
    {
        Assert.Empty(reach.Moves);
        Assert.Empty(reach.Attacks);
    }

    // Every order of up to `longest` adjacent steps, judged by the move command and applied on a fresh game.
    private static HashSet<HexCoord> EndsOfAcceptedMoves(Func<(GameState, Brigade)> make, int longest)
    {
        var (probe, mover) = make();
        var ends = new HashSet<HexCoord>();
        var paths = new List<List<HexCoord>> { new() };
        for (var length = 1; length <= longest; length++)
        {
            paths = paths.SelectMany(p => (p.Count == 0 ? mover.Position : p[^1]).Neighbours().Select(n => new List<HexCoord>(p) { n })).ToList();
            foreach (var path in paths.Where(p => Order(probe, mover, p).Validate(probe) == null))
            {
                var (g, b) = make();
                Assert.True(g.ApplyCommand(Order(g, b, path)).Accepted);
                if (g.Battles.Count == 0) ends.Add(b.Position);
            }
        }
        return ends;
    }

    [Theory]
    [InlineData(9, "infantry")]
    [InlineData(15, "infantry")]
    [InlineData(15, "thrall")]
    [InlineData(0, "infantry")]
    public void SCR_015_the_hexes_returned_are_exactly_those_an_accepted_move_can_end_on(int sp, string section)
    {
        (GameState, Brigade) Make()
        {
            var (g, b, _) = Setup(sp, section);
            Friend(g, At(6, 3));
            return (g, b);
        }
        var (game, mover) = Make();

        var reach = Query(game, mover);

        Assert.NotEmpty(reach.Moves);
        Assert.Equal(EndsOfAcceptedMoves(Make, 6).OrderBy(h => h.Q).ThenBy(h => h.R), Hexes(reach.Moves));
        foreach (var move in reach.Moves)
        {
            var (g, b) = Make();
            Assert.True(g.ApplyCommand(Order(g, b, move.Path)).Accepted);
            Assert.Equal(move.Hex, b.Position);
        }
    }

    [Fact]
    public void SCR_015_the_query_changes_no_state_and_makes_no_random_draw()
    {
        var (g, b, enemy) = Setup(15);
        enemy.Position = At(6, 3);
        var hash = g.ComputeHash();

        Query(g, b);

        Assert.Equal(hash, g.ComputeHash());
        Assert.Empty(g.Log.Entries);
    }

    [Fact]
    public void SUP_005_SUP_006_hexes_the_brigade_cannot_pay_for_are_not_returned()
    {
        var (g, b, _) = Setup(sp: 6); // 3 per hex

        var reach = Query(g, b);

        Assert.Contains(At(7, 3), Hexes(reach.Moves));
        Assert.DoesNotContain(At(8, 3), Hexes(reach.Moves));
        Assert.All(reach.Moves, m => Assert.True(m.Path.Count <= 2));
    }

    [Fact]
    public void TRN_020_TRN_023_occupied_and_impassable_hexes_are_not_returned_but_hexes_beyond_a_friend_are()
    {
        var (g, b, _) = Setup(sp: 6);
        var friend = Friend(g, At(5, 4));

        var reach = Query(g, b);

        Assert.DoesNotContain(friend.Position, Hexes(reach.Moves));
        Assert.DoesNotContain(At(5, 2), Hexes(reach.Moves)); // sea
        var beyond = reach.Moves.Single(m => m.Hex == At(5, 5));
        Assert.Contains(friend.Position, beyond.Path);
    }

    [Fact]
    public void TRN_008_a_visible_enemy_that_can_be_paid_for_is_an_attack_target_with_a_path()
    {
        var (g, b, enemy) = Setup(sp: 4); // one hex (3) and the attack (1)
        Friend(g, At(7, 2)); // sees the enemy
        enemy.Position = At(7, 3);

        var reach = Query(g, b);

        var target = Assert.Single(reach.Attacks);
        Assert.Equal(enemy.Position, target.Hex);
        Assert.Equal(enemy.Position, target.Path[^1]);
        Assert.DoesNotContain(enemy.Position, Hexes(reach.Moves));
        Assert.True(g.ApplyCommand(Order(g, b, target.Path)).Accepted);
        Assert.Single(g.Battles);
    }

    [Fact]
    public void TRN_008_a_visible_enemy_that_cannot_be_paid_for_is_not_a_target()
    {
        var (g, b, enemy) = Setup(sp: 3);
        Friend(g, At(7, 2));
        enemy.Position = At(7, 3);

        Assert.Empty(Query(g, b).Attacks);
    }

    [Theory]
    [InlineData(7, 3)]
    [InlineData(8, 3)]
    [InlineData(7, 4)]
    public void TRN_041_an_unseen_enemy_makes_no_difference_to_the_result(int column, int row)
    {
        var (without, mover, _) = Setup(sp: 12);
        var (with, b, enemy) = Setup(sp: 12);
        enemy.Position = At(column, row);
        Assert.DoesNotContain(enemy.Position, with.FogOfWar!.VisibleHexes(with, with.ActiveFaction!));

        var expected = Query(without, mover);
        var actual = Query(with, b);

        Assert.Contains(enemy.Position, Hexes(actual.Moves));
        Assert.Equal(Text(expected.Moves), Text(actual.Moves));
        Assert.Empty(actual.Attacks);
    }

    [Fact]
    public void SUP_025_a_slow_brigade_that_has_moved_gets_only_what_is_left_of_the_cap()
    {
        var (g, b, _) = Setup(sp: 90, section: "thrall"); // cap 3
        Assert.True(g.ApplyCommand(Order(g, b, new[] { At(6, 3), At(7, 3) })).Accepted);

        var reach = Query(g, b);

        Assert.NotEmpty(reach.Moves);
        Assert.All(reach.Moves, m => Assert.Single(m.Path));
    }

    [Fact]
    public void TRN_039_at_0_sp_only_one_hex_moves_and_adjacent_attacks_are_returned()
    {
        var (g, b, enemy) = Setup(sp: 0);
        enemy.Position = At(6, 3);

        var reach = Query(g, b);

        Assert.NotEmpty(reach.Moves);
        Assert.All(reach.Moves, m => Assert.Single(m.Path));
        var target = Assert.Single(reach.Attacks);
        Assert.Equal(new[] { enemy.Position }, target.Path);
    }

    [Fact]
    public void TRN_039_after_the_limp_nothing_is_returned()
    {
        var (g, b, _) = Setup(sp: 0);
        b.LimpTurn = g.TurnNumber;

        AssertNothing(Query(g, b));
    }

    [Fact]
    public void TRN_031_a_brigade_that_has_fought_this_turn_gets_nothing()
    {
        var (g, b, _) = Setup();
        b.FoughtTurn = g.TurnNumber;

        AssertNothing(Query(g, b));
    }

    [Fact]
    public void BOM_011_a_brigade_that_has_bombarded_this_turn_gets_nothing()
    {
        var (g, b, _) = Setup();
        b.BombardedTurn = g.TurnNumber;

        AssertNothing(Query(g, b));
    }

    [Fact]
    public void SCR_015_another_factions_brigade_and_an_unknown_id_both_get_nothing()
    {
        var (g, _, enemy) = Setup();

        AssertNothing(Reach.Of(g, g.ActiveFaction!, enemy.Id));
        AssertNothing(Reach.Of(g, g.ActiveFaction!, 999));
        AssertNothing(Reach.Of(g, enemy.Faction, enemy.Id)); // not its turn: no move would be accepted (TRN-006)
    }
}
