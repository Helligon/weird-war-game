using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// Bombardment damage to a Brigade (BOM-014, BOM-015 health part, BOM-017, BRG-041), and to HQs, FOBs and the
/// Brigades on them (BOM-016, BOM-019, BOM-025, BOM-026). Test values: 6 damage, a quarter off on an ST
/// and another quarter off on a Major ST.
/// </summary>
public class BombardDamageTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string Setup =
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[2,0]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[2,2]}]," + Setup;

    /// <summary>The two HQs are 3 apart, so each sees the other: used for replay, where the state is only changed by commands.</summary>
    private const string NearMapJson =
        "{\"version\":1,\"width\":4,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," + Setup;

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame(string parameters = Params, string map = MapJson)
    {
        var g = StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));
        if (map == MapJson) g.ActiveFaction = "west";
        return g;
    }

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);
    private static FactionState Side(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);

    private static CommandResult Fire(GameState g, HexCoord target, string shooter = "hq-west") =>
        g.ApplyCommand(new BombardCommand(g.ActiveFaction, shooter, target));

    /// <summary>A game in which the enemy Brigade stands 3 from the west HQ, in its sight.</summary>
    private static GameState Ready(string parameters = Params)
    {
        var g = NewGame(parameters);
        Of(g, "east").Position = At(3);
        return g;
    }

    private static string With(string id, string value, string parameters = Params) =>
        System.Text.RegularExpressions.Regex.Replace(parameters, id + " = [^\n]*", id + " = " + value);

    private static string Healths(Brigade b) => string.Join(",", b.Sections.Select(s => s.Health));

    private static void Damaged(Brigade b, params int[] healths)
    {
        for (var i = 0; i < healths.Length; i++) b.Sections[i].Health = healths[i];
    }

    [Fact]
    public void BOM_015_a_Brigade_in_an_open_hex_loses_the_P_BOM_02_damage()
    {
        var g = Ready();
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
        Assert.Equal("10,10,10", Healths(Of(g, "west")));
    }

    [Fact]
    public void BRG_041_damage_9_over_3_Sections_takes_3_from_each()
    {
        var g = Ready(With("P-BOM-02", "damage=9 morale=10 fieldgun=4"));
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal("7,7,7", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_the_leftover_point_goes_to_the_least_damaged_Section_ties_by_Section_order()
    {
        var g = Ready(With("P-BOM-02", "damage=4 morale=10 fieldgun=4"));
        Damaged(Of(g, "east"), 10, 8, 10);
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal("8,7,9", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_the_least_damaged_Section_is_chosen_over_an_earlier_more_damaged_one()
    {
        var g = Ready(With("P-BOM-02", "damage=4 morale=10 fieldgun=4"));
        Damaged(Of(g, "east"), 8, 9, 10);
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal("7,8,8", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_two_leftover_points_go_one_each_in_Section_order()
    {
        var g = Ready(With("P-BOM-02", "damage=5 morale=10 fieldgun=4"));
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal("8,8,9", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_points_a_Section_cannot_take_pass_to_the_next_least_damaged_and_BOM_017_a_Section_at_0_is_removed()
    {
        var g = Ready(With("P-BOM-02", "damage=9 morale=10 fieldgun=4"));
        Damaged(Of(g, "east"), 1, 10, 9);
        Assert.True(Fire(g, At(3)).Accepted);
        // Shares of 3: the first takes 1, leaving 2 over, given one each to the second (least damaged) and the third.
        Assert.Equal("6,5", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_points_left_over_are_passed_on_for_as_many_rounds_as_it_takes()
    {
        var g = Ready(With("P-BOM-02", "damage=9 morale=10 fieldgun=4"));
        Damaged(Of(g, "east"), 1, 1, 10);
        Assert.True(Fire(g, At(3)).Accepted);
        // Shares take 1, 1 and 3, leaving 4 over: only the last Section has health left, so it takes them one round at a time.
        Assert.Equal("3", Healths(Of(g, "east")));
    }

    [Fact]
    public void BRG_041_TEC_008_the_same_state_bombarded_twice_gives_the_same_result_with_no_random_draw()
    {
        var a = Ready(With("P-BOM-02", "damage=5 morale=10 fieldgun=4"));
        var b = Ready(With("P-BOM-02", "damage=5 morale=10 fieldgun=4"));
        var position = a.Random.Position;
        var before = a.ComputeHash();
        Assert.True(Fire(a, At(3)).Accepted);
        Assert.True(Fire(b, At(3)).Accepted);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        Assert.Equal(position, a.Random.Position);
        Assert.NotEqual(before, a.ComputeHash());
        Assert.Contains("sections=infantry:8,infantry:8,infantry:9", a.CanonicalText());
    }

    // 6 damage with a quarter off is 4.5, rounded down to 4; a second quarter off on a Major ST is 3.375, rounded down to 3.
    [Theory]
    [InlineData(2, 1, "8,9,9")]     // Supply ST: 4
    [InlineData(2, 0, "8,9,9")]     // Command ST: 4
    [InlineData(2, 2, "9,9,9")]     // Major ST: 3
    public void BOM_014_MAP_029_a_Brigade_on_an_ST_takes_less_and_on_a_Major_ST_less_still(int column, int row, string expected)
    {
        var g = NewGame();
        Of(g, "east").Position = At(column, row);
        Assert.True(Fire(g, At(column, row)).Accepted);
        Assert.Equal(expected, Healths(Of(g, "east")));
    }

    [Fact]
    public void BOM_014_MAP_029_P_BOM_05_P_MAP_07_the_reductions_follow_the_data()
    {
        var p = With("P-MAP-07", "0.5", With("P-BOM-05", "0.5", With("P-BOM-02", "damage=12 morale=10 fieldgun=4")));
        var g = NewGame(p);
        Of(g, "east").Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
        g = NewGame(p);
        Of(g, "east").Position = At(2, 2);
        Assert.True(Fire(g, At(2, 2)).Accepted);
        Assert.Equal("9,9,9", Healths(Of(g, "east")));
    }

    [Theory]
    [InlineData("30")]
    [InlineData("100")]
    public void BOM_017_BRG_023_damage_of_the_total_health_or_more_wipes_the_Brigade_out_and_frees_its_hex(string damage)
    {
        var g = Ready(With("P-BOM-02", "damage=" + damage + " morale=10 fieldgun=4"));
        var east = Of(g, "east");
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.DoesNotContain(g.Brigades, b => b.Id == east.Id || b.Position.Equals(At(3)));
    }

    [Fact]
    public void BOM_017_UPK_004_the_officer_of_a_wiped_out_Brigade_is_wounded()
    {
        var g = NewGame(With("P-BOM-02", "damage=30 morale=10 fieldgun=4"));
        g.AddBrigade(new Brigade(g.TakeBrigadeId(), "east", 0, At(3), new List<Section> { new Section("infantry", 10) }, "haig"));
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Contains("haig", g.Officers.Wounded("east"));
    }

    /// <summary>An enemy FOB 2 from the west HQ, with the enemy Brigade moved off or onto it by the caller.</summary>
    private static LocationState EnemyFob(GameState g)
    {
        var fob = Loc(g, "supply-1");
        fob.Owner = "east";
        fob.Upgraded = true;
        fob.Health = 20;
        return fob;
    }

    [Fact]
    public void BOM_016_BOM_025_a_bombarded_FOB_takes_the_full_P_BOM_02_damage()
    {
        var g = NewGame();
        var fob = EnemyFob(g);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(14, fob.Health);
    }

    [Fact]
    public void BOM_016_BOM_025_a_bombarded_HQ_takes_the_full_P_BOM_02_damage()
    {
        var g = NewGame(map: NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        Of(g, enemy).Position = At(1, 0);
        Assert.True(Fire(g, Loc(g, "hq-" + enemy).Position, "hq-" + shooter).Accepted);
        Assert.Equal(34, Loc(g, "hq-" + enemy).Health);
        Assert.Equal(40, Loc(g, "hq-" + shooter).Health);
        Assert.Equal("10,10,10", Healths(Of(g, enemy)));
    }

    [Fact]
    public void BOM_016_MAP_009_MAP_010_an_FOB_bombarded_to_0_is_levelled_and_the_bombarding_Faction_gets_the_bonus()
    {
        var g = NewGame();
        var fob = EnemyFob(g);
        fob.Health = 6;
        var west = Side(g, "west");
        var (reserve, cp, eastReserve) = (west.Reserve, west.Cp, Side(g, "east").Reserve);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Owner);
        // 2 SP for the shot; the bonus is half of sp=5 cp=1, rounded up.
        Assert.Equal(reserve - 2 + 3, west.Reserve);
        Assert.Equal(cp + 1, west.Cp);
        Assert.Equal(eastReserve, Side(g, "east").Reserve);
    }

    [Fact]
    public void BOM_016_MAP_004_an_HQ_bombarded_to_0_loses_its_owner_the_game()
    {
        var g = NewGame(map: NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        var hq = Loc(g, "hq-" + enemy);
        hq.Health = 6;
        Assert.True(Fire(g, hq.Position, "hq-" + shooter).Accepted);
        Assert.Equal(0, hq.Health);
        Assert.Equal(shooter, g.Winner);
        Assert.True(g.IsGameOver);
    }

    [Fact]
    public void BOM_019_BOM_026_BOM_025_one_bombardment_hits_an_FOB_in_full_and_the_Brigade_on_it_reduced_as_on_an_ST()
    {
        var g = NewGame();
        var fob = EnemyFob(g);
        Of(g, "east").Position = At(2);
        var reserve = Side(g, "west").Reserve;
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(14, fob.Health);
        Assert.Equal("8,9,9", Healths(Of(g, "east")));   // 6 less a quarter, rounded down: 4
        Assert.Equal(reserve - 2, Side(g, "west").Reserve);
        Assert.Equal(1, g.Log.Count);
    }

    [Fact]
    public void BOM_025_BOM_014_the_reduction_on_a_base_follows_P_BOM_05_and_takes_no_Major_ST_share()
    {
        var g = NewGame(With("P-MAP-07", "0.9", With("P-BOM-05", "0.5", With("P-BOM-02", "damage=12 morale=10 fieldgun=4"))));
        var fob = EnemyFob(g);
        Of(g, "east").Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(8, fob.Health);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
    }

    [Fact]
    public void BOM_019_BOM_025_BRG_041_a_Brigade_on_a_base_may_be_wiped_out_and_an_FOB_levelled_by_the_same_bombardment()
    {
        var g = NewGame(With("P-BOM-02", "damage=100 morale=10 fieldgun=4"));
        var fob = EnemyFob(g);
        var east = Of(g, "east");
        east.Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.DoesNotContain(g.Brigades, b => b.Id == east.Id);
        Assert.Equal(LocationType.Supply, fob.Type);
    }

    [Fact]
    public void BOM_026_TEC_008_TEC_019_an_HQ_and_the_Brigade_on_it_stay_whole_and_replay_to_the_same_hash()
    {
        var g = NewGame(map: NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        var hq = Loc(g, "hq-" + enemy);   // the starting Brigade stands on its own HQ
        Assert.True(Fire(g, hq.Position, "hq-" + shooter).Accepted);
        Assert.Equal(34, hq.Health);
        Assert.Equal("8,9,9", Healths(Of(g, enemy)));

        var replayed = StartedGame.Replay(7, g.Log, MapImporter.Parse(NearMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void BOM_015_TEC_008_the_damage_replays_to_the_same_hash()
    {
        var g = NewGame(map: NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        // The enemy HQ hex holds its Brigade, so step it off the base first, by command.
        Assert.True(g.ApplyCommand(new EndTurnCommand(shooter)).Accepted);
        var target = HexCoord.FromOffset(enemy == "east" ? 2 : 1, 1);
        var moved = g.ApplyCommand(new MoveBrigadeCommand(enemy, Of(g, enemy).Id, new[] { target }));
        Assert.True(moved.Accepted, moved.Reason);
        Assert.True(g.ApplyCommand(new EndTurnCommand(enemy)).Accepted);
        Assert.True(Fire(g, target, "hq-" + shooter).Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, enemy)));

        var replayed = StartedGame.Replay(7, g.Log, MapImporter.Parse(NearMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Theory]
    [InlineData("P-BOM-02")]
    [InlineData("P-BOM-05")]
    [InlineData("P-MAP-07")]
    public void DLV_014_a_missing_damage_value_fails_at_game_start(string id)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(Params, id + " = [^\n]*\n", "");
        Assert.Contains(id, Assert.Throws<MissingParameterException>(() => NewGame(text)).Message);
    }

    [Theory]
    [InlineData("P-BOM-02", "damage=0 morale=10 fieldgun=4")]
    [InlineData("P-BOM-02", "damage=1.5 morale=10 fieldgun=4")]
    [InlineData("P-BOM-02", "6")]
    [InlineData("P-BOM-02", "damage=6 morale=0 fieldgun=4")]
    [InlineData("P-BOM-02", "damage=6 morale=1.5 fieldgun=4")]
    [InlineData("P-BOM-02", "damage=6")]
    [InlineData("P-BOM-05", "0")]
    [InlineData("P-BOM-05", "1")]
    [InlineData("P-MAP-07", "0")]
    [InlineData("P-MAP-07", "1")]
    public void DLV_014_TEC_018_a_bad_damage_value_fails_at_game_start(string id, string value) =>
        Assert.Throws<ParameterFormatException>(() => NewGame(With(id, value)));

    [Theory]
    [InlineData("P-BOM-02")]
    [InlineData("P-BOM-05")]
    [InlineData("P-MAP-07")]
    public void DLV_014_the_shipped_damage_values_are_placeholders(string id) =>
        Assert.True(ParameterTable.LoadShipped().IsPlaceholder(id));

    [Fact]
    public void BOM_015_a_bombarded_Brigade_that_survives_loses_the_P_BOM_02_morale_and_keeps_the_loss()
    {
        var g = Ready();
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal(40, g.MoraleOf(Of(g, "east")));
        Assert.Equal(50, g.MoraleOf(Of(g, "west")));
        EndTurn(g);
        EndTurn(g);
        Assert.Equal(40, g.MoraleOf(Of(g, "east")));
    }

    [Theory]
    [InlineData("50", 0)]
    [InlineData("80", 0)]
    [InlineData("49", 1)]
    public void BOM_015_MOR_001_the_morale_fall_stops_at_0(string drop, int expected)
    {
        var g = Ready(With("P-BOM-02", "damage=6 morale=" + drop + " fieldgun=4"));
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal(expected, g.MoraleOf(Of(g, "east")));
    }

    // Supply ST, Command ST and Major ST; the damage differs between them, the morale fall does not.
    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 0)]
    [InlineData(2, 2)]
    public void BOM_027_the_morale_fall_is_not_reduced_on_an_ST_or_Major_ST(int column, int row)
    {
        var g = NewGame();
        Of(g, "east").Position = At(column, row);
        Assert.True(Fire(g, At(column, row)).Accepted);
        Assert.Equal(40, g.MoraleOf(Of(g, "east")));
    }

    [Fact]
    public void BOM_019_BOM_026_BOM_027_a_Brigade_on_a_bombarded_FOB_loses_the_full_morale()
    {
        var g = NewGame();
        EnemyFob(g);
        Of(g, "east").Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(40, g.MoraleOf(Of(g, "east")));
    }

    [Fact]
    public void BOM_026_BOM_027_DLV_014_TEC_008_the_fall_on_an_HQ_follows_the_data_and_replays_to_the_same_hash()
    {
        var p = With("P-BOM-02", "damage=6 morale=17 fieldgun=4");
        var g = NewGame(p, NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        Assert.True(Fire(g, Loc(g, "hq-" + enemy).Position, "hq-" + shooter).Accepted);
        Assert.Equal(33, g.MoraleOf(Of(g, enemy)));
        Assert.Contains("morale=33", g.CanonicalText());

        var replayed = StartedGame.Replay(7, g.Log, MapImporter.Parse(NearMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(p));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
}
