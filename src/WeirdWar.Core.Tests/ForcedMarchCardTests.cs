using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ForcedMarchCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private static string MapJson(string section, bool rivers = false) =>
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{\"mountain\":[[5,2]]" + (rivers ? ",\"river\":[[6,3],[5,4]]" : "") + "}," +
        (rivers ? "\"bridges\":[[6,3]]," : "") + "\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"" + section + "\",\"" + section + "\",\"" + section + "\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"" + section + "\",\"" + section + "\",\"" + section + "\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"forcedMarch\":{\"name\":\"Forced march\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private static string Params(int distance = 3) =>
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = " + distance;

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    // The active Faction's Brigade stands at offset (5,3), far from the enemy at its HQ. The mountain is at (5,2).
    private static (GameState g, FactionState f, Brigade b, Brigade enemy) Setup(int distance = 3, string section = "infantry", int cp = 5, bool rivers = false)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson(section, rivers)), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params(distance)), CardTable.Parse(CardsJson));
        var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
        f._hand.Clear();
        f._hand.AddRange(new[] { "forcedMarch", "alpha" });
        f.Cp = cp;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        b.Position = At(5, 3);
        return (g, f, b, g.Brigades.First(x => x.Faction != f.Id));
    }

    private static CommandResult Play(GameState g, Brigade b, string path) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "forcedMarch", b.Id + " " + path));

    // TRN-041: puts the enemy in the active Faction's view, so the order treats it as seen.
    private static void See(GameState g, Brigade enemy) => g.AddReconReveal(g.ActiveFaction!, enemy.Position);

    private static void AssertRejected(GameState g, CommandResult r, string hash)
    {
        Assert.False(r.Accepted);
        Assert.False(string.IsNullOrEmpty(r.Reason));
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void CRD_022_P_CRD_06_the_card_moves_a_brigade_up_to_3_hexes_in_one_move_for_no_sp()
    {
        var (g, f, b, _) = Setup();
        var sp = b.SP;
        Assert.True(Play(g, b, "6,3 7,3 8,3").Accepted);
        Assert.Equal(At(8, 3), b.Position);
        Assert.Equal(sp, b.SP);
        Assert.Equal(4, f.Cp);
        Assert.DoesNotContain("forcedMarch", f.Hand);
        Assert.Contains("forcedMarch", f.Discard);
    }

    [Theory]
    [InlineData("6,3")]
    [InlineData("6,3 7,3")]
    public void CRD_022_a_shorter_path_than_the_most_is_allowed(string path)
    {
        var (g, _, b, _) = Setup();
        Assert.True(Play(g, b, path).Accepted);
        Assert.Equal(path.Split(' ').Length, b.Position.DistanceTo(At(5, 3)));
    }

    [Fact]
    public void CRD_022_P_CRD_06_with_the_parameter_at_2_the_card_moves_up_to_2_hexes()
    {
        var (g, _, b, _) = Setup(distance: 2);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, "6,3 7,3 8,3"), hash);
        Assert.True(Play(g, b, "6,3 7,3").Accepted);
        Assert.Equal(At(7, 3), b.Position);
    }

    [Theory]
    [InlineData(7, 4)] // next to the second hex of the path
    [InlineData(6, 4)] // next to the first hex
    [InlineData(8, 4)] // next to the last hex
    public void CRD_022_TRN_003_a_path_that_passes_or_ends_next_to_an_enemy_is_accepted_and_starts_no_battle(int c, int r)
    {
        var (g, _, b, enemy) = Setup();
        enemy.Position = At(c, r);

        var result = Play(g, b, "6,3 7,3 8,3");

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(8, 3), b.Position);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void CRD_022_TRN_023_a_hex_held_by_an_enemy_blocks_the_path()
    {
        var (g, _, b, enemy) = Setup();
        enemy.Position = At(7, 3);
        See(g, enemy);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, "6,3 7,3 8,3"), hash);
    }

    [Theory]
    [InlineData("6,3", 5, 3)]
    [InlineData("6,3 7,3 8,3", 7, 3)]
    public void CRD_022_TRN_008_a_march_whose_last_hex_holds_an_enemy_walks_to_the_hex_before_it_and_attacks_for_no_sp(string path, int c, int r)
    {
        var (g, f, b, enemy) = Setup();
        var last = path.Split(' ')[^1].Split(',');
        var target = At(int.Parse(last[0]), int.Parse(last[1]));
        enemy.Position = target;
        See(g, enemy);
        var sp = b.SP;

        var result = Play(g, b, path);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(c, r), b.Position);
        Assert.Equal(target, enemy.Position);
        var battle = Assert.Single(g.Battles);
        Assert.Equal((b.Id, enemy.Id), (battle.AttackerId, battle.DefenderId));
        Assert.Equal(sp, b.SP);
        Assert.Contains("forcedMarch", f.Discard);
    }

    [Fact]
    public void CRD_022_a_brigade_with_0_sp_may_attack_with_the_card_and_keeps_its_limp()
    {
        var (g, _, b, enemy) = Setup();
        b.SP = 0;
        enemy.Position = At(6, 3);

        Assert.True(Play(g, b, "6,3").Accepted);

        Assert.Single(g.Battles);
        Assert.Equal(0, b.SP);
        Assert.Equal(0, b.LimpTurn);
    }

    [Fact]
    public void CRD_022_P_SUP_10_the_march_attack_does_not_count_toward_the_slow_cap()
    {
        var (g, _, b, enemy) = Setup(section: "thrall");
        b.MovedTurn = g.TurnNumber;
        b.MovedHexes = 2; // at the cap
        enemy.Position = At(7, 3);
        See(g, enemy);

        Assert.True(Play(g, b, "6,3 7,3").Accepted);

        Assert.Single(g.Battles);
        Assert.Equal(2, b.HexesMovedIn(g.TurnNumber));
    }

    [Theory]
    [InlineData(3, "6,3 7,3 8,3 9,3", 9)]
    [InlineData(2, "6,3 7,3 8,3", 8)]
    public void CRD_022_P_CRD_06_an_attack_that_needs_more_than_the_most_hexes_is_rejected(int most, string path, int enemyColumn)
    {
        var (g, _, b, enemy) = Setup(distance: most);
        enemy.Position = At(enemyColumn, 3);
        var hash = g.ComputeHash();

        var result = Play(g, b, path);

        AssertRejected(g, result, hash);
        Assert.Contains("P-CRD-06", result.Reason);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void CRD_022_TRN_008_an_attack_from_a_friendly_held_hex_is_rejected()
    {
        var (g, f, b, enemy) = Setup();
        g.AddBrigade(new Brigade(3, f.Id, 40, At(6, 3), new List<Section> { new Section("infantry", 10) }));
        enemy.Position = At(7, 3);
        var hash = g.ComputeHash();

        var result = Play(g, b, "6,3 7,3");

        AssertRejected(g, result, hash);
        Assert.Contains("TRN-008", result.Reason);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void CRD_022_TEC_008_replaying_a_march_attack_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, _, b, enemy) = Setup();
        enemy.Position = At(7, 3);
        See(g, enemy);
        Assert.True(Play(g, b, "6,3 7,3").Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        var (g2, _, _, enemy2) = Setup();
        enemy2.Position = At(7, 3);
        See(g2, enemy2);

        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);

        Assert.Single(g2.Battles);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }

    [Fact]
    public void CRD_022_TRN_020_a_path_may_pass_a_friendly_brigade_but_not_end_on_one()
    {
        var (g, f, b, _) = Setup();
        // A second Brigade of the same Faction on the second hex.
        g.AddBrigade(new Brigade(3, f.Id, 40, At(7, 3), new List<Section> { new Section("infantry", 10) }));
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, "6,3 7,3"), hash);
        Assert.True(Play(g, b, "6,3 7,3 8,3").Accepted);
        Assert.Equal(At(8, 3), b.Position);
    }

    [Theory]
    [InlineData("5,2")]       // mountain (TRN-024)
    [InlineData("7,3")]       // not next to the Brigade
    [InlineData("6,3 8,3")]   // a gap in the path
    [InlineData("6,3 7,3 8,3 9,3")] // more than P-CRD-06
    public void CRD_022_TRN_023_a_path_that_is_not_adjacent_hex_by_hex_or_enters_impassable_terrain_is_rejected(string path)
    {
        var (g, _, b, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, path), hash);
    }

    [Fact]
    public void CRD_022_TRN_024_MAP_054_a_path_over_a_bridged_river_hex_is_accepted()
    {
        var (g, _, b, _) = Setup(rivers: true);
        Assert.True(Play(g, b, "6,3 7,3").Accepted);
        Assert.Equal(At(7, 3), b.Position);
    }

    [Fact]
    public void CRD_022_TRN_024_a_path_over_an_unbridged_river_hex_is_rejected_and_the_hash_is_unchanged()
    {
        var (g, _, b, _) = Setup(rivers: true);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, "5,4"), hash);
        Assert.Equal(At(5, 3), b.Position);
    }

    [Fact]
    public void CRD_022_TRN_023_a_path_off_the_map_edge_is_rejected()
    {
        var (g, _, b, _) = Setup();
        b.Position = At(11, 3);
        var hash = g.ComputeHash();
        AssertRejected(g, Play(g, b, "12,3"), hash);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{0}")]
    [InlineData("{0} abc")]
    [InlineData("{0} 6")]
    [InlineData("{0} 6,3,1")]
    [InlineData("{0} -6,3")]
    [InlineData("{0} 6,3  7,3")]
    [InlineData("{0} 99999999999,3")]
    [InlineData("99 6,3")]
    public void CRD_022_a_bad_target_is_rejected_and_the_state_is_unchanged(string target)
    {
        var (g, f, b, _) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, g.ApplyCommand(new PlayCardCommand(f.Id, "forcedMarch", target.Replace("{0}", b.Id.ToString()))), hash);
    }

    [Fact]
    public void CRD_022_the_card_cannot_move_an_enemy_brigade()
    {
        var (g, f, _, enemy) = Setup();
        var hash = g.ComputeHash();
        AssertRejected(g, g.ApplyCommand(new PlayCardCommand(f.Id, "forcedMarch", enemy.Id + " " + enemy.Position.ToOffset().Column + "," + (enemy.Position.ToOffset().Row + 1))), hash);
    }

    [Fact]
    public void CRD_022_P_SUP_10_the_hexes_do_not_count_toward_the_slow_cap_for_later_moves_this_turn()
    {
        var (g, _, b, _) = Setup(section: "thrall");
        // 3 hexes is more than the cap (2), yet the Card allows it and adds nothing to the hexes moved this turn.
        Assert.True(Play(g, b, "6,3 7,3 8,3").Accepted);
        Assert.Equal(0, b.HexesMovedIn(g.TurnNumber));
        Assert.True(g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, new[] { At(9, 3), At(10, 3) })).Accepted);
        Assert.Equal(2, b.HexesMovedIn(g.TurnNumber));
    }

    [Fact]
    public void TAG_010_CRD_022_a_slow_brigade_at_the_cap_is_still_moved_by_the_card()
    {
        var (g, _, b, _) = Setup(section: "thrall");
        b.MovedTurn = g.TurnNumber;
        b.MovedHexes = 2;
        var hash = g.ComputeHash();
        // The cap is reached: an ordinary move is rejected.
        AssertRejected(g, g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, new[] { At(6, 3) })), hash);
        Assert.True(Play(g, b, "6,3 7,3 8,3").Accepted);
        Assert.Equal(At(8, 3), b.Position);
        Assert.Equal(2, b.HexesMovedIn(g.TurnNumber));
    }

    [Fact]
    public void BIN_014_CRD_022_the_card_cannot_be_played_while_a_battle_is_unsettled()
    {
        var (g, f, b, enemy) = Setup();
        g.StartBattle(b.Id, enemy.Id);
        var hash = g.ComputeHash();
        var result = Play(g, b, "6,3");
        AssertRejected(g, result, hash);
        Assert.Contains("BIN-014", result.Reason);
        Assert.Contains("forcedMarch", f.Hand);
    }

    [Fact]
    public void CRD_001_CRD_022_not_enough_cp_is_rejected_and_the_brigade_has_not_moved()
    {
        var (g, _, b, _) = Setup(cp: 0);
        var (hash, pos) = (g.ComputeHash(), b.Position);
        AssertRejected(g, Play(g, b, "6,3"), hash);
        Assert.Equal(pos, b.Position);
    }

    [Fact]
    public void CRD_022_P_CRD_06_the_shipped_data_has_the_card_with_an_effect_and_the_decided_distance()
    {
        Assert.True(CardTable.LoadShipped().TryGet("forcedMarch", out var card));
        Assert.NotNull(card.Effect);
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(3, shipped.GetInt("P-CRD-06"));
        Assert.False(shipped.IsPlaceholder("P-CRD-06"));
    }

    [Fact]
    public void CRD_022_TEC_008_replay_from_the_command_log_of_a_game_with_a_forced_march_play_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var (g, f, b, _) = Setup();
        Assert.True(Play(g, b, "6,3 7,3 8,3").Accepted);
        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        Assert.Contains(run.Log.Entries, e => e.Command is PlayCardCommand p && p.Target == b.Id + " 6,3 7,3 8,3");
        // The test set the start position and hand outside commands, so replay the same set-up and then the logged commands.
        var (g2, _, _, _) = Setup();
        foreach (var e in run.Log.Entries) Assert.True(g2.ApplyCommand(e.Command).Accepted);
        Assert.Equal(g.ComputeHash(), g2.ComputeHash());
    }
}
