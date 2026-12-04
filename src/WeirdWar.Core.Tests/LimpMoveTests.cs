using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>TRN-039 (DEC-127): the 0 SP limp move. Same 4 x 10 map as MovementTests; west starts at (0,0) and a hex costs a Brigade 3 SP.</summary>
public class LimpMoveTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private static string MapJson(string mountains, string west) =>
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"terrain\":{\"mountain\":" + mountains + ",\"sea\":[[0,6]],\"river\":[[2,2]]}," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[" + west + "]}}}}";

    private const string Params = "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    /// <summary>West with 0 SP at (0,0). <paramref name="mountains"/> is a JSON list of hexes; the default is the MovementTests map.</summary>
    private static GameState NewGame(string west = "infantry", string mountains = "[[1,0]]")
    {
        var quoted = string.Join(",", Enumerable.Repeat("\"" + west + "\"", 3));
        var game = StartedGame.New(7, MapImporter.Parse(MapJson(mountains, quoted)), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal("west", game.ActiveFaction);
        West(game).SP = 0;
        return game;
    }

    private static Brigade West(GameState game) => game.Brigades.First(b => b.Faction == "west");
    private static Brigade East(GameState game) => game.Brigades.First(b => b.Faction == "east");
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static CommandResult Move(GameState game, params HexCoord[] path) => game.ApplyCommand(new MoveBrigadeCommand("west", West(game).Id, path));

    private static void EndBothTurns(GameState game)
    {
        Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);
        Assert.True(game.ApplyCommand(new EndTurnCommand("east")).Accepted);
    }

    [Fact]
    public void TRN_039_a_brigade_with_0_sp_may_move_one_hex_to_a_passable_hex_for_free()
    {
        var game = NewGame();

        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Equal(At(0, 1), West(game).Position);
        Assert.Equal(0, West(game).SP);
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_039_a_brigade_with_0_sp_and_no_passable_hex_next_to_it_is_rejected_and_nothing_changes()
    {
        var game = NewGame(mountains: "[[1,0],[0,1]]"); // both neighbours of (0,0) are mountain
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1));
        Assert.False(result.Accepted);
        Assert.Contains("impassable", result.Reason);
        Assert.False(Move(game, At(1, 0)).Accepted);

        Assert.Equal(At(0, 0), West(game).Position);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_the_limp_move_may_be_used_once_per_turn_and_again_the_next_turn()
    {
        var game = NewGame();
        Assert.True(Move(game, At(0, 1)).Accepted);
        var hash = game.ComputeHash();

        var again = Move(game, At(0, 2));
        Assert.False(again.Accepted);
        Assert.Contains("already used its limp move", again.Reason);
        Assert.Equal(At(0, 1), West(game).Position);
        Assert.Equal(hash, game.ComputeHash());

        EndBothTurns(game);
        Assert.True(Move(game, At(0, 2)).Accepted);
        Assert.Equal(At(0, 2), West(game).Position);
    }

    [Fact]
    public void TRN_039_a_limp_move_is_one_hex_so_a_longer_path_is_rejected_and_nothing_changes()
    {
        var game = NewGame();
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1), At(0, 2));

        Assert.False(result.Accepted);
        Assert.Contains("limp 1 hex", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_a_brigade_with_exactly_0_sp_ordered_to_move_2_hexes_is_rejected()
    {
        var game = NewGame();
        var hash = game.ComputeHash();

        Assert.False(Move(game, At(0, 1), At(0, 2)).Accepted);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_a_brigade_that_spends_its_last_sp_moving_may_limp_one_more_hex_the_same_turn_but_only_once()
    {
        var game = NewGame();
        West(game).SP = 3; // one hex costs 3
        Assert.True(Move(game, At(0, 1)).Accepted);
        Assert.Equal(0, West(game).SP);

        Assert.True(Move(game, At(0, 2)).Accepted);
        Assert.Equal(At(0, 2), West(game).Position);
        Assert.Equal(0, West(game).SP);

        var hash = game.ComputeHash();
        var again = Move(game, At(0, 3));
        Assert.False(again.Accepted);
        Assert.Contains("already used its limp move", again.Reason);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_a_log_with_a_limp_replays_to_the_same_hash_when_p_brg_09_is_0()
    {
        var zero = Params.Replace("P-BRG-09 = 90", "P-BRG-09 = 0");
        var game = StartedGame.New(7, MapImporter.Parse(MapJson("[[1,0]]", "\"infantry\",\"infantry\",\"infantry\"")), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(zero));
        Assert.Equal(0, West(game).SP);
        Assert.True(Move(game, At(0, 1)).Accepted); // the limp
        Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);

        var registry = CommandRegistry.CreateDefault();
        var run = registry.ReadLog(registry.WriteLog(7, game.Log));
        var replayed = StartedGame.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson("[[1,0]]", "\"infantry\",\"infantry\",\"infantry\"")), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(zero));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(At(0, 1), West(replayed).Position);
        Assert.Contains("limp", game.CanonicalText().ToLowerInvariant());
        Assert.Equal(game.CanonicalText(), replayed.CanonicalText());
    }

    [Fact]
    public void TRN_039_TRN_003_a_limp_move_that_ends_next_to_an_enemy_starts_no_battle()
    {
        var game = NewGame();
        East(game).Position = At(0, 2);

        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Equal(At(0, 1), West(game).Position);
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_039_a_brigade_at_0_sp_ordered_onto_an_adjacent_enemy_starts_a_battle_and_is_charged_no_sp()
    {
        var game = NewGame();
        East(game).Position = At(0, 1);

        var result = Move(game, At(0, 1));

        Assert.True(result.Accepted, result.Reason);
        var battle = Assert.Single(game.Battles);
        Assert.Equal((West(game).Id, East(game).Id), (battle.AttackerId, battle.DefenderId));
        Assert.Equal(At(0, 0), West(game).Position);
        Assert.Equal(At(0, 1), East(game).Position);
        Assert.Equal(0, West(game).SP);
    }

    [Fact]
    public void TRN_039_P_SUP_10_the_limp_attack_uses_the_turns_limp_and_its_hex_counts_toward_the_slow_cap()
    {
        var game = NewGame("thrall");
        West(game).MovedTurn = game.TurnNumber;
        West(game).MovedHexes = 1; // cap is 2
        East(game).Position = At(0, 1);

        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Equal(game.TurnNumber, West(game).LimpTurn);
        Assert.Equal(2, West(game).HexesMovedIn(game.TurnNumber));
        Assert.Single(game.Battles);
    }

    [Fact]
    public void TRN_039_P_SUP_10_a_slow_brigade_at_the_cap_cannot_make_the_limp_attack()
    {
        var game = NewGame("thrall");
        West(game).MovedTurn = game.TurnNumber;
        West(game).MovedHexes = 2;
        East(game).Position = At(0, 1);
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1));

        Assert.False(result.Accepted);
        Assert.Contains("P-SUP-10", result.Reason);
        Assert.Empty(game.Battles);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_an_attack_after_the_limp_was_already_used_this_turn_is_rejected()
    {
        var game = NewGame();
        East(game).Position = At(0, 2);
        Assert.True(Move(game, At(0, 1)).Accepted); // the limp
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 2));

        Assert.False(result.Accepted);
        Assert.Contains("already used its limp move", result.Reason);
        Assert.Empty(game.Battles);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_039_an_attack_order_of_more_than_one_hex_at_0_sp_is_rejected()
    {
        var game = NewGame();
        East(game).Position = At(0, 2);
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1), At(0, 2));

        Assert.False(result.Accepted);
        Assert.Contains("limp 1 hex", result.Reason);
        Assert.Empty(game.Battles);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TEC_008_replaying_the_same_limp_attack_gives_the_same_pinned_hash()
    {
        // First computed independently in Python (scratchpad pin320.py), not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        GameState Run()
        {
            var game = NewGame();
            East(game).Position = At(0, 1);
            Assert.True(Move(game, At(0, 1)).Accepted);
            return game;
        }

        var first = Run();

        Assert.Equal(first.ComputeHash(), Run().ComputeHash());
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("e6709f00f46d54d41269ba819face7c86a449390394fa2208eae053e83fda24e", first.ComputeHash());
    }

    [Fact]
    public void P_SUP_10_the_limp_hex_counts_toward_the_slow_cap()
    {
        var game = NewGame("thrall");
        West(game).MovedTurn = game.TurnNumber;
        West(game).MovedHexes = 1; // cap is 2

        Assert.True(Move(game, At(0, 1)).Accepted);
        Assert.Equal(2, West(game).HexesMovedIn(game.TurnNumber));

        var capped = NewGame("thrall");
        West(capped).MovedTurn = capped.TurnNumber;
        West(capped).MovedHexes = 2;
        var hash = capped.ComputeHash();

        var result = Move(capped, At(0, 1));
        Assert.False(result.Accepted);
        Assert.Contains("P-SUP-10", result.Reason);
        Assert.Equal(hash, capped.ComputeHash());
    }

    [Fact]
    public void TRN_039_the_limp_move_applies_only_at_exactly_0_sp_not_when_the_next_hex_is_unaffordable()
    {
        var game = NewGame();
        West(game).SP = 1; // a hex costs 3
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1));

        Assert.False(result.Accepted);
        Assert.Contains("SUP-006", result.Reason);
        Assert.Equal(1, West(game).SP);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TEC_008_the_hash_after_a_limp_move_is_pinned_and_includes_the_limp_turn()
    {
        // First computed independently in Python (pin207.py) from the canonical text format, not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = NewGame();
        var before = game.ComputeHash();
        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Contains(" limp=1", game.CanonicalText());
        Assert.NotEqual(before, game.ComputeHash());
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("ab2794192f2e4513e4350c8e6f574a7eaeb547dbb70abf6fcf9e3aab88bd8fe8", game.ComputeHash());
    }
}
