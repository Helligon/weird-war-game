using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>A path into an enemy the player cannot see (TRN-041, CRD-031), and Forced march spotting (FOW-013).</summary>
public class UnseenEnemyTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private static string MapJson(string section, (int c, int r)? st) =>
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        (st == null ? "" : "{\"id\":\"st\",\"type\":\"supply\",\"at\":[" + st.Value.c + "," + st.Value.r + "]},") +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"" + section + "\",\"" + section + "\",\"" + section + "\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"" + section + "\",\"" + section + "\",\"" + section + "\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"forcedMarch\":{\"name\":\"Forced march\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = ";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    // The active Faction's Brigade stands at (5,3) with sight 1. The enemy Brigade stands on (enemyColumn,3), out of its sight.
    private static (GameState g, FactionState f, Brigade b, Brigade enemy) Setup(int enemyColumn = 8, string section = "infantry", (int, int)? st = null, int distance = 3)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson(section, st)), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params + distance), CardTable.Parse(CardsJson));
        var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
        f._hand.Clear();
        f._hand.AddRange(new[] { "forcedMarch", "alpha" });
        f.Cp = 5;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.Position = At(5, 3);
        var enemy = g.Brigades.First(x => x.Faction != f.Id);
        enemy.Position = At(enemyColumn, 3);
        return (g, f, b, enemy);
    }

    private static bool Sees(GameState g, Brigade enemy) => g.FogOfWar!.VisibleHexes(g, g.ActiveFaction!).Contains(enemy.Position);
    private static HexCoord[] Row(params int[] columns) => columns.Select(c => At(c, 3)).ToArray();
    private static CommandResult Move(GameState g, Brigade b, params int[] columns) => g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, Row(columns)));
    private static CommandResult March(GameState g, Brigade b, params int[] columns)
        => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "forcedMarch", b.Id + " " + string.Join(" ", columns.Select(c => c + ",3"))));

    [Theory]
    [InlineData(8, new[] { 6, 7, 8 })]     // the unseen enemy is on the last hex
    [InlineData(8, new[] { 6, 7, 8, 9 })]  // and part way along
    public void TRN_041_a_move_into_an_unseen_enemy_is_accepted_and_stops_before_it_paying_only_for_the_walk(int column, int[] path)
    {
        var (g, _, b, enemy) = Setup(column);
        Assert.False(Sees(g, enemy));
        var sp = b.SP;

        var result = Move(g, b, path);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(7, 3), b.Position);
        Assert.Equal(sp - 2 * g.Supply!.CostPerHexOf(b), b.SP);
        Assert.Equal(2, b.HexesMovedIn(g.TurnNumber));
        Assert.Equal(At(column, 3), enemy.Position);
        Assert.True(Sees(g, enemy));
        Assert.Contains(g.FogOfWar!.ViewFor(g, g.ActiveFaction!).EnemyBrigades, e => e.Position == enemy.Position);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void TRN_041_TRN_008_after_the_halt_an_attack_order_starts_a_battle()
    {
        var (g, _, b, enemy) = Setup();
        Assert.True(Move(g, b, 6, 7, 8).Accepted);
        var sp = b.SP;

        Assert.True(Move(g, b, 8).Accepted);

        var battle = Assert.Single(g.Battles);
        Assert.Equal((b.Id, enemy.Id), (battle.AttackerId, battle.DefenderId));
        Assert.Equal(sp - 1, b.SP);
    }

    [Fact]
    public void TRN_041_SUP_006_a_move_whose_sp_runs_out_first_stops_where_the_sp_does()
    {
        var (g, _, b, _) = Setup();
        b.SP = g.Supply!.CostPerHexOf(b);
        Assert.True(Move(g, b, 6, 7, 8).Accepted);
        Assert.Equal(At(6, 3), b.Position);
        Assert.Equal(0, b.SP);
    }

    [Fact]
    public void TRN_041_TRN_024_a_bad_hex_after_the_unseen_enemy_still_rejects_the_order()
    {
        var (g, _, b, _) = Setup();
        var hash = g.ComputeHash();
        Assert.False(Move(g, b, 6, 7, 8, 10).Accepted);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void TRN_041_SUP_024_the_slow_cap_is_checked_against_the_ordered_path()
    {
        var (g, _, b, _) = Setup(section: "thrall");
        var hash = g.ComputeHash();
        var result = Move(g, b, 6, 7, 8); // 3 hexes, cap 2: rejected as it would be with no enemy there
        Assert.False(result.Accepted);
        Assert.Contains("P-SUP-10", result.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    // The hex before an enemy cannot hold a friendly Brigade the player is unaware of the enemy from: every Section has sight
    // of at least 1 (FOW-006), so that friendly Brigade sees the enemy and the TRN-041 stop does not arise.
    [Fact]
    public void TRN_041_TRN_020_a_friendly_brigade_on_the_hex_before_the_enemy_sees_it()
    {
        var (g, f, b, enemy) = Setup();
        g.AddBrigade(new Brigade(3, f.Id, 40, At(7, 3), new List<Section> { new Section("infantry", 10) }));
        Assert.True(Sees(g, enemy));
        var hash = g.ComputeHash();
        var result = Move(g, b, 6, 7, 8);
        Assert.False(result.Accepted);
        Assert.Contains("TRN-008", result.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void CRD_031_TRN_041_CRD_025_a_march_into_an_unseen_enemy_halts_spends_the_card_and_is_not_rerouted()
    {
        var (g, f, b, enemy) = Setup();
        Assert.False(Sees(g, enemy));
        var sp = b.SP;

        var result = March(g, b, 6, 7, 8);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(7, 3), b.Position);
        Assert.Equal(sp, b.SP);
        Assert.True(Sees(g, enemy));
        Assert.Empty(g.Battles);
        Assert.Equal(4, f.Cp);
        Assert.DoesNotContain("forcedMarch", f.Hand);
        Assert.Contains("forcedMarch", f.Discard);
    }

    [Fact]
    public void CRD_031_an_unseen_enemy_part_way_along_halts_the_march_before_it()
    {
        var (g, _, b, _) = Setup(enemyColumn: 7);
        var result = March(g, b, 6, 7, 8);
        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(6, 3), b.Position);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void FOW_013_a_forced_march_spots_from_every_hex_of_its_path()
    {
        var start = At(5, 3);
        var path = Row(6, 7, 8);
        var spot = Enumerable.Range(0, 8).SelectMany(r => Enumerable.Range(0, 12).Select(c => (c, r)))
            .First(p => At(p.c, p.r).DistanceTo(path[0]) == 1 && At(p.c, p.r).DistanceTo(path[2]) > 1 && At(p.c, p.r).DistanceTo(start) > 1);
        var (g, f, b, enemy) = Setup(st: spot);
        enemy.Position = At(11, 7);
        Assert.DoesNotContain("st", f.KnownLocations.Keys);

        Assert.True(March(g, b, 6, 7, 8).Accepted);

        Assert.DoesNotContain(At(spot.c, spot.r), g.FogOfWar!.VisibleHexes(g, f.Id));
        Assert.Contains("st", f.KnownLocations.Keys);
    }

    private static void AddFriend(GameState g, FactionState f, int column)
        => g.AddBrigade(new Brigade(3, f.Id, 40, At(column, 3), new List<Section> { new Section("infantry", 10) }));

    // FOW-003: whether an order is rejected must not show whether an unseen enemy is on its path.
    [Theory]
    [InlineData(false, new[] { 6, 7, 8, 9 }, 9, null, null)]    // ends on a friendly Brigade (TRN-020)
    [InlineData(true, new[] { 6, 7, 8, 9 }, 9, null, null)]
    [InlineData(false, new[] { 6, 7, 8, 9, 10 }, 9, 10, null)]  // attacks a seen enemy from a friendly-held hex (TRN-008)
    [InlineData(true, new[] { 6, 7, 8, 9, 10 }, 9, 10, null)]
    [InlineData(false, new[] { 6, 7, 8, 9, 10 }, 9, null, 4)]   // SP runs out on a friendly Brigade (SUP-006, TRN-020)
    public void TRN_041_TRN_020_an_order_is_rejected_the_same_with_and_without_an_unseen_enemy(bool march, int[] path, int friend, int? target, int? hexesOfSp)
    {
        var reasons = new List<string?>();
        foreach (var enemyColumn in new[] { 7, 11 }) // on the path, and out of the way
        {
            var (g, f, b, enemy) = Setup(enemyColumn, distance: 5);
            AddFriend(g, f, friend);
            if (target != null) g.AddBrigade(new Brigade(4, enemy.Faction, 40, At(target.Value, 3), new List<Section> { new Section("infantry", 10) }));
            if (hexesOfSp != null) b.SP = hexesOfSp.Value * g.Supply!.CostPerHexOf(b);
            Assert.False(Sees(g, enemy));
            var hash = g.ComputeHash();

            var result = march ? March(g, b, path) : Move(g, b, path);

            Assert.False(result.Accepted, "enemy at column " + enemyColumn);
            Assert.Equal(hash, g.ComputeHash());
            reasons.Add(result.Reason);
        }
        Assert.Equal(reasons[0], reasons[1]);
    }

    // FOW-003, TRN-008: an unseen enemy on the hex a seen target would be attacked from does not get the order rejected.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TRN_041_TRN_008_an_unseen_enemy_just_before_a_seen_target_gives_the_same_verdict_as_none(bool march)
    {
        foreach (var enemyColumn in new[] { 7, 11 })
        {
            var (g, f, b, enemy) = Setup(enemyColumn);
            AddFriend(g, f, 9); // sees the target at 8 but not the hex at 7
            var target = new Brigade(4, enemy.Faction, 40, At(8, 3), new List<Section> { new Section("infantry", 10) });
            g.AddBrigade(target);
            Assert.True(Sees(g, target));
            Assert.False(Sees(g, enemy));

            var result = march ? March(g, b, 6, 7, 8) : Move(g, b, 6, 7, 8);

            Assert.True(result.Accepted, result.Reason);
            Assert.Equal(At(enemyColumn == 7 ? 6 : 7, 3), b.Position);
            Assert.Equal(enemyColumn == 7 ? 0 : 1, g.Battles.Count);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TRN_041_CRD_031_with_two_unseen_enemies_on_the_path_the_brigade_halts_before_the_first(bool march)
    {
        var (g, _, b, enemy) = Setup(enemyColumn: 7, distance: 5);
        var second = new Brigade(4, enemy.Faction, 40, At(9, 3), new List<Section> { new Section("infantry", 10) });
        g.AddBrigade(second);
        Assert.False(Sees(g, enemy));
        Assert.False(Sees(g, second));

        var result = march ? March(g, b, 6, 7, 8, 9, 10) : Move(g, b, 6, 7, 8, 9, 10);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(6, 3), b.Position);
        Assert.Empty(g.Battles);
    }

    // Without the unseen enemy the SP would run out on its hex: that hex counts as empty, so the order stands and halts.
    [Fact]
    public void TRN_041_SUP_006_an_order_whose_sp_would_run_out_on_the_unseen_enemys_hex_is_accepted_and_halts()
    {
        var (g, _, b, _) = Setup(enemyColumn: 7);
        b.SP = 2 * g.Supply!.CostPerHexOf(b);
        var result = Move(g, b, 6, 7, 8);
        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(6, 3), b.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TRN_041_CRD_031_a_halt_starts_no_battle_with_a_seen_enemy_on_the_last_hex(bool march)
    {
        var (g, f, b, enemy) = Setup(enemyColumn: 7, distance: 5);
        g.AddBrigade(new Brigade(4, enemy.Faction, 40, At(9, 3), new List<Section> { new Section("infantry", 10) }));
        g.AddReconReveal(f.Id, At(9, 3));
        Assert.False(Sees(g, enemy));
        var sp = b.SP;

        var result = march ? March(g, b, 6, 7, 8, 9) : Move(g, b, 6, 7, 8, 9);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(6, 3), b.Position);
        Assert.Empty(g.Battles);
        Assert.Equal(march ? sp : sp - g.Supply!.CostPerHexOf(b), b.SP);
    }

    [Fact]
    public void CRD_031_TRN_023_a_bad_hex_after_the_unseen_enemy_still_rejects_the_march()
    {
        var (g, f, b, _) = Setup(enemyColumn: 7);
        var hash = g.ComputeHash();
        Assert.False(March(g, b, 6, 7, 9).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Contains("forcedMarch", f.Hand);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TRN_041_TEC_008_replaying_a_halted_order_gives_the_same_hash(bool march)
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, b, _) = Setup();
        Assert.True((march ? March(g, b, 6, 7, 8) : Move(g, b, 6, 7, 8)).Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        var (g2, _, b2, _) = Setup();

        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);

        Assert.Equal(At(7, 3), b2.Position);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }

    // ---- CRD-031: the further order with the unspent hexes (BT1-330)

    private static CommandResult Further(GameState g, Brigade b, params (int c, int r)[] path)
        => g.ApplyCommand(new ForcedMarchContinueCommand(g.ActiveFaction, b.Id, path.Select(p => At(p.c, p.r))));

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static void RejectedUnchanged(GameState g, CommandResult result, string hash, string reason)
    {
        Assert.False(result.Accepted);
        Assert.Contains(reason, result.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    // The march halts at (6,3) before the unseen enemy at (7,3), with 2 of the 3 hexes unspent.
    private static (GameState g, FactionState f, Brigade b, Brigade enemy) Halted(string section = "infantry")
    {
        var s = Setup(enemyColumn: 7, section: section);
        Assert.True(March(s.g, s.b, 6, 7, 8).Accepted);
        Assert.Equal(At(6, 3), s.b.Position);
        return s;
    }

    [Fact]
    public void CRD_031_the_further_order_uses_the_unspent_hexes_with_no_second_card_cp_or_sp()
    {
        var (g, f, b, _) = Halted();
        var (sp, cp, hand, discard) = (b.SP, f.Cp, f.Hand.ToArray(), f.Discard.ToArray());

        var result = Further(g, b, (5, 3), (4, 3));

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(4, 3), b.Position);
        Assert.Equal(sp, b.SP);
        Assert.Equal(cp, f.Cp);
        Assert.Equal(hand, f.Hand);
        Assert.Equal(discard, f.Discard);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void CRD_031_a_further_order_longer_than_the_unspent_hexes_is_rejected()
    {
        var (g, _, b, _) = Halted();
        RejectedUnchanged(g, Further(g, b, (5, 3), (4, 3), (3, 3)), g.ComputeHash(), "2 unspent");
    }

    [Fact]
    public void CRD_031_a_further_order_with_no_hexes_is_rejected()
    {
        var (g, _, b, _) = Halted();
        RejectedUnchanged(g, Further(g, b), g.ComputeHash(), "at least one hex");
    }

    [Fact]
    public void CRD_031_the_brigade_does_not_move_until_the_player_orders_it()
    {
        var (g, _, b, _) = Halted();
        Assert.True(g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "alpha")).Accepted);
        Assert.Equal(At(6, 3), b.Position);
        Assert.Equal(2, b.MarchHexesLeftIn(g.TurnNumber));
    }

    [Fact]
    public void CRD_031_the_further_order_is_accepted_after_other_commands_in_the_same_turn()
    {
        var (g, _, b, _) = Halted();
        Assert.True(g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "alpha")).Accepted);
        Assert.True(g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, Row(5))).Accepted);

        var result = Further(g, b, (4, 3), (3, 3));

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(3, 3), b.Position);
    }

    [Fact]
    public void CRD_031_the_unspent_hexes_are_gone_once_the_players_turn_ends()
    {
        var (g, _, b, _) = Halted();
        EndTurn(g);
        Assert.DoesNotContain("march=", g.CanonicalText());
        EndTurn(g);
        Assert.Equal(b.Faction, g.ActiveFaction);
        RejectedUnchanged(g, Further(g, b, (5, 3)), g.ComputeHash(), "no unspent");
    }

    [Fact]
    public void CRD_031_P_CRD_06_the_unspent_hexes_count_from_the_cards_distance_not_the_shorter_order()
    {
        var (g, _, b, _) = Setup(enemyColumn: 7);

        Assert.True(March(g, b, 6, 7).Accepted); // 2 ordered, 1 walked, P-CRD-06 = 3

        Assert.Equal(2, b.MarchHexesLeftIn(g.TurnNumber));
    }

    [Fact]
    public void CRD_031_a_later_halted_march_replaces_the_earlier_unspent_hexes()
    {
        var (g, f, b, enemy) = Setup(enemyColumn: 7);
        f._hand.Add("forcedMarch");
        Assert.True(March(g, b, 6, 7).Accepted); // 2 unspent
        var second = new Brigade(4, enemy.Faction, 40, At(3, 3), new List<Section> { new Section("infantry", 10) });
        g.AddBrigade(second);
        Assert.True(g.IsHidden(f.Id, second.Position));

        var result = March(g, b, 5, 4, 3); // 2 walked

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(4, 3), b.Position);
        Assert.Equal(1, b.MarchHexesLeftIn(g.TurnNumber));
    }

    [Fact]
    public void CRD_031_a_march_that_was_not_halted_leaves_no_unspent_hexes()
    {
        var (g, _, b, _) = Setup();
        Assert.True(March(g, b, 6).Accepted);
        RejectedUnchanged(g, Further(g, b, (5, 3)), g.ComputeHash(), "no unspent");
    }

    // CRD-031 (DEC-146): exactly one further order, so hexes it leaves over are lost.
    [Fact]
    public void CRD_031_one_further_order_that_is_not_halted_ends_the_march()
    {
        var (g, _, b, _) = Halted();
        Assert.True(Further(g, b, (5, 3)).Accepted);
        RejectedUnchanged(g, Further(g, b, (4, 3)), g.ComputeHash(), "no unspent");
    }

    [Fact]
    public void CRD_031_a_further_order_halted_by_another_unseen_enemy_keeps_the_hexes_still_unspent()
    {
        var (g, _, b, enemy) = Halted();
        var second = new Brigade(4, enemy.Faction, 40, At(4, 3), new List<Section> { new Section("infantry", 10) });
        g.AddBrigade(second);
        Assert.True(g.IsHidden(g.ActiveFaction!, second.Position));

        var result = Further(g, b, (5, 3), (4, 3));

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(5, 3), b.Position);
        Assert.Empty(g.Battles);
        Assert.Equal(1, b.MarchHexesLeftIn(g.TurnNumber));
    }

    [Fact]
    public void CRD_031_CRD_022_a_further_order_may_end_in_an_attack_that_uses_a_hex_and_no_sp()
    {
        var (g, _, b, enemy) = Halted();
        var sp = b.SP;

        var result = Further(g, b, (7, 3));

        Assert.True(result.Accepted, result.Reason);
        var battle = Assert.Single(g.Battles);
        Assert.Equal((b.Id, enemy.Id), (battle.AttackerId, battle.DefenderId));
        Assert.Equal(At(6, 3), b.Position);
        Assert.Equal(sp, b.SP);
    }

    [Fact]
    public void CRD_031_CRD_022_the_attacked_hex_counts_as_one_of_the_unspent_hexes()
    {
        var (g, _, b, _) = Setup(); // enemy at 8: halts at 7 with 1 unspent
        Assert.True(March(g, b, 6, 7, 8).Accepted);
        Assert.Equal(At(7, 3), b.Position);
        RejectedUnchanged(g, Further(g, b, (6, 3), (7, 3)), g.ComputeHash(), "1 unspent");
        Assert.True(Further(g, b, (8, 3)).Accepted);
        Assert.Single(g.Battles);
    }

    [Fact]
    public void CRD_031_CRD_022_the_further_hexes_do_not_count_toward_the_slow_cap()
    {
        var (g, _, b, _) = Halted(section: "thrall"); // the march's ordered path is not held to P-SUP-10 = 2
        var sp = b.SP;
        var result = Further(g, b, (5, 3), (4, 3));
        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(sp, b.SP);
        Assert.Equal(0, b.HexesMovedIn(g.TurnNumber));
    }

    [Fact]
    public void CRD_031_TRN_031_a_brigade_that_has_fought_cannot_use_its_unspent_hexes()
    {
        var (g, _, b, _) = Halted();
        b.FoughtTurn = g.TurnNumber;
        RejectedUnchanged(g, Further(g, b, (5, 3)), g.ComputeHash(), "TRN-031");
    }

    [Fact]
    public void CRD_031_only_the_owner_may_give_the_further_order()
    {
        var (g, _, b, enemy) = Halted();
        RejectedUnchanged(g, g.ApplyCommand(new ForcedMarchContinueCommand(g.ActiveFaction, enemy.Id, Row(8))), g.ComputeHash(), "There is no Brigade " + enemy.Id);
    }

    [Theory] // TRN-023, TRN-020: the march's path rules hold for the further order
    [InlineData(4, "not next to")]
    [InlineData(5, "TRN-020")]
    public void CRD_031_the_further_order_follows_the_marchs_path_rules(int column, string reason)
    {
        var (g, f, b, _) = Halted();
        if (column == 5) AddFriend(g, f, 5);
        RejectedUnchanged(g, Further(g, b, (column, 3)), g.ComputeHash(), reason);
    }

    // FOW-003: the verdict and the reason are the same with and without an unseen enemy on the further path.
    [Theory]
    [InlineData(new[] { 5, 4, 3, 2, 1 })] // too long
    [InlineData(new[] { 5, 4, 3, 2 })]    // ends on a friendly Brigade (TRN-020)
    public void CRD_031_FOW_003_a_further_order_is_rejected_the_same_with_and_without_an_unseen_enemy(int[] path)
    {
        var reasons = new List<string?>();
        foreach (var onPath in new[] { true, false })
        {
            var (g, f, b, enemy) = Setup(enemyColumn: 7, distance: 5);
            Assert.True(March(g, b, 6, 7).Accepted); // 4 unspent
            AddFriend(g, f, 2);
            var second = new Brigade(4, enemy.Faction, 40, At(4, onPath ? 3 : 7), new List<Section> { new Section("infantry", 10) });
            g.AddBrigade(second);
            Assert.True(g.IsHidden(f.Id, second.Position));
            var hash = g.ComputeHash();

            var result = g.ApplyCommand(new ForcedMarchContinueCommand(g.ActiveFaction, b.Id, Row(path)));

            Assert.False(result.Accepted);
            Assert.Equal(hash, g.ComputeHash());
            reasons.Add(result.Reason);
        }
        Assert.Equal(reasons[0], reasons[1]);
    }

    [Fact]
    public void CRD_031_DLV_013_TEC_008_the_further_order_is_a_command_that_survives_json_and_replays_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, b, _) = Halted();
        var command = new ForcedMarchContinueCommand(g.ActiveFaction, b.Id, Row(5, 4));
        Assert.Equal("{\"brigade\":" + b.Id + ",\"faction\":\"" + g.ActiveFaction + "\",\"path\":[[5,3],[4,3]],\"type\":\"continueForcedMarch\"}", registry.WriteCommand(command));
        Assert.True(g.ApplyCommand(command).Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        var (g2, _, _, _) = Setup(enemyColumn: 7);

        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);

        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }

    [Fact]
    public void CRD_031_TEC_008_the_unspent_hexes_are_part_of_the_pinned_state_hash()
    {
        // First computed independently in Python (scratchpad pin330.py): the base code's canonical text after the same march, with " march=1:2" added to the Brigade's line.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var (g, _, _, _) = Halted();
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("248d6f76cd6543f34e0ab6ce9931ee6e52deb51a94102a6400729be5fdd94978", g.ComputeHash());
    }
}
