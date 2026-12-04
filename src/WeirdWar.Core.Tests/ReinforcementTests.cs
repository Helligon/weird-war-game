using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ReinforcementTests
{
    // The map of ContactTests. West attacks from (0,0) at east on (0,1), the attacked hex. Brigades 3 (west) and 4 (east) are
    // next to the attacked hex. They are placed directly: no command places a Brigade.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private static string MapJson(string westSections) =>
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"terrain\":{\"mountain\":[[1,0]],\"sea\":[[0,6]],\"river\":[[2,2]]}," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[" + westSections + "]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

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

    private static ChooseBattleCommand Fight() => new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight);
    private static ChooseBattleCommand Offer() => new ChooseBattleCommand("east", Attacker, DefenderChoice.OfferAutoResolve);

    /// <summary>A pending battle in which the defender has chosen Fight, so it names its reinforcements next.</summary>
    private static GameState Chosen(string parameters = Params)
    {
        var game = Battle(parameters);
        Accept(game, Fight());
        return game;
    }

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
    public void BIN_005_BIN_009_neither_side_may_name_before_the_defender_has_chosen()
    {
        var game = Battle();
        Rejected(game, East(EastFriend), "defender chooses Fight or Offer auto-resolve first");
        Rejected(game, East(null), "defender chooses Fight or Offer auto-resolve first");
        Rejected(game, West(WestFriend), "defender chooses Fight or Offer auto-resolve first");
        Rejected(game, West(null), "defender chooses Fight or Offer auto-resolve first");
    }

    [Theory]
    [InlineData(DefenderChoice.Fight)]
    [InlineData(DefenderChoice.OfferAutoResolve)]
    public void BIN_009_after_either_choice_the_defender_names_before_the_attacker_during_the_attackers_turn(DefenderChoice choice)
    {
        var game = Battle();
        Accept(game, new ChooseBattleCommand("east", Attacker, choice));
        Rejected(game, West(WestFriend), "defender names its reinforcements first");
        Rejected(game, West(null), "defender names its reinforcements first");
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, East(EastFriend));

        Assert.Equal(EastFriend, game.Battles[0].DefenderReinforcementId);
        Assert.Null(game.Battles[0].AttackerReinforcementId);
        Assert.Contains(" defenderjoin=4:Overextended\n", game.CanonicalText());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BIN_004_BIN_010_the_attacker_answers_an_offer_after_the_defenders_reinforcement_and_before_its_own(bool accept)
    {
        var game = Battle();
        Accept(game, Offer());
        var answer = new AnswerAutoResolveCommand("west", Attacker, accept);
        Rejected(game, answer, "defender names its reinforcements first");
        Accept(game, East(null));
        Rejected(game, West(WestFriend), "answers the offer");
        Rejected(game, West(null), "answers the offer");

        Accept(game, answer);
        Accept(game, West(WestFriend));

        Assert.Equal(WestFriend, game.Battles[0].AttackerReinforcementId);
    }

    [Fact]
    public void BIN_010_the_attacker_names_a_brigade_next_to_the_attacked_hex_even_if_not_next_to_the_attacking_brigade()
    {
        var game = Chosen();
        Get(game, WestFriend).Position = At(1, 1);
        Assert.Equal(1, At(1, 1).DistanceTo(At(0, 1)));
        Assert.NotEqual(1, At(1, 1).DistanceTo(At(0, 0)));
        Accept(game, East(null));

        Accept(game, West(WestFriend));

        Assert.Equal(WestFriend, game.Battles[0].AttackerReinforcementId);
        Assert.Contains("battle=2,1 supply=WellSupplied,WellSupplied mode=Fight attackerjoin=3:WellSupplied defenderjoin=none\n", game.CanonicalText());
    }

    [Fact]
    public void BIN_010_a_brigade_next_to_the_attacking_brigade_but_not_the_attacked_hex_is_rejected()
    {
        var game = Chosen();
        Accept(game, East(null));
        Get(game, WestFriend).Position = At(0, -1); // set directly: the map has no such hex
        Assert.Equal(1, At(0, -1).DistanceTo(At(0, 0)));
        Assert.Equal(2, At(0, -1).DistanceTo(At(0, 1)));

        Rejected(game, West(WestFriend), "not adjacent to the attacked hex");
    }

    [Fact]
    public void BIN_009_the_defenders_reinforcement_must_be_next_to_the_attacked_hex()
    {
        var game = Chosen();
        Get(game, EastFriend).Position = At(0, 5);
        Rejected(game, East(EastFriend), "not adjacent to the attacked hex");
    }

    [Fact]
    public void BIN_009_BIN_010_a_brigade_already_in_the_battle_cannot_be_named_as_reinforcements()
    {
        var game = Chosen();
        Rejected(game, East(Defender), "already in this battle");
        Accept(game, East(null));
        Rejected(game, West(Attacker), "already in this battle"); // it stands next to the attacked hex
    }

    [Fact]
    public void BIN_009_BIN_010_another_factions_brigade_an_unknown_brigade_or_battle_and_an_outsider_are_rejected()
    {
        var game = Chosen();
        Rejected(game, East(WestFriend), "no Brigade 3");
        Rejected(game, East(99), "no Brigade 99");
        Rejected(game, new ReinforceCommand("east", WestFriend, null), "no pending battle");
        Rejected(game, new ReinforceCommand("north", Attacker, null), "no pending battle"); // FOW-021
        Accept(game, East(null));
        Rejected(game, West(EastFriend), "no Brigade 4");
    }

    [Fact]
    public void BIN_009_BIN_010_each_side_chooses_only_once_whether_it_added_or_declined()
    {
        var game = Chosen();
        Place(game, 5, "east", At(1, 1));
        Accept(game, East(EastFriend));
        Rejected(game, East(5), "already made its reinforcement choice");
        Rejected(game, East(null), "already made its reinforcement choice");
        Accept(game, West(null));
        Rejected(game, West(WestFriend), "already made its reinforcement choice");
    }

    [Theory]
    [InlineData(BattleOutcome.Draw)]
    [InlineData(BattleOutcome.AttackerWins)]
    public void BIN_015_a_reinforcing_brigade_does_not_move_when_the_battle_is_settled(BattleOutcome outcome)
    {
        var game = Chosen();
        Accept(game, East(EastFriend));
        Accept(game, West(WestFriend));

        Accept(game, new BattleResultCommand("west", Attacker, outcome, new SectionLoss[0]));

        Assert.Empty(game.Battles);
        Assert.Equal(At(1, 0), Get(game, WestFriend).Position);
        Assert.Equal(At(0, 2), Get(game, EastFriend).Position);
    }

    [Theory]
    [InlineData("west", "east")]
    [InlineData("east", "west")]
    public void FOW_016_a_faction_sees_the_other_sides_reinforcing_brigades_hex_and_nothing_more_of_it(string viewer, string other)
    {
        var game = Chosen();
        ViewBattle Seen() => Assert.Single(game.FogOfWar!.ViewFor(game, viewer).Battles);
        Assert.Null(Seen().EnemyReinforcementPosition);
        Accept(game, East(EastFriend));
        Accept(game, West(WestFriend));
        var hash = game.ComputeHash();

        var seen = Seen();

        Assert.Equal(Get(game, other == "west" ? WestFriend : EastFriend).Position, seen.EnemyReinforcementPosition);
        Assert.Equal(viewer == "west" ? Attacker : Defender, seen.OwnBrigadeId);
        // FOW-016, DEC-143, DEC-145: the whole of the battle view. No supply state, no enemy Brigade id, nothing else of the reinforcement.
        Assert.Equal(new[] { "AttackerAccepted", "AttackerFaction", "AttackerPosition", "DefenderChoice", "DefenderFaction", "DefenderPosition", "EnemyReinforcementPosition", "OwnBrigadeId" },
            typeof(ViewBattle).GetProperties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void FOW_016_a_side_that_declined_shows_no_reinforcement()
    {
        var game = Chosen();
        Accept(game, East(null));
        Accept(game, West(null));
        foreach (var faction in new[] { "west", "east" })
            Assert.Null(Assert.Single(game.FogOfWar!.ViewFor(game, faction).Battles).EnemyReinforcementPosition);
    }

    [Fact]
    public void DEP_005_DLV_014_the_limit_follows_p_dep_02_from_the_data()
    {
        var one = Chosen(Params.Replace("P-DEP-02 = 2", "P-DEP-02 = 1"));
        Rejected(one, East(EastFriend), "P-DEP-02");
        Accept(one, East(null));
        Rejected(one, West(WestFriend), "P-DEP-02");

        // A higher limit still lets each side name only one (BIN-009, BIN-010).
        var three = Chosen(Params.Replace("P-DEP-02 = 2", "P-DEP-02 = 3"));
        Accept(three, East(EastFriend));
        Rejected(three, East(null), "already made its reinforcement choice");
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
        var game = Chosen();
        Get(game, WestFriend).SP = 50; // changed after contact, before joining: the state at joining counts
        Accept(game, East(EastFriend));
        Accept(game, West(WestFriend));

        Get(game, WestFriend).SP = 0;
        Get(game, EastFriend).SP = 105;

        var battle = game.Battles[0];
        Assert.Equal(SupplyState.Supplied, battle.AttackerReinforcementSupply);
        Assert.Equal(SupplyState.Overextended, battle.DefenderReinforcementSupply);
    }

    [Fact]
    public void BIN_009_TEC_008_the_commands_are_logged_survive_json_and_replay_to_the_same_hash()
    {
        var first = Battle();
        Accept(first, Offer());
        Accept(first, East(EastFriend));
        Accept(first, new AnswerAutoResolveCommand("west", Attacker, false));
        Accept(first, West(WestFriend));
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;
        Assert.Equal(first.Log.Entries.Select(e => e.Command), log.Entries.Select(e => e.Command));

        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        var second = Battle();
        foreach (var entry in log.Entries.Skip(second.Log.Count)) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
        Assert.Equal(5, first.Log.Count);
    }
}
