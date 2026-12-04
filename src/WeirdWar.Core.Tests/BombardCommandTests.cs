using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// The HQ bombard command (BOM-001, BOM-003, BOM-007, BOM-012, BOM-013, BOM-024). No damage yet: a later Story adds it.
/// West HQ at column 0 of row 1 (sight 3), range 4, cost 2 SP, cooldown 1. Along a row, the column is the distance from it.
/// </summary>
public class BombardCommandTests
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

    private static void Rejected(GameState g, HexCoord target, string mentions, string shooter = "hq-west")
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = Fire(g, target, shooter);
        Assert.False(r.Accepted);
        Assert.Contains(mentions, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    [Fact]
    public void BOM_003_BOM_012_an_HQ_bombards_a_valid_target_within_range()
    {
        var g = Ready();
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal(1, g.Log.Count);
    }

    [Fact]
    public void BOM_003_a_target_at_the_range_is_accepted_and_one_farther_is_rejected()
    {
        var g = NewGame();
        Of(g, "west").Position = At(4, 0);              // a scout, so the targets are in view
        Of(g, "east").Position = At(5);
        Rejected(g, At(5), "range");
        Of(g, "east").Position = At(4);
        Assert.True(Fire(g, At(4)).Accepted);
    }

    [Fact]
    public void MAP_045_BOM_003_an_FOB_cannot_bombard()
    {
        var g = Ready();
        var st = Loc(g, "supply-1");
        st.Owner = "west";
        st.Upgraded = true;
        Rejected(g, At(3), "MAP-045", "supply-1");
    }

    [Fact]
    public void BOM_003_only_an_owned_HQ_shoots()
    {
        var g = Ready();
        Rejected(g, At(3), "no location", "nowhere");
        Rejected(g, At(3), "not owned", "hq-east");
    }

    [Fact]
    public void BOM_013_an_enemy_HQ_is_a_valid_target()
    {
        var p = Params.Replace("P-BOM-06 = 4", "P-BOM-06 = 13");
        var g = NewGame(p);
        Of(g, "east").Position = At(8);
        Of(g, "west").Position = At(12);
        Assert.True(Fire(g, At(13)).Accepted);
    }

    [Fact]
    public void BOM_013_an_enemy_FOB_is_a_valid_target()
    {
        var g = NewGame();
        var st = Loc(g, "supply-1");
        st.Owner = "east";
        st.Upgraded = true;
        Assert.True(Fire(g, At(2)).Accepted);
    }

    [Theory]
    [InlineData("supply-1")]    // own FOB
    [InlineData("hq-west")]     // own HQ
    public void BOM_029_an_own_base_with_an_enemy_Brigade_on_it_is_rejected_with_no_SP_spent_or_cooldown(string id)
    {
        var g = NewGame();
        var own = Loc(g, id);
        own.Owner = "west";
        if (id == "supply-1") own.Upgraded = true;
        Of(g, "west").Position = At(4, 0);
        Of(g, "east").Position = own.Position;
        var reserve = Side(g, "west").Reserve;
        Rejected(g, own.Position, "BOM-029");
        Assert.Equal(reserve, Side(g, "west").Reserve);
        Assert.Equal(0, Loc(g, "hq-west").BombardReadyTurn);
    }

    [Fact]
    public void BOM_029_a_hex_holding_an_own_Brigade_is_rejected()
    {
        var g = NewGame();
        Of(g, "west").Position = At(3);
        Rejected(g, At(3), "BOM-029");
    }

    [Fact]
    public void BOM_029_the_shooting_HQs_own_hex_is_rejected()
    {
        var g = NewGame();
        Of(g, "west").Position = At(4, 0);
        Rejected(g, At(0), "BOM-029");
    }

    [Theory]
    [InlineData("supply-1")]
    [InlineData("command-1")]
    [InlineData("major-1")]
    public void BOM_029_an_own_ST_with_no_own_Brigade_is_rejected_though_an_enemy_Brigade_is_on_it(string id)
    {
        var g = NewGame();
        var st = Loc(g, id);
        st.Owner = "west";
        Of(g, "east").Position = st.Position;
        Rejected(g, st.Position, "BOM-029");
    }

    [Theory]
    [InlineData("supply-1")]
    [InlineData("command-1")]
    [InlineData("major-1")]
    public void BOM_013_a_Supply_Command_or_Major_ST_is_not_a_target_even_when_the_enemy_owns_it(string id)
    {
        var g = NewGame();
        var st = Loc(g, id);
        st.Owner = "east";
        Rejected(g, st.Position, "BOM-013");
    }

    [Fact]
    public void BOM_013_an_enemy_Brigade_on_an_ST_is_a_valid_target()
    {
        var g = NewGame();
        Of(g, "east").Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
    }

    [Fact]
    public void BOM_007_a_target_outside_the_Faction_view_is_rejected_and_Recon_reveals_it()
    {
        var g = NewGame();
        Of(g, "east").Position = At(4);                 // in range, beyond the HQ's sight of 3
        Rejected(g, At(4), "BOM-007");
        g.AddReconReveal("east", At(4));                // the enemy's Recon shows the shooter nothing
        Rejected(g, At(4), "BOM-007");
        g.AddReconReveal("west", At(4));
        Assert.True(Fire(g, At(4)).Accepted);
    }

    [Fact]
    public void BOM_007_a_hex_out_of_view_is_rejected_the_same_way_whether_or_not_it_holds_a_target()
    {
        var g = NewGame();
        Of(g, "east").Position = At(4);
        var occupied = Fire(g, At(4)).Reason;
        Of(g, "east").Position = At(9);
        Assert.Equal(occupied, Fire(g, At(4)).Reason);
    }

    [Fact]
    public void BOM_024_BOM_012_the_cost_is_taken_from_the_reserve_and_a_short_reserve_is_rejected()
    {
        var g = Ready();
        Side(g, "west").Reserve = 1;
        Rejected(g, At(3), "BOM-024");
        Assert.Equal(1, Side(g, "west").Reserve);
        Side(g, "west").Reserve = 2;
        var brigadeSp = Of(g, "west").SP;
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Equal(0, Side(g, "west").Reserve);
        Assert.Equal(brigadeSp, Of(g, "west").SP);
    }

    [Fact]
    public void BOM_012_P_BOM_04_the_HQ_waits_one_of_its_turns_before_firing_again()
    {
        var g = Ready();
        Assert.True(Fire(g, At(3)).Accepted);
        Rejected(g, At(3), "BOM-012");                  // once per turn
        EndTurn(g); EndTurn(g);                         // the owner's next turn
        Rejected(g, At(3), "BOM-012");
        EndTurn(g); EndTurn(g);                         // the one after that
        Assert.True(Fire(g, At(3)).Accepted);
    }

    [Fact]
    public void DLV_013_only_the_active_Faction_may_bombard()
    {
        var g = Ready();
        var before = g.ComputeHash();
        var r = g.ApplyCommand(new BombardCommand("east", "hq-east", At(0)));
        Assert.False(r.Accepted);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(0, g.Log.Count);
    }

    [Fact]
    public void BOM_002_BOM_006_BOM_020_it_resolves_at_once_with_no_battle_and_no_return_fire()
    {
        var g = Ready();
        var west = string.Join(",", Of(g, "west").Sections.Select(s => s.Health));
        var east = Of(g, "east");
        var sp = east.SP;
        var reserve = Side(g, "east").Reserve;
        Assert.True(Fire(g, At(3)).Accepted);
        Assert.Empty(g.Battles);
        Assert.Equal(west, string.Join(",", Of(g, "west").Sections.Select(s => s.Health)));
        Assert.Equal(40, Loc(g, "hq-west").Health);
        Assert.Equal(sp, east.SP);
        Assert.Equal(reserve, Side(g, "east").Reserve);
        Assert.Equal(At(3), east.Position);
    }

    [Fact]
    public void BOM_012_TEC_008_the_cooldown_is_in_the_hash_and_the_log_replays_to_the_same_hash()
    {
        var g = NewGame(map: NearMapJson);
        var shooter = g.ActiveFaction!;
        var enemy = shooter == "west" ? "east" : "west";
        Assert.True(Fire(g, Loc(g, "hq-" + enemy).Position, "hq-" + shooter).Accepted);
        Assert.Contains("location=hq-" + shooter + " owner=" + shooter + " reload=5\n", g.CanonicalText());
        EndTurn(g); EndTurn(g);

        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(7, g.Log)).Log;
        Assert.Equal(g.Log.Entries[0].Command, log.Entries[0].Command);
        var replayed = StartedGame.Replay(7, log, MapImporter.Parse(NearMapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void DLV_014_the_cost_and_range_follow_the_data()
    {
        var g = NewGame(Params.Replace("P-BOM-03 = hq=2", "P-BOM-03 = hq=3").Replace("P-BOM-06 = 4", "P-BOM-06 = 2"));
        Of(g, "east").Position = At(3);
        Rejected(g, At(3), "range");
        Of(g, "east").Position = At(2);
        Assert.True(Fire(g, At(2)).Accepted);
        Assert.Equal(Side(NewGame(), "west").Reserve - 3, Side(g, "west").Reserve);
    }

    [Theory]
    [InlineData("P-BOM-01 = fieldgun=5")]
    [InlineData("P-BOM-03 = hq=2 fieldgun=2")]
    [InlineData("P-BOM-04 = 1")]
    [InlineData("P-BOM-06 = 4")]
    public void DLV_014_a_missing_value_fails_at_game_start(string line)
    {
        var e = Assert.Throws<MissingParameterException>(() => NewGame(Params.Replace("\n" + line, "")));
        Assert.Contains(line.Substring(0, 8), e.Message);
    }

    [Theory]
    [InlineData("P-BOM-03 = hq=2", "P-BOM-03 = hq=0")]
    [InlineData("P-BOM-04 = 1", "P-BOM-04 = 0")]
    [InlineData("P-BOM-06 = 4", "P-BOM-06 = 0")]
    public void DLV_014_a_value_below_one_fails_at_game_start(string line, string bad) =>
        Assert.Throws<ParameterFormatException>(() => NewGame(Params.Replace(line, bad)));

    [Fact]
    public void DLV_014_the_shipped_values_are_marked_by_their_status()
    {
        var shipped = ParameterTable.LoadShipped();
        Assert.True(shipped.IsPlaceholder("P-BOM-03"));
        Assert.False(shipped.IsPlaceholder("P-BOM-04"));
        Assert.Equal(1, shipped.GetInt("P-BOM-04"));
        Assert.True(shipped.IsPlaceholder("P-BOM-06"));
    }
}
