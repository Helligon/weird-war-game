using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ContactTests
{
    // Same 4 x 10 map as MovementTests. West HQ at (0,0), east HQ at (3,9). Seed 7 gives west the first turn.
    // Every Section costs 1 SP per hex, so a Brigade costs 3 per hex.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"slow\":true}}}";

    private static string MapJson(string westSections) =>
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"terrain\":{\"mountain\":[[1,0]],\"sea\":[[0,6]],\"river\":[[2,2]]}," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[" + westSections + "]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-03 = 2\nP-BOM-02 = 6\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2";

    private static ParameterTable Table(string parameters = Params) => ParameterTable.Parse(parameters);

    private static GameState NewGame(string west = "infantry,infantry,infantry", string parameters = Params)
    {
        var quoted = string.Join(",", west.Split(',').Select(t => "\"" + t + "\""));
        var game = StartedGame.New(7, MapImporter.Parse(MapJson(quoted)), SectionTypeTable.Parse(TypesJson), Table(parameters));
        Assert.Equal("west", game.ActiveFaction);
        return game;
    }

    private static Brigade West(GameState game) => game.Brigades.First(b => b.Faction == "west");
    private static Brigade East(GameState game) => game.Brigades.First(b => b.Faction == "east");
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static HexCoord[] Down(int n, int fromRow = 0) => Enumerable.Range(fromRow + 1, n).Select(r => At(0, r)).ToArray();

    private static CommandResult Move(GameState game, params HexCoord[] path) => game.ApplyCommand(new MoveBrigadeCommand("west", West(game).Id, path));
    private static CommandResult MoveDown(GameState game, int n, int fromRow = 0) => Move(game, Down(n, fromRow));

    /// <summary>East stands at (0,row) in front of west's start. Set directly: the state has no command that places a Brigade.</summary>
    private static GameState EastAt(int row, string west = "infantry,infantry,infantry", string parameters = Params)
    {
        var game = NewGame(west, parameters);
        East(game).Position = At(0, row);
        return game;
    }

    private static void AddFriend(GameState game, int row)
        => ((List<Brigade>)game.Brigades).Add(new Brigade(3, "west", 40, At(0, row), new List<Section> { new Section("infantry", 10) }));

    // ---- TRN-003, TRN-008: contact stops the move

    [Fact]
    public void TRN_003_entering_a_hex_next_to_an_enemy_brigade_stops_the_brigade_and_starts_a_battle_naming_both()
    {
        var game = EastAt(3);

        Assert.True(MoveDown(game, 2).Accepted);

        Assert.Equal(At(0, 2), West(game).Position);
        var battle = Assert.Single(game.Battles);
        Assert.Equal(West(game).Id, battle.AttackerId);
        Assert.Equal(East(game).Id, battle.DefenderId);
    }

    [Fact]
    public void TRN_008_the_rest_of_the_path_is_not_walked_and_sp_is_paid_only_for_the_hexes_walked()
    {
        var game = EastAt(3);

        // A valid hex after the contact hex: it is not walked.
        var beyond = At(0, 2).Neighbours().First(n => n != At(0, 1) && n != At(0, 3) && n != At(1, 0)
            && n.ToOffset().Column >= 0 && n.ToOffset().Column < 4 && n.ToOffset().Row >= 0 && n.ToOffset().Row < 10);
        Assert.True(Move(game, At(0, 1), At(0, 2), beyond).Accepted);

        Assert.Equal(At(0, 2), West(game).Position);
        Assert.Equal(90 - 2 * 3, West(game).SP);
        Assert.Equal(2, West(game).HexesMovedIn(game.TurnNumber));
    }

    [Fact]
    public void TRN_023_a_bad_hex_after_the_contact_hex_still_rejects_the_whole_order()
    {
        var game = EastAt(3);
        var hash = game.ComputeHash();

        // Off the map, through the enemy hex, and onto the enemy hex: the whole ordered path is checked, then cut at contact.
        Assert.False(Move(game, At(0, 1), At(0, 2), new HexCoord(5, 5)).Accepted);
        Assert.False(Move(game, At(0, 1), At(0, 2), At(0, 3), At(0, 4)).Accepted);
        var onto = Move(game, At(0, 1), At(0, 2), At(0, 3));
        Assert.False(onto.Accepted);
        Assert.Contains("TRN-023", onto.Reason);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_003_a_move_that_never_enters_a_hex_next_to_an_enemy_completes_and_starts_no_battle()
    {
        var game = EastAt(8);

        Assert.True(MoveDown(game, 4).Accepted);

        Assert.Equal(At(0, 4), West(game).Position);
        Assert.Empty(game.Battles);
        Assert.DoesNotContain("battle=", game.CanonicalText());
    }

    [Fact]
    public void TRN_008_the_battle_starts_with_both_brigades_on_their_own_hexes()
    {
        var game = EastAt(3);

        MoveDown(game, 2);

        Assert.Equal(At(0, 3), East(game).Position); // the defender has not moved
        Assert.Equal(At(0, 2), West(game).Position); // the attacker is on the contact hex
        Assert.Equal(1, game.Battles.Count);
    }

    [Fact]
    public void TRN_003_the_battle_carries_no_outcome_only_the_two_brigades()
    {
        var names = typeof(PendingBattle).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();

        Assert.Equal(new[] { "AttackerId", "AttackerReinforcementId", "AttackerReinforcementSettled", "AttackerReinforcementSupply", "AttackerSupply", "DefenderId", "DefenderReinforcementId", "DefenderReinforcementSettled", "DefenderReinforcementSupply", "DefenderSupply" }, names);
    }

    [Fact]
    public void SUP_025_a_slow_brigade_is_limited_by_the_whole_ordered_path_even_when_contact_would_stop_it()
    {
        var game = EastAt(2, "thrall,thrall,thrall"); // contact at (0,1) after one hex
        var hash = game.ComputeHash();

        Assert.True(MoveDown(game, 1).Accepted); // one hex: within the cap of 2, contact stops it there
        Assert.Single(game.Battles);

        // A valid 3-hex path, contact on hex 2, the third hex is not the enemy's: over the cap of 2 (answer 2), whatever contact does.
        var other = EastAt(3, "thrall,thrall,thrall");
        var otherHash = other.ComputeHash();
        var beyond = At(0, 2).Neighbours().First(n => n != At(0, 1) && n != At(0, 3) && n != At(1, 0)
            && n.ToOffset().Column >= 0 && n.ToOffset().Column < 4 && n.ToOffset().Row >= 0 && n.ToOffset().Row < 10);
        var result = Move(other, At(0, 1), At(0, 2), beyond);
        Assert.False(result.Accepted);
        Assert.Contains("P-SUP-10", result.Reason);
        Assert.Empty(other.Battles);
        Assert.Equal(otherHash, other.ComputeHash());
        Assert.NotEqual(hash, otherHash);
    }

    [Fact]
    public void TRN_036_an_attack_counts_as_zero_hexes_so_a_slow_brigade_at_its_cap_can_still_attack()
    {
        var game = EastAt(1, "thrall,thrall,thrall");
        West(game).MovedTurn = game.TurnNumber;
        West(game).MovedHexes = 2; // the Slow cap (P-SUP-10 = 2) is used up

        Assert.True(Move(game, At(0, 1)).Accepted);
        Assert.Single(game.Battles);
        Assert.Equal(2, West(game).HexesMovedIn(game.TurnNumber));
    }

    // ---- TRN-008, TRN-020: a friendly-held contact hex

    [Fact]
    public void TRN_008_a_move_that_contact_would_stop_on_a_friendly_held_hex_is_rejected_and_no_battle_starts()
    {
        var game = EastAt(3);
        AddFriend(game, 2); // (0,2) is next to the enemy at (0,3)
        var hash = game.ComputeHash();

        var result = MoveDown(game, 2);

        Assert.False(result.Accepted);
        Assert.Contains("TRN-020", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_020_a_path_through_a_friendly_hex_that_is_not_next_to_an_enemy_is_accepted()
    {
        var game = EastAt(8);
        AddFriend(game, 2);

        Assert.True(MoveDown(game, 4).Accepted);

        Assert.Equal(At(0, 4), West(game).Position);
        Assert.Empty(game.Battles);
    }

    // ---- SUP-006, TRN-008: SP and contact

    [Fact]
    public void SUP_006_a_brigade_whose_sp_stops_it_before_the_contact_hex_stops_there_and_no_battle_starts()
    {
        var game = EastAt(4); // contact would be at (0,3)
        West(game).SP = 7;    // two hexes

        Assert.True(MoveDown(game, 3).Accepted);

        Assert.Equal(At(0, 2), West(game).Position);
        Assert.Equal(1, West(game).SP);
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void SUP_006_a_brigade_whose_last_payable_hex_is_next_to_an_enemy_starts_a_battle_there()
    {
        var game = EastAt(3); // contact at (0,2)
        West(game).SP = 6;    // exactly two hexes

        Assert.True(MoveDown(game, 2).Accepted);

        Assert.Equal(At(0, 2), West(game).Position);
        Assert.Equal(0, West(game).SP);
        Assert.Single(game.Battles);
    }

    // ---- TRN-036, P-TRN-02: attack from an adjacent hex

    [Fact]
    public void TRN_036_a_move_order_at_an_adjacent_enemy_hex_starts_a_battle_at_once_and_costs_p_trn_02()
    {
        var game = EastAt(1);

        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Equal(At(0, 0), West(game).Position);   // stays where it is
        Assert.Equal(At(0, 1), East(game).Position);
        Assert.Equal(89, West(game).SP);               // P-TRN-02 = 1
        Assert.Equal(0, West(game).HexesMovedIn(game.TurnNumber)); // 0 hexes walked
        var battle = Assert.Single(game.Battles);
        Assert.Equal((West(game).Id, East(game).Id), (battle.AttackerId, battle.DefenderId));
    }

    [Fact]
    public void TRN_036_a_brigade_with_less_sp_than_p_trn_02_cannot_attack_and_nothing_changes()
    {
        var game = EastAt(1, parameters: Params.Replace("P-TRN-02 = 1", "P-TRN-02 = 3"));
        West(game).SP = 2;
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 1));

        Assert.False(result.Accepted);
        Assert.Contains("P-TRN-02", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_036_an_order_at_an_enemy_hex_that_is_not_adjacent_is_rejected_as_before()
    {
        var game = EastAt(3);
        West(game).Position = At(0, 1); // two hexes away from the enemy
        var hash = game.ComputeHash();

        var result = Move(game, At(0, 2), At(0, 3)); // ends on the enemy hex, but not from next to it

        Assert.False(result.Accepted);
        Assert.Contains("TRN-023", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void TRN_023_a_longer_path_through_an_adjacent_enemy_hex_is_still_rejected()
    {
        var game = EastAt(1);
        var hash = game.ComputeHash();

        var result = MoveDown(game, 3);

        Assert.False(result.Accepted);
        Assert.Contains("enemy", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void DLV_014_p_trn_02_changed_in_the_data_changes_the_cost_of_an_attack()
    {
        var game = EastAt(1, parameters: Params.Replace("P-TRN-02 = 1", "P-TRN-02 = 3"));

        Assert.True(Move(game, At(0, 1)).Accepted);

        Assert.Equal(87, West(game).SP);
    }

    [Fact]
    public void DLV_014_a_missing_p_trn_02_fails_when_the_game_starts()
    {
        Assert.Throws<MissingParameterException>(() => NewGame(parameters: Params.Replace("\nP-TRN-02 = 1", "")));
    }

    [Fact]
    public void TRN_036_a_negative_p_trn_02_fails_when_the_game_starts()
    {
        Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-TRN-02 = 1", "P-TRN-02 = -1")));
    }

    [Fact]
    public void TRN_036_a_zero_p_trn_02_fails_naming_the_parameter()
    {
        var ex = Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-TRN-02 = 1", "P-TRN-02 = 0")));
        Assert.Contains("P-TRN-02", ex.Message);
    }

    [Fact]
    public void TRN_036_p_trn_02_of_one_loads()
    {
        NewGame(parameters: Params);
    }

    [Fact]
    public void DLV_014_the_shipped_data_has_p_trn_02_as_a_proposed_placeholder()
    {
        var shipped = ParameterTable.LoadShipped();

        Assert.True(shipped.IsPlaceholder("P-TRN-02"));
        Assert.Equal(1, shipped.GetInt("P-TRN-02"));
    }

    // ---- TRN-015: nothing moves the attacker afterwards (CC1 assumption: a Brigade in a battle neither moves nor attacks again)

    [Fact]
    public void TRN_015_the_attacker_stays_where_contact_stopped_it_and_cannot_move_or_attack_again()
    {
        var game = EastAt(3);
        MoveDown(game, 2);
        var hash = game.ComputeHash();

        Assert.False(Move(game, At(0, 1)).Accepted);   // back
        Assert.False(Move(game, At(0, 3)).Accepted);   // attack again
        Assert.Equal(At(0, 2), West(game).Position);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void TRN_015_the_attacker_of_an_adjacent_attack_stays_on_the_hex_it_stood_on()
    {
        var game = EastAt(1);
        Move(game, At(0, 1));

        Assert.False(Move(game, At(1, 0)).Accepted); // the battle is pending
        Assert.Equal(At(0, 0), West(game).Position);
    }

    [Fact]
    public void TRN_015_the_defender_in_a_pending_battle_does_not_move_either()
    {
        var game = EastAt(3);
        MoveDown(game, 2);
        Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);
        var hash = game.ComputeHash();

        Assert.False(game.ApplyCommand(new MoveBrigadeCommand("east", East(game).Id, new[] { At(0, 4) })).Accepted);
        Assert.Equal(hash, game.ComputeHash());
    }

    // ---- DLV-013, TEC-008: replay and the hash

    [Fact]
    public void TEC_008_replaying_the_same_commands_emits_the_same_battle_and_the_same_hash()
    {
        // West walks down its column on turn 1; east then walks toward it, greedy by distance, and meets it on turn 2.
        var impassable = new[] { At(1, 0), At(0, 6), At(2, 2) };
        GameState Run()
        {
            var game = NewGame();
            Assert.True(MoveDown(game, 5).Accepted);
            Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);
            var target = West(game).Position;
            var at = East(game).Position;
            var path = new List<HexCoord>();
            while (at.DistanceTo(target) > 1)
            {
                at = at.Neighbours().Where(n => n.ToOffset().Column >= 0 && n.ToOffset().Column < 4 && n.ToOffset().Row >= 0 && n.ToOffset().Row < 10 && !impassable.Contains(n))
                    .OrderBy(n => n.DistanceTo(target)).First();
                path.Add(at);
            }
            Assert.True(game.ApplyCommand(new MoveBrigadeCommand("east", East(game).Id, path)).Accepted);
            return game;
        }

        var first = Run();
        var replayed = StartedGame.Replay(first.Seed, first.Log, MapImporter.Parse(MapJson("\"infantry\",\"infantry\",\"infantry\"")), SectionTypeTable.Parse(TypesJson), Table());

        var battle = Assert.Single(first.Battles);
        Assert.Equal((East(first).Id, West(first).Id), (battle.AttackerId, battle.DefenderId));
        Assert.Equal(first.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(first.ComputeHash(), Run().ComputeHash());
        Assert.Equal((battle.AttackerId, battle.DefenderId), (replayed.Battles[0].AttackerId, replayed.Battles[0].DefenderId));
    }

    [Fact]
    public void TEC_008_the_hash_after_a_contact_is_pinned()
    {
        // Pinned value computed independently in Python from the canonical text format, not from this code.
        var game = EastAt(3);
        Assert.True(MoveDown(game, 2).Accepted);

        Assert.Contains("brigade=2 faction=west sp=84 sections=infantry:10,infantry:10,infantry:10 at=0,2 moved=1:2\nbattle=2,1 supply=WellSupplied,WellSupplied\nturn=1", game.CanonicalText());
        Assert.Contains("label=west 1 east 1\nlastknown=east 2 0,2\nlastknown=west 1 0,3\nidentified=east 2", game.CanonicalText());
        Assert.Contains("identified=east 2 sections=infantry:10,infantry:10,infantry:10\nidentified=west 1 sections=infantry:10,infantry:10,infantry:10\n", game.CanonicalText());
        Assert.Equal("09cd9ae0cfecb5ec70f6c928dfca9e7650921d080558f3fdaebf5d7aac320ca0", game.ComputeHash());
    }

    // ---- BIN-012: a disbanded Brigade cancels its pending battle

    private static void Disband(GameState game, Brigade b)
    {
        while (game.Brigades.Contains(b)) game.RemoveSectionFromBrigade(b, 0);
    }

    [Fact]
    public void BIN_012_a_pending_battle_is_cancelled_when_its_defender_disbands()
    {
        var game = EastAt(1);
        Assert.True(Move(game, At(0, 1)).Accepted);
        Assert.Single(game.Battles);

        Disband(game, East(game));

        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_012_a_pending_battle_is_cancelled_when_its_attacker_disbands()
    {
        var game = EastAt(1);
        Assert.True(Move(game, At(0, 1)).Accepted);

        Disband(game, West(game));

        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_012_the_other_brigade_is_free_to_move_again_once_the_battle_is_cancelled()
    {
        var game = EastAt(1);
        Assert.True(Move(game, At(0, 1)).Accepted);
        var hash = game.ComputeHash();
        var blocked = Move(game, At(0, 1));
        Assert.False(blocked.Accepted); // TRN-037 while the battle stands
        Assert.Equal(hash, game.ComputeHash());

        Disband(game, East(game));
        var result = MoveDown(game, 1);

        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(At(0, 1), West(game).Position);
    }

    [Fact]
    public void BIN_012_a_brigade_outside_the_battle_disbanding_leaves_the_battle_standing()
    {
        var game = EastAt(1);
        AddFriend(game, 2);
        Assert.True(Move(game, At(0, 1)).Accepted);
        var friend = game.Brigades.Single(b => b.Id == 3);

        Disband(game, friend);

        var battle = Assert.Single(game.Battles);
        Assert.Equal((West(game).Id, East(game).Id), (battle.AttackerId, battle.DefenderId));
    }

    [Fact]
    public void BIN_012_desertion_that_disbands_a_brigade_in_a_pending_battle_cancels_the_battle()
    {
        GameState Run()
        {
            var g = EastAt(1, parameters: Params.Replace("min=0.10 max=0.20", "min=1 max=1"));
            Assert.True(Move(g, At(0, 1)).Accepted);
            Assert.Single(g.Battles);
            East(g).SP = 0; // set directly, as the position is: nothing here drains the defender's SP
            Assert.True(g.ApplyCommand(new EndTurnCommand("west")).Accepted);
            Assert.Single(g.Battles); // west's End phase touches only west
            Assert.True(g.ApplyCommand(new EndTurnCommand("east")).Accepted); // east's End phase: 0 SP, every Section deserts
            return g;
        }
        var game = Run();

        Assert.DoesNotContain(game.Brigades, b => b.Faction == "east");
        Assert.Empty(game.Battles);
        Assert.Equal(game.ComputeHash(), Run().ComputeHash()); // TEC-008
    }

    [Fact]
    public void BIN_012_a_brigade_that_loses_some_but_not_all_sections_to_desertion_keeps_its_battle()
    {
        var game = EastAt(1, parameters: Params.Replace("min=0.10 max=0.20", "min=0.5 max=0.5")); // every Section loses 5 health, whatever the draw
        Assert.True(Move(game, At(0, 1)).Accepted);
        var east = East(game);
        east.SP = 0;
        east.Sections[0].Health = 5;
        east.Sections[1].Health = 5;
        Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);

        Assert.True(game.ApplyCommand(new EndTurnCommand("east")).Accepted);

        var left = Assert.Single(East(game).Sections); // two Sections deserted, the third lost 5 health
        Assert.Equal(5, left.Health);
        var battle = Assert.Single(game.Battles);
        Assert.Equal((West(game).Id, East(game).Id), (battle.AttackerId, battle.DefenderId));
    }

    [Fact]
    public void TEC_008_a_desertion_that_cancels_a_battle_replays_from_the_command_log_to_the_same_hash()
    {
        // West walks 4 hexes (12 SP) and ends its turn; east attacks by command and walks m hexes. Both start with SP = 3m + 2.
        // Outside territory each Brigade pays 2 upkeep (P-UPK-02 infantry=2): west keeps SP, east is left at 0 and, with every Section
        // losing its full health (P-UPK-03 min=max=1), all three desert and the Brigade is disbanded, so the battle is cancelled.
        var impassable = new[] { At(1, 0), At(0, 6), At(2, 2) };
        GameState Run()
        {
            var game = NewGame(parameters: Parameters);
            Assert.True(MoveDown(game, 4).Accepted);
            Assert.True(game.ApplyCommand(new EndTurnCommand("west")).Accepted);
            var target = West(game).Position;
            var at = East(game).Position;
            var path = new List<HexCoord>();
            while (at.DistanceTo(target) > 1)
            {
                at = at.Neighbours().Where(n => n.ToOffset().Column >= 0 && n.ToOffset().Column < 4 && n.ToOffset().Row >= 0 && n.ToOffset().Row < 10 && !impassable.Contains(n))
                    .OrderBy(n => n.DistanceTo(target)).First();
                path.Add(at);
            }
            Assert.Equal(HexCount, path.Count);
            Assert.True(game.ApplyCommand(new MoveBrigadeCommand("east", East(game).Id, path)).Accepted);
            Assert.Single(game.Battles);
            Assert.Equal(2, East(game).SP);
            Assert.True(game.ApplyCommand(new EndTurnCommand("east")).Accepted);
            return game;
        }

        var first = Run();
        var replayed = StartedGame.Replay(first.Seed, first.Log, MapImporter.Parse(MapJson("\"infantry\",\"infantry\",\"infantry\"")), SectionTypeTable.Parse(TypesJson), Table(Parameters));

        Assert.DoesNotContain(first.Brigades, b => b.Faction == "east");
        Assert.True(West(first).SP > 0);
        Assert.Empty(first.Battles);
        Assert.Empty(replayed.Battles);
        Assert.Equal(first.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(first.ComputeHash(), Run().ComputeHash());
    }

    // ---- BIN-002: supply states are fixed when the battle starts. Capacity is 3 x 35 = 105: Well Supplied above 78.75, Overextended below 26.25.

    /// <summary>West walks two hexes (6 SP) into contact with an east Brigade holding <paramref name="eastSp"/> SP.</summary>
    private static GameState Contact(int westSp, int eastSp)
    {
        var game = EastAt(3);
        West(game).SP = westSp; // set directly, as the position is
        East(game).SP = eastSp;
        var result = MoveDown(game, 2);
        Assert.True(result.Accepted, result.Reason);
        return game;
    }

    [Fact]
    public void BIN_002_the_supply_state_of_each_brigade_at_the_moment_of_contact_is_stored_in_the_battle()
    {
        // West has 82 SP (Well Supplied) before the move and pays 6, so it is Supplied when the battle starts.
        var battle = Assert.Single(Contact(82, 10).Battles);

        Assert.Equal(SupplyState.Supplied, battle.AttackerSupply);
        Assert.Equal(SupplyState.Overextended, battle.DefenderSupply);
    }

    [Fact]
    public void BIN_002_a_change_of_sp_or_sections_while_the_battle_is_pending_does_not_change_the_stored_states()
    {
        var game = Contact(82, 10);

        West(game).SP = 0;
        East(game).SP = 105;
        game.RemoveSectionFromBrigade(East(game), 0);

        var battle = Assert.Single(game.Battles);
        Assert.Equal((SupplyState.Supplied, SupplyState.Overextended), (battle.AttackerSupply, battle.DefenderSupply));
        Assert.Contains("battle=2,1 supply=Supplied,Overextended\n", game.CanonicalText());
    }

    [Fact]
    public void BIN_002_TEC_008_the_stored_supply_states_are_part_of_the_state_hash()
    {
        var low = Contact(90, 10);
        var high = Contact(90, 90);
        East(high).SP = 10; // the two games now differ only in what the battle stored (and what the other Faction never sees)

        Assert.Contains("battle=2,1 supply=WellSupplied,Overextended\n", low.CanonicalText());
        Assert.Contains("battle=2,1 supply=WellSupplied,WellSupplied\n", high.CanonicalText());
        Assert.Equal(low.CanonicalText().Replace("supply=WellSupplied,Overextended", "supply=WellSupplied,WellSupplied"), high.CanonicalText());
        Assert.NotEqual(low.ComputeHash(), high.ComputeHash());
    }

    [Fact]
    public void BIN_002_BIN_012_a_disband_cancels_the_battle_and_leaves_no_supply_state_stored()
    {
        var game = Contact(82, 10);

        Disband(game, East(game));

        Assert.Empty(game.Battles);
        Assert.DoesNotContain("battle=", game.CanonicalText());
        Assert.DoesNotContain("supply=Supplied", game.CanonicalText());
        Assert.Empty(game.FogOfWar!.ViewFor(game, "west").Battles);
    }

    // ---- FOW-016: both Factions in a pending battle see it, and no one else

    [Fact]
    public void FOW_016_both_factions_in_a_pending_battle_see_it_and_a_third_faction_sees_nothing_of_it()
    {
        var game = EastAt(3);
        Assert.True(MoveDown(game, 2).Accepted);
        Assert.Single(game.Battles);
        // A map holds two Factions, so a third viewer is added to the state directly, with no Brigade of its own.
        ((List<FactionState>)game.Factions).Add(new FactionState("north", 0, 0));
        var hash = game.ComputeHash();

        foreach (var (faction, own) in new[] { ("west", West(game).Id), ("east", East(game).Id) })
        {
            var seen = Assert.Single(game.FogOfWar!.ViewFor(game, faction).Battles);
            Assert.Equal(("west", "east"), (seen.AttackerFaction, seen.DefenderFaction));
            Assert.Equal((At(0, 2), At(0, 3)), (seen.AttackerPosition, seen.DefenderPosition));
            Assert.Equal(own, seen.OwnBrigadeId);
        }
        Assert.Empty(game.FogOfWar!.ViewFor(game, "north").Battles);
        Assert.Equal(hash, game.ComputeHash());
    }

    private const int HexCount = 6;
    private static readonly string Parameters = Params.Replace("P-BRG-09 = 90", "P-BRG-09 = " + (3 * HexCount + 2))
        .Replace("infantry=1 artillery", "infantry=2 artillery").Replace("min=0.10 max=0.20", "min=1 max=1");
}

