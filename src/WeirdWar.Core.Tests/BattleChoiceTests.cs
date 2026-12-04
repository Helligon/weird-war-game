using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleChoiceTests
{
    // The set-up of BattleLockTests. West attacks from (0,0) at east on (0,1). Brigade 3 (west) is next to the attacker, Brigade 4 (east) next to the defender.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private const int Defender = 1, Attacker = 2, WestFriend = 3, EastFriend = 4; // map setup: east is Brigade 1, west is 2

    private static GameState NewGame()
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        game.Brigades.Single(b => b.Id == Defender).Position = At(0, 1);
        foreach (var (id, faction, at) in new[] { (WestFriend, "west", At(1, 0)), (EastFriend, "east", At(0, 2)) })
            ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, 90, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 10), new Section("infantry", 10) }));
        Assert.Equal("west", game.ActiveFaction);
        return game;
    }

    private static GameState Battle()
    {
        var game = NewGame();
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { At(0, 1) }));
        Assert.Single(game.Battles);
        return game;
    }

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static ChooseBattleCommand Fight(string faction) => new(faction, Attacker, DefenderChoice.Fight);
    private static ChooseBattleCommand Offer(string faction) => new(faction, Attacker, DefenderChoice.OfferAutoResolve);
    private static AnswerAutoResolveCommand Answer(string faction, bool accept) => new(faction, Attacker, accept);

    private static ReinforceCommand NoReinforcement(string faction) => new(faction, Attacker, null);

    private static void Rejected(GameState game, ICommand command, string reason)
    {
        var text = game.CanonicalText();
        var logged = game.Log.Count;
        var result = game.ApplyCommand(command);
        Assert.False(result.Accepted);
        Assert.Contains(reason, result.Reason);
        Assert.Equal(text, game.CanonicalText());
        Assert.Equal(logged, game.Log.Count);
    }

    [Fact]
    public void BIN_005_a_new_battle_has_no_choice_yet_and_hashes_without_one()
    {
        var game = Battle();
        Assert.Equal(BattleMode.Undecided, Assert.Single(game.Battles).Mode);
        Assert.DoesNotContain("mode=", game.CanonicalText());
    }

    [Fact]
    public void BIN_005_the_defender_chooses_fight_and_the_battle_waits_for_its_result()
    {
        var game = Battle();
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, Fight("east"));

        Assert.Equal(BattleMode.Fight, Assert.Single(game.Battles).Mode);
        Assert.Contains("battle=2,1 supply=WellSupplied,WellSupplied mode=Fight\n", game.CanonicalText());
        Accept(game, NoReinforcement("east"));
        Accept(game, NoReinforcement("west"));
        Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.Draw, new SectionLoss[0]));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_005_an_offer_waits_for_the_attackers_answer_and_BIN_004_is_not_auto_resolve_with_one_side_agreed()
    {
        var game = Battle();

        Accept(game, Offer("east"));

        Assert.Equal(BattleMode.AutoResolveOffered, Assert.Single(game.Battles).Mode);
        Assert.Contains(" mode=AutoResolveOffered\n", game.CanonicalText());
    }

    [Theory]
    [InlineData(true, BattleMode.AutoResolve)]
    [InlineData(false, BattleMode.Fight)]
    public void BIN_004_the_attacker_accepts_or_insists_and_the_battle_waits_for_its_result(bool accept, BattleMode expected)
    {
        var game = Battle();
        Accept(game, Offer("east"));
        Accept(game, NoReinforcement("east"));

        Accept(game, Answer("west", accept));

        Assert.Equal(expected, Assert.Single(game.Battles).Mode);
        Accept(game, NoReinforcement("west"));
        Accept(game, new BattleResultCommand("east", Attacker, BattleOutcome.Draw, new SectionLoss[0]));
        Assert.Empty(game.Battles);
    }

    [Theory] // FOW-021: a Faction outside the battle is told what an unknown Brigade id would get
    [InlineData("west", "BIN-005")]
    [InlineData("north", "no pending battle")]
    [InlineData("", "no pending battle")]
    public void BIN_005_only_the_defender_may_choose(string faction, string reason)
    {
        Rejected(Battle(), Fight(faction), reason);
        Rejected(Battle(), Offer(faction), reason);
    }

    [Theory] // FOW-021: a Faction outside the battle is told what an unknown Brigade id would get
    [InlineData("east", "BIN-004")]
    [InlineData("north", "no pending battle")]
    [InlineData("", "no pending battle")]
    public void BIN_004_only_the_attacker_may_answer_an_offer(string faction, string reason)
    {
        var game = Battle();
        Accept(game, Offer("east"));
        Rejected(game, Answer(faction, true), reason);
        Rejected(game, Answer(faction, false), reason);
    }

    [Fact]
    public void BIN_004_BIN_005_an_answer_without_an_offer_is_rejected()
    {
        var game = Battle();
        Rejected(game, Answer("west", true), "no offer");
        Accept(game, Fight("east"));
        Rejected(game, Answer("west", true), "no offer");
        Rejected(game, Answer("west", false), "no offer");
    }

    [Fact]
    public void BIN_004_BIN_005_neither_choice_can_be_repeated_or_changed()
    {
        var fight = Battle();
        Accept(fight, Fight("east"));
        Rejected(fight, Fight("east"), "already chosen");
        Rejected(fight, Offer("east"), "already chosen");

        var offer = Battle();
        Accept(offer, Offer("east"));
        Accept(offer, NoReinforcement("east"));
        Rejected(offer, Offer("east"), "already chosen");
        Rejected(offer, Fight("east"), "already chosen");
        Accept(offer, Answer("west", false));
        Rejected(offer, Answer("west", true), "no offer");
        Rejected(offer, Offer("east"), "already chosen");
    }

    [Fact]
    public void BIN_005_no_battle_or_an_unknown_choice_is_rejected()
    {
        Rejected(NewGame(), Fight("east"), "no pending battle");
        Rejected(NewGame(), Answer("west", true), "no pending battle");
        Rejected(Battle(), new ChooseBattleCommand("east", WestFriend, DefenderChoice.Fight), "no pending battle");
        Rejected(Battle(), new ChooseBattleCommand("east", Attacker, (DefenderChoice)7), "no battle choice");
    }

    [Fact]
    public void BIN_014_the_choices_are_accepted_while_the_game_is_locked_and_do_not_unlock_it()
    {
        var game = Battle();
        Accept(game, Offer("east"));
        Accept(game, NoReinforcement("east"));
        Accept(game, Answer("west", true));
        Rejected(game, new EndTurnCommand("west"), "BIN-014");
    }

    [Fact]
    public void TEC_008_DLV_013_the_choices_are_logged_survive_json_and_replay_to_the_same_hash()
    {
        var first = Battle();
        Accept(first, Offer("east"));
        Accept(first, NoReinforcement("east"));
        Accept(first, Answer("west", true));
        var registry = CommandRegistry.CreateDefault();
        Assert.Equal("{\"attacker\":2,\"choice\":\"offerAutoResolve\",\"faction\":\"east\",\"type\":\"chooseBattle\"}", registry.WriteCommand(Offer("east")));
        Assert.Equal("{\"answer\":\"accept\",\"attacker\":2,\"faction\":\"west\",\"type\":\"answerAutoResolve\"}", registry.WriteCommand(Answer("west", true)));
        foreach (var command in new ICommand[] { Fight("east"), Offer("east"), Answer("west", true), Answer("west", false) })
            Assert.Equal(command, registry.ReadCommand(registry.WriteCommand(command)));
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;
        Assert.Equal(4, log.Entries.Count);

        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        var second = NewGame();
        foreach (var entry in log.Entries) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }

    [Fact]
    public void TEC_008_the_hash_after_an_agreed_auto_resolve_is_pinned()
    {
        // First computed independently in Python (scratchpad pin322.py: the pre-choice state with the mode, the declined reinforcement and the three log entries applied by hand), not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = Battle();

        Accept(game, Offer("east"));
        Accept(game, NoReinforcement("east"));
        Accept(game, Answer("west", true));

        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("e0a1364a802f8e411efde0616b4117b7c8b30f6b48358208121ce62e1ac91105", game.ComputeHash());
    }

    [Theory]
    [InlineData("\"type\":\"chooseBattle\",\"attacker\":2")]
    [InlineData("\"type\":\"chooseBattle\",\"attacker\":2,\"choice\":\"retreat\"")]
    [InlineData("\"type\":\"chooseBattle\",\"attacker\":3000000000,\"choice\":\"fight\"")]
    [InlineData("\"type\":\"answerAutoResolve\",\"attacker\":2")]
    [InlineData("\"type\":\"answerAutoResolve\",\"attacker\":2,\"answer\":true")]
    public void TEC_019_a_malformed_choice_is_not_read(string fields)
        => Assert.Throws<JsonException>(() => CommandRegistry.CreateDefault().ReadCommand("{\"faction\":\"east\"," + fields + "}"));

    // ---- FOW-016: the battle view shows the defender's choice and the attacker's answer (BT1-345)

    private static void BothSee(GameState game, DefenderChoice? choice, bool? accepted)
    {
        var hash = game.ComputeHash();
        foreach (var faction in new[] { "east", "west" })
        {
            var battle = Assert.Single(game.FogOfWar!.ViewFor(game, faction).Battles);
            Assert.Equal(choice, battle.DefenderChoice);
            Assert.Equal(accepted, battle.AttackerAccepted);
        }
        Assert.Equal(hash, game.ComputeHash()); // TEC-008
    }

    [Fact]
    public void FOW_016_before_a_choice_the_view_shows_none()
        => BothSee(Battle(), null, null);

    [Fact]
    public void FOW_016_both_factions_see_that_the_defender_chose_fight()
    {
        var game = Battle();
        Accept(game, Fight("east"));
        BothSee(game, DefenderChoice.Fight, null);
    }

    [Fact]
    public void FOW_016_both_factions_see_the_offer_before_it_is_answered()
    {
        var game = Battle();
        Accept(game, Offer("east"));
        BothSee(game, DefenderChoice.OfferAutoResolve, null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FOW_016_both_factions_see_the_attackers_answer(bool accept)
    {
        var game = Battle();
        Accept(game, Offer("east"));
        Accept(game, NoReinforcement("east"));
        Accept(game, Answer("west", accept));
        BothSee(game, DefenderChoice.OfferAutoResolve, accept);
    }

    [Fact]
    public void FOW_016_a_faction_not_in_the_battle_sees_nothing_of_the_choices()
    {
        var game = Battle();
        Accept(game, Offer("east"));
        // A map holds two Factions, so a third viewer is added to the state directly.
        ((List<FactionState>)game.Factions).Add(new FactionState("north", 0, 0));
        Assert.Empty(game.FogOfWar!.ViewFor(game, "north").Battles);
    }

    [Fact]
    public void FOW_016_TEC_008_that_the_attacker_insisted_is_part_of_the_pinned_state_hash()
    {
        // First computed independently in Python (scratchpad pin345.py: the base code's canonical text after the same commands, with " offered" added after the mode).
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = Battle();

        Accept(game, Offer("east"));
        Accept(game, NoReinforcement("east"));
        Accept(game, Answer("west", false));

        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("899febd311397e42b0d2463a2961bf64293036a5f6aa123324eb9ca593811a62", game.ComputeHash());
    }
}
