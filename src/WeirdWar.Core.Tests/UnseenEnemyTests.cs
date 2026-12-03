using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>A path into an enemy the player cannot see (TRN-041, CRD-031), and Forced march spotting (FOW-013).</summary>
public class UnseenEnemyTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"slow\":true}}}";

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
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-03 = 2\nP-BOM-02 = 6\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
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
}
