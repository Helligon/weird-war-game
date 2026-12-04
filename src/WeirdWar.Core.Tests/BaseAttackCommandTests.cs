using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// An HQ or FOB attacks an adjacent enemy Brigade (MAP-036, MAP-043, MAP-044, BRG-041). Test values: 6 damage.
/// </summary>
public class BaseAttackCommandTests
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

    private static string With(string id, string value) =>
        System.Text.RegularExpressions.Regex.Replace(Params, id + " = [^\n]*", id + " = " + value);

    private static string Healths(Brigade b) => string.Join(",", b.Sections.Select(s => s.Health));

    // West HQ at column 0 of row 1, so column 1 of that row is adjacent and column 2 is not.
    private static GameState Ready(string parameters = Params)
    {
        var g = NewGame(parameters);
        Of(g, "east").Position = At(1);
        return g;
    }

    private static CommandResult Attack(GameState g, int brigadeId, string from = "hq-west") =>
        g.ApplyCommand(new BaseAttackCommand(g.ActiveFaction, from, brigadeId));

    private static CommandResult Attack(GameState g) => Attack(g, Of(g, "east").Id);

    private static void Rejected(GameState g, int brigadeId, string mentions, string from = "hq-west")
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = Attack(g, brigadeId, from);
        Assert.False(r.Accepted);
        Assert.Contains(mentions, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static LocationState Fob(GameState g, string owner)
    {
        var st = Loc(g, "supply-1");
        st.Owner = owner;
        st.Upgraded = true;
        return st;
    }

    [Fact]
    public void MAP_036_MAP_006_an_HQ_attacks_an_adjacent_enemy_Brigade_for_the_P_BOM_02_damage()
    {
        var g = Ready();
        var r = Attack(g);
        Assert.True(r.Accepted, r.Reason);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
        Assert.Equal(1, g.Log.Count);
    }

    [Fact]
    public void MAP_036_MAP_006_an_FOB_attacks_an_adjacent_enemy_Brigade()
    {
        var g = Ready();
        Fob(g, "west");
        Of(g, "east").Position = At(3);
        Assert.True(Attack(g, Of(g, "east").Id, "supply-1").Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
    }

    [Theory]
    [InlineData(2, 0)]      // on a Command ST
    [InlineData(2, 2)]      // on a Major ST
    public void MAP_036_a_Brigade_on_an_ST_gets_no_defence_reduction(int column, int row)
    {
        var g = Ready();
        Fob(g, "west");
        Of(g, "east").Position = At(column, row);
        Assert.Equal(1, At(2).DistanceTo(At(column, row)));
        Assert.True(Attack(g, Of(g, "east").Id, "supply-1").Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]         // on the base's own hex: interim, not adjacent
    public void MAP_036_a_Brigade_that_is_not_adjacent_is_rejected(int column)
    {
        var g = Ready();
        Of(g, "east").Position = At(column);
        Rejected(g, Of(g, "east").Id, "adjacent");
    }

    [Fact]
    public void MAP_036_an_own_Brigade_or_an_unknown_Brigade_is_rejected()
    {
        var g = Ready();
        Of(g, "west").Position = At(1, 0);
        Rejected(g, Of(g, "west").Id, "enemy");
        Rejected(g, 999, "enemy");
    }

    [Fact]
    public void MAP_036_only_an_owned_HQ_or_FOB_attacks()
    {
        var g = Ready();
        var id = Of(g, "east").Id;
        Rejected(g, id, "no location", "nowhere");
        Rejected(g, id, "not owned", "hq-east");
        Loc(g, "supply-1").Owner = "west";          // a Supply ST that is not upgraded
        Rejected(g, id, "HQ or FOB", "supply-1");
    }

    [Fact]
    public void MAP_036_the_attack_costs_no_SP_starts_no_battle_and_the_base_takes_no_damage()
    {
        var g = Ready();
        var reserve = Side(g, "west").Reserve;
        var cp = Side(g, "west").Cp;
        var sp = g.Brigades.Select(b => b.SP).ToList();
        var health = Loc(g, "hq-west").Health;
        Assert.True(Attack(g).Accepted);
        Assert.Equal(reserve, Side(g, "west").Reserve);
        Assert.Equal(cp, Side(g, "west").Cp);
        Assert.Equal(sp, g.Brigades.Select(b => b.SP).ToList());
        Assert.Empty(g.Battles);
        Assert.Equal(health, Loc(g, "hq-west").Health);
        Assert.Equal("10,10,10", Healths(Of(g, "west")));
    }

    [Fact]
    public void BIN_014_MAP_036_a_base_cannot_attack_while_a_battle_is_unsettled()
    {
        var g = Ready();
        g.StartBattle(Of(g, "west").Id, Of(g, "east").Id);
        var hash = g.ComputeHash();
        var result = Attack(g);
        Assert.False(result.Accepted);
        Assert.Contains("BIN-014", result.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void BRG_041_the_leftover_goes_to_the_least_damaged_Sections_ties_by_Section_order_with_no_random_draw()
    {
        var g = Ready(With("P-BOM-02", "damage=5 morale=10 fieldgun=4"));
        var east = Of(g, "east");
        east.Sections[0].Health = 8;
        var position = g.Random.Position;
        Assert.True(Attack(g).Accepted);
        Assert.Equal("7,8,8", Healths(east));
        Assert.Equal(position, g.Random.Position);
    }

    [Fact]
    public void BRG_041_BRG_023_damage_beyond_the_remaining_health_wipes_the_Brigade_out()
    {
        var g = Ready(With("P-BOM-02", "damage=100 morale=10 fieldgun=4"));
        var id = Of(g, "east").Id;
        Assert.True(Attack(g).Accepted);
        Assert.DoesNotContain(g.Brigades, b => b.Id == id);
    }

    [Fact]
    public void MAP_043_a_base_does_not_attack_without_a_command()
    {
        var g = Ready();
        EndTurn(g);
        EndTurn(g);
        Assert.Equal("10,10,10", Healths(Of(g, "east")));
    }

    [Fact]
    public void MAP_043_MAP_044_a_base_can_attack_again_on_the_owners_next_turn()
    {
        var g = Ready();
        Assert.True(Attack(g).Accepted);
        EndTurn(g);
        EndTurn(g);
        Assert.True(Attack(g).Accepted);
    }

    [Fact]
    public void MAP_044_a_second_attack_in_the_same_turn_is_rejected_even_on_another_target()
    {
        var g = Ready();
        g.AddBrigade(new Brigade(g.TakeBrigadeId(), "east", 0, At(1, 0), new List<Section> { new Section("infantry", 10) }));
        Assert.Equal(1, At(0).DistanceTo(At(1, 0)));
        var ids = g.Brigades.Where(b => b.Faction == "east").Select(b => b.Id).ToList();
        Assert.True(Attack(g, ids[0]).Accepted);
        Rejected(g, ids[0], "MAP-044");
        Rejected(g, ids[1], "MAP-044");
    }

    [Fact]
    public void MAP_044_each_base_has_its_own_once_per_turn()
    {
        var g = Ready();
        Fob(g, "west");
        Assert.True(Attack(g).Accepted);
        Assert.True(Attack(g, Of(g, "east").Id, "supply-1").Accepted);
    }

    [Fact]
    public void MAP_043_BOM_012_the_attack_and_the_bombardment_reload_are_separate()
    {
        var g = Ready();
        Assert.True(g.ApplyCommand(new BombardCommand("west", "hq-west", At(1))).Accepted);
        var ready = Loc(g, "hq-west").BombardReadyTurn;
        Assert.True(Attack(g).Accepted);
        Assert.Equal(ready, Loc(g, "hq-west").BombardReadyTurn);

        g = Ready();
        Assert.True(Attack(g).Accepted);
        Assert.Equal(0, Loc(g, "hq-west").BombardReadyTurn);
        Assert.True(g.ApplyCommand(new BombardCommand("west", "hq-west", At(1))).Accepted);
    }

    [Fact]
    public void MAP_036_it_is_rejected_on_the_other_Factions_turn_and_outside_the_Actions_phase()
    {
        var g = Ready();
        var id = Of(g, "east").Id;
        var r = g.ApplyCommand(new BaseAttackCommand("east", "hq-west", id));
        Assert.False(r.Accepted);
        Assert.Contains("turn", r.Reason);
        Assert.Equal(TurnPhase.Actions, new BaseAttackCommand("west", "hq-west", id).RequiredPhase);
    }

    [Fact]
    public void TEC_008_the_once_per_turn_mark_is_in_the_state_hash()
    {
        var g = Ready();
        Assert.DoesNotContain("attacked=", g.CanonicalText());
        Assert.True(Attack(g).Accepted);
        Assert.Contains("attacked=" + g.TurnNumber, g.CanonicalText());
    }

    [Fact]
    public void TEC_008_DLV_013_the_attack_replays_to_the_same_hash()
    {
        // HQs 3 apart. Brigades step off their HQs by command until one is next to the enemy HQ.
        const string near = "{\"version\":1,\"width\":4,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
            "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,1],\"faction\":\"east\"}," +
            "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," + Setup;
        var g = NewGame(map: near);
        var mover = g.ActiveFaction!;
        var other = mover == "west" ? "east" : "west";
        var path = mover == "west" ? new[] { At(1), At(2) } : new[] { At(2), At(1) };
        var moved = g.ApplyCommand(new MoveBrigadeCommand(mover, Of(g, mover).Id, path));
        Assert.True(moved.Accepted, moved.Reason);
        EndTurn(g);
        var r = Attack(g, Of(g, mover).Id, "hq-" + other);
        Assert.True(r.Accepted, r.Reason);
        Assert.Equal("8,8,8", Healths(Of(g, mover)));

        var replayed = StartedGame.Replay(7, g.Log, MapImporter.Parse(near), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void DLV_013_the_command_round_trips_through_JSON()
    {
        var registry = CommandRegistry.CreateDefault();
        var command = new BaseAttackCommand("west", "hq-west", 2);
        Assert.Equal(command, registry.ReadCommand(registry.WriteCommand(command)));
    }

    [Theory]
    [InlineData("hq-west")]
    [InlineData("fob")]
    public void MAP_060_an_attack_by_an_HQ_or_FOB_does_not_lower_morale(string from)
    {
        var g = Ready();
        if (from == "fob")
        {
            Fob(g, "west");
            Of(g, "east").Position = At(3);
        }
        Assert.True(Attack(g, Of(g, "east").Id, from == "fob" ? "supply-1" : from).Accepted);
        Assert.Equal("8,8,8", Healths(Of(g, "east")));
        Assert.Equal(50, g.MoraleOf(Of(g, "east")));
        Assert.DoesNotContain("morale=", g.CanonicalText());
    }
}
