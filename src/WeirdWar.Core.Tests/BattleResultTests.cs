using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleResultTests
{
    // The set-up of ReinforcementTests: West attacks from (0,0) at east on (0,1). Brigade 3 (west) is next to the attacker only,
    // Brigade 4 (east) next to the defender only. Each Section is infantry with 10 health.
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

    /// <summary>A pending battle with every choice made (BIN-005): fight, and the named reinforcements or none.</summary>
    private static GameState Battle(OfficerSetup? officers = null, Dictionary<string, string>? leaders = null, int? eastJoins = null, int? westJoins = null, string parameters = Params)
    {
        var game = Contact(officers, leaders, parameters);
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, eastJoins));
        Accept(game, new ReinforceCommand("west", Attacker, westJoins));
        return game;
    }

    /// <summary>A game with a pending battle: Brigade 2 (west) attacks Brigade 1 (east).</summary>
    private static GameState Contact(OfficerSetup? officers = null, Dictionary<string, string>? leaders = null, string parameterText = Params)
    {
        var map = MapImporter.Parse(MapJson("\"infantry\",\"infantry\",\"infantry\""));
        var types = SectionTypeTable.Parse(TypesJson);
        var parameters = ParameterTable.Parse(parameterText);
        var game = officers == null ? StartedGame.New(7, map, types, parameters) : StartedGame.New(7, map, types, parameters, officers, leaders!);
        Get(game, Defender).Position = At(0, 1);
        Place(game, WestFriend, "west", At(1, 0));
        Place(game, EastFriend, "east", At(0, 2), sp: 10);
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { At(0, 1) }));
        Assert.Single(game.Battles);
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

    private static SectionLoss Loss(int brigade, int section, int health) => new SectionLoss(brigade, section, health);

    private static BattleResultCommand Result(string faction, BattleOutcome outcome, params SectionLoss[] losses)
        => new BattleResultCommand(faction, Attacker, outcome, losses);

    private static int[] Health(GameState game, int id) => Get(game, id).Sections.Select(s => s.Health).ToArray();

    [Fact]
    public void BIN_017_DLV_013_the_losses_come_off_the_named_sections_and_the_battle_is_cleared()
    {
        var game = Battle();
        var sp = Get(game, Attacker).SP;

        Accept(game, Result("west", BattleOutcome.DefenderWins, Loss(Attacker, 0, 4), Loss(Defender, 2, 9)));

        Assert.Equal(new[] { 6, 10, 10 }, Health(game, Attacker));
        Assert.Equal(new[] { 10, 10, 1 }, Health(game, Defender));
        Assert.Empty(game.Battles);
        Assert.DoesNotContain("battle=", game.CanonicalText());
        // Map effects are later Stories: nobody moves and no SP changes.
        Assert.Equal(At(0, 0), Get(game, Attacker).Position);
        Assert.Equal(At(0, 1), Get(game, Defender).Position);
        Assert.Equal(sp, Get(game, Attacker).SP);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(25)]
    public void BIN_017_a_loss_of_at_least_a_sections_health_destroys_and_removes_it(int loss)
    {
        var game = Battle();
        Get(game, Attacker).Sections[2].Health = 7;

        // Section numbers are those before any removal, in whatever order the losses are listed.
        Accept(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, loss), Loss(Attacker, 2, 3)));

        Assert.Equal(new[] { 10, 4 }, Health(game, Attacker));
    }

    [Fact]
    public void BRG_023_a_brigade_left_with_0_sections_is_disbanded_as_wiped_out()
    {
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "haig" } });
        var game = Battle(officers: officers, leaders: new Dictionary<string, string> { ["west"] = "haig" });

        Accept(game, Result("east", BattleOutcome.DefenderWins, Loss(Attacker, 0, 10), Loss(Attacker, 1, 10), Loss(Attacker, 2, 10), Loss(Defender, 0, 1)));

        Assert.DoesNotContain(game.Brigades, b => b.Id == Attacker);
        Assert.Equal(new[] { "haig" }, game.Officers.Wounded("west"));
        Assert.Equal(new[] { 9, 10, 10 }, Health(game, Defender));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BRG_023_both_sides_can_be_wiped_out_in_a_draw()
    {
        var game = Battle();

        Accept(game, Result("west", BattleOutcome.Draw,
            Loss(Attacker, 0, 10), Loss(Attacker, 1, 10), Loss(Attacker, 2, 10), Loss(Defender, 0, 10), Loss(Defender, 1, 10), Loss(Defender, 2, 10)));

        Assert.DoesNotContain(game.Brigades, b => b.Id == Attacker || b.Id == Defender);
        Assert.Empty(game.Battles);
        Assert.False(game.IsGameOver);
    }

    [Theory]
    [InlineData("west")]
    [InlineData("east")]
    public void BIN_017_either_faction_in_the_battle_may_send_the_result(string faction)
    {
        var game = Battle();
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, Result(faction, BattleOutcome.Draw));

        Assert.Empty(game.Battles);
    }

    [Theory]
    [InlineData("north")]
    [InlineData("")]
    public void BIN_017_a_faction_not_in_the_battle_is_rejected(string faction)
        => Rejected(Battle(), Result(faction, BattleOutcome.Draw, Loss(Attacker, 0, 1)), "no pending battle"); // FOW-021

    [Fact]
    public void BIN_017_reinforcing_brigades_can_take_losses()
    {
        var game = Battle(eastJoins: EastFriend, westJoins: WestFriend);

        Accept(game, Result("east", BattleOutcome.DefenderWins, Loss(WestFriend, 1, 5), Loss(EastFriend, 0, 10)));

        Assert.Equal(new[] { 10, 5, 10 }, Health(game, WestFriend));
        Assert.Equal(new[] { 10, 10 }, Health(game, EastFriend));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_005_a_result_is_rejected_until_every_battle_choice_is_made()
    {
        var game = Contact();
        void NotYet()
        {
            Rejected(game, Result("west", BattleOutcome.Draw), "BIN-005");
            Rejected(game, Result("east", BattleOutcome.Draw, Loss(Attacker, 0, 1)), "BIN-005");
        }
        NotYet(); // the defender has not chosen
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.OfferAutoResolve));
        NotYet(); // nobody has named reinforcements
        Accept(game, new ReinforceCommand("east", Attacker, null));
        NotYet(); // the offer awaits the attacker's answer
        Accept(game, new AnswerAutoResolveCommand("west", Attacker, true));
        NotYet(); // the attacker has not named reinforcements
        Accept(game, new ReinforceCommand("west", Attacker, null));

        Accept(game, Result("west", BattleOutcome.Draw));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void VIC_007_a_draw_applies_the_losses_and_no_side_wins()
    {
        var game = Battle();

        Accept(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, 2), Loss(Defender, 0, 3)));

        Assert.Equal(8, Get(game, Attacker).Sections[0].Health);
        Assert.Equal(7, Get(game, Defender).Sections[0].Health);
        Assert.Null(game.Winner);
        Assert.False(game.IsGameOver);
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_017_no_battle_a_brigade_not_in_it_or_a_missing_section_is_rejected_and_nothing_changes()
    {
        var game = Battle();
        Rejected(game, new BattleResultCommand("west", WestFriend, BattleOutcome.Draw, new SectionLoss[0]), "no pending battle");
        // Brigade 3 has not joined, and 99 does not exist. A good loss listed first is not applied either.
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, 1), Loss(WestFriend, 0, 1)), "not in this battle");
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(99, 0, 1)), "not in this battle");
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 3, 1)), "has no Section 3");
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, -1, 1)), "has no Section -1");
        Accept(game, Result("west", BattleOutcome.Draw));
        Rejected(game, Result("west", BattleOutcome.Draw), "no pending battle");
    }

    [Fact]
    public void BIN_017_TEC_019_a_loss_below_1_a_section_named_twice_or_an_unknown_outcome_is_rejected()
    {
        var game = Battle();
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, 0)), "at least 1");
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, -5)), "at least 1");
        Rejected(game, Result("west", BattleOutcome.Draw, Loss(Attacker, 0, 1), Loss(Attacker, 0, 2)), "twice");
        Rejected(game, Result("west", (BattleOutcome)7), "no battle outcome");
    }

    [Fact]
    public void DLV_013_TEC_008_the_result_is_logged_survives_json_and_replays_to_the_same_hash()
    {
        var first = Battle();
        var command = Result("east", BattleOutcome.DefenderWins, Loss(Attacker, 0, 4), Loss(Defender, 2, 10));
        Accept(first, command);
        var registry = CommandRegistry.CreateDefault();
        Assert.Equal("{\"attacker\":2,\"faction\":\"east\",\"losses\":[{\"brigade\":2,\"health\":4,\"section\":0},{\"brigade\":1,\"health\":10,\"section\":2}],\"outcome\":\"defenderWins\",\"type\":\"battleResult\"}",
            registry.WriteCommand(command));
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;
        Assert.Equal(first.Log.Entries.Select(e => e.Command), log.Entries.Select(e => e.Command));

        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        var second = Battle();
        foreach (var entry in log.Entries.Skip(second.Log.Count)) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
        Assert.Equal(5, first.Log.Count);
    }

    [Theory]
    [InlineData("\"outcome\":\"rout\",\"losses\":[]")]
    [InlineData("\"outcome\":\"draw\"")]
    [InlineData("\"outcome\":\"draw\",\"losses\":[1]")]
    [InlineData("\"outcome\":\"draw\",\"losses\":[{\"brigade\":2,\"section\":0,\"health\":1.5}]")]
    [InlineData("\"outcome\":\"draw\",\"losses\":[{\"brigade\":2,\"section\":0,\"health\":3000000000}]")]
    public void TEC_019_a_malformed_result_is_not_read(string fields)
        => Assert.Throws<JsonException>(() => CommandRegistry.CreateDefault().ReadCommand("{\"type\":\"battleResult\",\"faction\":\"west\",\"attacker\":2," + fields + "}"));

    private static int Morale(GameState game, int id) => game.MoraleOf(Get(game, id));

    private static string With(int start, int change) =>
        Params.Replace("P-MOR-01 = 50", "P-MOR-01 = " + start).Replace("P-MOR-07 = 10", "P-MOR-07 = " + change);

    [Fact]
    public void MOR_002_a_starting_or_new_brigade_has_P_MOR_01_base_morale()
    {
        var game = Battle();

        Assert.All(game.Brigades, b => Assert.Equal(50, game.MoraleOf(b)));
        Assert.DoesNotContain("morale=", game.CanonicalText());
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(50, shipped.GetInt("P-MOR-01"));
        Assert.Equal(10, shipped.GetInt("P-MOR-07"));
        Assert.True(shipped.IsPlaceholder("P-MOR-01"));
        Assert.True(shipped.IsPlaceholder("P-MOR-07"));
        Assert.True(shipped.IsPlaceholder("P-BIN-01"));
    }

    [Theory]
    [InlineData(BattleOutcome.AttackerWins, 60, 40)]
    [InlineData(BattleOutcome.DefenderWins, 40, 60)]
    public void MOR_015_the_winners_morale_rises_and_the_losers_falls_by_the_same_points(BattleOutcome outcome, int attacker, int defender)
    {
        var game = Battle();

        Accept(game, Result("west", outcome));

        Assert.Equal(attacker, Morale(game, Attacker));
        Assert.Equal(defender, Morale(game, Defender));
        // Brigades that were not in the battle keep theirs.
        Assert.Equal(50, Morale(game, WestFriend));
        Assert.Equal(50, Morale(game, EastFriend));
    }

    [Fact]
    public void MOR_015_reinforcing_brigades_change_with_their_side()
    {
        // Interim (BT1-281): no rule says.
        var game = Battle(eastJoins: EastFriend, westJoins: WestFriend);

        Accept(game, Result("west", BattleOutcome.DefenderWins));

        Assert.Equal(40, Morale(game, WestFriend));
        Assert.Equal(60, Morale(game, EastFriend));
    }

    [Theory]
    [InlineData(95, 10, 100, 85)]
    [InlineData(5, 10, 15, 0)]
    [InlineData(100, 10, 100, 90)]
    [InlineData(0, 10, 10, 0)]
    public void MOR_016_MOR_015_morale_stays_between_0_and_100(int start, int change, int winner, int loser)
    {
        var game = Battle(parameters: With(start, change));

        Accept(game, Result("west", BattleOutcome.AttackerWins));

        Assert.Equal(winner, Morale(game, Attacker));
        Assert.Equal(loser, Morale(game, Defender));
    }

    [Fact]
    public void VIC_008_a_draw_changes_no_morale()
    {
        var game = Battle(eastJoins: EastFriend, westJoins: WestFriend);

        Accept(game, Result("west", BattleOutcome.Draw));

        Assert.All(game.Brigades, b => Assert.Equal(50, game.MoraleOf(b)));
    }

    [Fact]
    public void DLV_014_TEC_008_morale_follows_the_data_and_replays_to_the_same_hash()
    {
        GameState Run()
        {
            var game = Battle(parameters: With(70, 7));
            Accept(game, Result("west", BattleOutcome.DefenderWins));
            return game;
        }
        var first = Run();

        Assert.Equal(63, Morale(first, Attacker));
        Assert.Equal(77, Morale(first, Defender));
        Assert.Contains("morale=63", first.CanonicalText());
        Assert.Contains("morale=77", first.CanonicalText());
        Assert.Equal(first.ComputeHash(), Run().ComputeHash());
    }

    [Theory]
    [InlineData("P-MOR-01", "")]
    [InlineData("P-MOR-07", "")]
    [InlineData("P-MOR-01", "\nP-MOR-01 = -1")]
    [InlineData("P-MOR-01", "\nP-MOR-01 = 101")]
    [InlineData("P-MOR-07", "\nP-MOR-07 = -1")]
    [InlineData("P-MOR-07", "\nP-MOR-07 = 2.5")]
    public void DLV_014_TEC_019_a_missing_or_bad_morale_value_fails_at_game_start(string id, string line)
    {
        var text = Params.Replace(id == "P-MOR-01" ? "\nP-MOR-01 = 50" : "\nP-MOR-07 = 10", line);

        var error = Assert.ThrowsAny<Exception>(() => Contact(parameterText: text));

        Assert.Contains(id, error.Message);
    }

    [Fact]
    public void TEC_008_the_hash_after_an_attacker_win_is_pinned()
    {
        // First computed independently in Python (scratchpad pin299.py: the pre-result state with the retreat draw, both moves,
        // the cleared battle, the log entry and both Brigades fought=1 applied by hand), not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = Battle();

        Accept(game, Result("east", BattleOutcome.AttackerWins));

        // Re-pinned from the code when AR1-402 (spent Sections, BOM-034) was merged with VW1-390 (Brigade numbers); not an independent check.
        Assert.Equal("43590cd654bccbbc4de4f7ba82079c76871c50edb03bc20a6202919d6ecd3f18", game.ComputeHash());
    }

    [Fact]
    public void TEC_008_the_hash_after_a_result_is_pinned()
    {
        // First computed independently in Python (scratchpad pin322.py and pin280.py: the pre-result state with the losses, the cleared battle, the log entry and both Brigades fought=1 applied by hand), not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = Battle();

        Accept(game, Result("east", BattleOutcome.Draw, Loss(Attacker, 0, 4), Loss(Defender, 2, 10)));

        // Re-pinned from the code when AR1-402 (spent Sections, BOM-034) was merged with VW1-390 (Brigade numbers); not an independent check.
        Assert.Equal("65c85fb8cb66c847a0d1803cd90f06c8db6897a74316f4e54a0896a056fea5cd", game.ComputeHash());
    }
}
