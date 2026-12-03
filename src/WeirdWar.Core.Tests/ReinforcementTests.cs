using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ReinforcementTests
{
    // The map of ContactTests. West attacks from (0,0) at east on (0,1). Brigade 3 (west) is next to the attacker only,
    // Brigade 4 (east) next to the defender only. They are placed directly: no command places a Brigade.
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

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private const int Defender = 1, Attacker = 2, WestFriend = 3, EastFriend = 4; // map setup: east is Brigade 1, west is 2

    private static Brigade Get(GameState game, int id) => game.Brigades.Single(b => b.Id == id);

    private static Brigade Place(GameState game, int id, string faction, HexCoord at, int sp = 90)
    {
        var b = new Brigade(id, faction, sp, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 10), new Section("infantry", 10) });
        ((List<Brigade>)game.Brigades).Add(b);
        return b;
    }

    /// <summary>A game with a pending battle: Brigade 2 (west) attacks Brigade 1 (east).</summary>
    private static GameState Battle(string parameters = Params)
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson("\"infantry\",\"infantry\",\"infantry\"")), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));
        Get(game, Defender).Position = At(0, 1);
        Place(game, WestFriend, "west", At(1, 0));
        Place(game, EastFriend, "east", At(0, 2), sp: 10);
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { At(0, 1) }));
        Assert.Single(game.Battles);
        return game;
    }

    private static ReinforceCommand West(int? brigade) => new ReinforceCommand("west", Attacker, brigade);
    private static ReinforceCommand East(int? brigade) => new ReinforceCommand("east", Attacker, brigade);

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Rejected(GameState game, ICommand command, string reason)
    {
        var hash = game.ComputeHash();
        var logged = game.Log.Count;
        var result = game.ApplyCommand(command);
        Assert.False(result.Accepted);
        Assert.Contains(reason, result.Reason);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Equal(logged, game.Log.Count);
    }

    [Fact]
    public void BIN_010_the_attacker_names_an_adjacent_brigade_which_joins_the_attacking_side()
    {
        var game = Battle();

        Accept(game, West(WestFriend));

        var battle = Assert.Single(game.Battles);
        Assert.True(battle.AttackerReinforcementSettled);
        Assert.Equal(WestFriend, battle.AttackerReinforcementId);
        Assert.Null(battle.DefenderReinforcementId);
        Assert.Contains("battle=2,1 supply=WellSupplied,WellSupplied attackerjoin=3:WellSupplied\n", game.CanonicalText());
    }

    [Fact]
    public void BIN_009_the_defender_names_an_adjacent_brigade_during_the_attackers_turn_and_it_joins_the_defending_side()
    {
        var game = Battle();
        Accept(game, West(null));
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, East(EastFriend));

        Assert.Equal(EastFriend, game.Battles[0].DefenderReinforcementId);
        Assert.Contains("attackerjoin=none defenderjoin=4:Overextended\n", game.CanonicalText());
    }

    [Fact]
    public void BIN_009_the_battle_can_still_be_answered_after_the_attacker_ends_its_turn()
    {
        var game = Battle();
        Accept(game, new EndTurnCommand("west"));

        Accept(game, West(WestFriend));
        Accept(game, East(EastFriend));
    }

    [Fact]
    public void BIN_009_BIN_010_a_brigade_that_is_not_adjacent_to_its_sides_brigade_is_rejected()
    {
        var game = Battle();
        Get(game, WestFriend).Position = At(0, 2 + 3);
        Rejected(game, West(WestFriend), "not adjacent");
        Accept(game, West(null));
        Get(game, EastFriend).Position = At(0, 5);
        Rejected(game, East(EastFriend), "not adjacent");
    }

    [Fact]
    public void BIN_009_BIN_010_another_factions_brigade_an_unknown_brigade_or_battle_and_an_outsider_are_rejected()
    {
        var game = Battle();
        Rejected(game, West(EastFriend), "belongs to east");
        Rejected(game, West(99), "no Brigade 99");
        Rejected(game, new ReinforceCommand("west", WestFriend, null), "no pending battle");
        Rejected(game, new ReinforceCommand("north", Attacker, null), "not in this battle");
        Accept(game, West(null));
        Rejected(game, East(WestFriend), "belongs to west");
    }

    [Fact]
    public void BIN_009_the_defender_cannot_choose_before_the_attacker_has()
    {
        var game = Battle();
        Rejected(game, East(EastFriend), "attacker chooses its reinforcements first");
        Rejected(game, East(null), "attacker chooses its reinforcements first");
    }

    [Fact]
    public void BIN_009_BIN_010_each_side_chooses_only_once_whether_it_added_or_declined()
    {
        var game = Battle();
        Place(game, 5, "west", At(0, 1).Neighbours().First(n => n.DistanceTo(At(0, 0)) == 1 && n != At(1, 0)));
        Accept(game, West(WestFriend));
        Rejected(game, West(5), "already made its reinforcement choice");
        Rejected(game, West(null), "already made its reinforcement choice");
        Accept(game, East(null));
        Rejected(game, East(EastFriend), "already made its reinforcement choice");
    }

    [Fact]
    public void BIN_009_Q_BIN_06_a_brigade_already_in_a_pending_battle_cannot_be_named()
    {
        var game = Battle();
        Rejected(game, West(Attacker), "already in a pending battle");
        // A second battle holds Brigade 3 (added directly).
        Place(game, 5, "east", At(3, 5));
        game.StartBattle(WestFriend, 5);
        Rejected(game, West(WestFriend), "already in a pending battle");
    }

    [Fact]
    public void DEP_005_DLV_014_the_limit_follows_p_dep_02_from_the_data()
    {
        var one = Battle(Params.Replace("P-DEP-02 = 2", "P-DEP-02 = 1"));
        Rejected(one, West(WestFriend), "P-DEP-02");
        Accept(one, West(null));
        Rejected(one, East(EastFriend), "P-DEP-02");

        // A higher limit still lets each side name only one (BIN-009, BIN-010).
        var three = Battle(Params.Replace("P-DEP-02 = 2", "P-DEP-02 = 3"));
        Accept(three, West(WestFriend));
        Rejected(three, West(null), "already made its reinforcement choice");
    }

    [Fact]
    public void DEP_005_DLV_014_a_missing_or_zero_p_dep_02_fails_when_the_game_starts()
    {
        Assert.Throws<MissingParameterException>(() => Battle(Params.Replace("\nP-DEP-02 = 2", "")));
        Assert.Throws<ParameterFormatException>(() => Battle(Params.Replace("P-DEP-02 = 2", "P-DEP-02 = 0")));
        Assert.Equal(2, ParameterTable.LoadShipped().GetInt("P-DEP-02"));
    }

    [Fact]
    public void BIN_002_the_supply_state_of_a_joining_brigade_is_fixed_when_it_joins()
    {
        var game = Battle();
        Get(game, WestFriend).SP = 50; // changed after contact, before joining: the state at joining counts
        Accept(game, West(WestFriend));
        Accept(game, East(EastFriend));

        Get(game, WestFriend).SP = 0;
        Get(game, EastFriend).SP = 105;

        var battle = game.Battles[0];
        Assert.Equal(SupplyState.Supplied, battle.AttackerReinforcementSupply);
        Assert.Equal(SupplyState.Overextended, battle.DefenderReinforcementSupply);
    }

    [Fact]
    public void BIN_013_TRN_037_a_reinforcing_brigade_cannot_move_or_transfer_sections()
    {
        var game = Battle();
        Accept(game, West(WestFriend));
        Accept(game, East(EastFriend));
        Place(game, 5, "west", At(2, 0));

        Rejected(game, new MoveBrigadeCommand("west", WestFriend, new[] { At(2, 0).Neighbours().First(n => n.DistanceTo(At(1, 0)) == 1) }), "battle");
        Rejected(game, new TransferSectionCommand("west", WestFriend, 0, 5), "pending battle");
        Rejected(game, new TransferSectionCommand("west", 5, 0, WestFriend), "pending battle");

        Accept(game, new EndTurnCommand("west"));
        Rejected(game, new MoveBrigadeCommand("east", EastFriend, new[] { At(0, 3) }), "battle");
    }

    [Theory]
    [InlineData(WestFriend)]
    [InlineData(EastFriend)]
    public void BIN_012_a_reinforcing_brigade_that_disbands_cancels_the_battle(int friend)
    {
        var game = Battle();
        Accept(game, West(WestFriend));
        Accept(game, East(EastFriend));
        var b = Get(game, friend);

        while (game.Brigades.Contains(b)) game.RemoveSectionFromBrigade(b, 0);

        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_009_TEC_008_the_commands_are_logged_survive_json_and_replay_to_the_same_hash()
    {
        var first = Battle();
        Accept(first, West(WestFriend));
        Accept(first, East(null));
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;
        Assert.Equal(first.Log.Entries.Select(e => e.Command), log.Entries.Select(e => e.Command));

        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        var second = Battle();
        foreach (var entry in log.Entries.Skip(second.Log.Count)) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
        Assert.Equal(3, first.Log.Count);
    }
}
