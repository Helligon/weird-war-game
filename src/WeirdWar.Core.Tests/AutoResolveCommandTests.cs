using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class AutoResolveCommandTests
{
    // The set-up of BattleResultTests: West (Brigade 2) attacks East (Brigade 1) on plain ground; 3 (west) and 4 (east) may reinforce.
    private static string Type(string id, int attack) =>
        "\"" + id + "\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":100,\"health\":100,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":" + attack + ",\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}";

    private static readonly string TypesJson = "{\"version\":1,\"sectionTypes\":{" + Type("infantry", 10) + "," + Type("thrall", 10) + "}}";

    // Attack 1: nobody is destroyed or routed in 6 rounds, so each side loses exactly 18 health in all.
    private static readonly string WeakTypesJson = TypesJson.Replace("\"attack\":10", "\"attack\":1");

    private const string MapJson =
        "{\"version\":1,\"width\":4,\"height\":10,\"terrain\":{\"mountain\":[[1,0]],\"sea\":[[0,6]],\"river\":[[2,2]]}," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"},{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}},\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Shipped = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n"
        + "P-HIE-03 = 0.25\nP-BIN-04 = 0\nP-BIN-05 = 6\nP-BIN-06 = 10\nP-BIN-07 = 2\nP-MOR-02 = 20\nP-MOR-03 = 5\nP-ROS-02 = 1\nP-VIC-01 = 0.25\nP-VIC-03 = 2\nP-MAP-08 = morale=10 defence=10\nP-SUP-05 = 10\nP-SUP-07 = -10";

    private const int Defender = 1, Attacker = 2, WestFriend = 3, EastFriend = 4;

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static Brigade Get(GameState game, int id) => game.Brigades.Single(b => b.Id == id);

    private static void Place(GameState game, int id, string faction, HexCoord at, int sp)
        => ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, sp, at,
            new List<Section> { new("infantry", 100), new("infantry", 100), new("infantry", 100) }));

    private static GameState Contact(ulong seed = 7, int attackerSp = 90, string? types = null, string parameters = Shipped)
    {
        var game = StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(types ?? TypesJson), ParameterTable.Parse(parameters));
        Get(game, Defender).Position = At(0, 1);
        Get(game, Attacker).SP = attackerSp;
        Place(game, WestFriend, "west", At(1, 0), 90);
        Place(game, EastFriend, "east", At(0, 2), 10);
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { At(0, 1) }));
        return game;
    }

    private static GameState Agreed(ulong seed = 7, int? eastJoins = null, int? westJoins = null, Action<GameState>? before = null, string? types = null, string parameters = Shipped)
    {
        var game = Contact(seed, types: types, parameters: parameters);
        before?.Invoke(game);
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.OfferAutoResolve));
        Accept(game, new ReinforceCommand("east", Attacker, eastJoins));
        Accept(game, new AnswerAutoResolveCommand("west", Attacker, true));
        Accept(game, new ReinforceCommand("west", Attacker, westJoins));
        return game;
    }

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Rejected(GameState game, string faction, string reason)
    {
        var hash = game.ComputeHash();
        var result = game.ApplyCommand(new AutoResolveCommand(faction, Attacker));
        Assert.False(result.Accepted);
        Assert.Contains(reason, result.Reason);
        Assert.Equal(hash, game.ComputeHash());
    }

    private static void SetHealth(GameState game, int id, int health)
    {
        foreach (var s in Get(game, id).Sections) s.Health = health;
    }

    private static AutoResolveSummary Resolve(GameState game, string faction = "west")
    {
        Accept(game, new AutoResolveCommand(faction, Attacker));
        return AutoResolveSummary.For(game, "west")!;
    }

    private static AutoResolveBrigade Input(GameState game, int id)
        => game.AutoResolve.Input(game, game.Battles[0], Get(game, id));

    [Theory]
    [InlineData("west")]
    [InlineData("east")]
    public void BIN_004_either_side_settles_an_agreed_battle(string faction)
    {
        var game = Agreed();
        Accept(game, new AutoResolveCommand(faction, Attacker));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_004_BIN_005_it_is_rejected_until_both_agree_and_every_choice_is_made()
    {
        var game = Contact();
        Rejected(game, "west", "BIN-004"); // no offer
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.OfferAutoResolve));
        Rejected(game, "east", "BIN-004");
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Rejected(game, "west", "BIN-004"); // unanswered
        Accept(game, new AnswerAutoResolveCommand("west", Attacker, true));
        Rejected(game, "west", "BIN-005"); // choices still to make
        Rejected(game, "north", "no pending battle");
    }

    [Fact]
    public void BIN_004_it_is_rejected_when_the_attacker_insisted_on_fighting()
    {
        var game = Contact();
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.OfferAutoResolve));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new AnswerAutoResolveCommand("west", Attacker, false));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        Rejected(game, "west", "BIN-004");
    }

    [Theory]
    [InlineData(100, 20)] // attacker wins
    [InlineData(20, 100)] // defender wins
    public void BIN_019_the_result_is_applied_as_the_same_typed_result(int attackerHealth, int defenderHealth)
    {
        void Weaken(GameState g) { SetHealth(g, Attacker, attackerHealth); SetHealth(g, Defender, defenderHealth); }
        var auto = Agreed(before: Weaken);
        var typed = Agreed(before: Weaken);

        var summary = Resolve(auto);
        var losses = summary.Brigades.SelectMany(b => b.Sections.Where(s => s.HealthLost > 0)
            .Select(s => new SectionLoss(b.BrigadeId, s.Index, s.HealthLost)));
        Accept(typed, new BattleResultCommand("west", Attacker, summary.Outcome, losses));

        string State(GameState g) => string.Join(";", g.Brigades.Select(b => b.Id + " " + b.Position + " " + g.MoraleOf(b) + " " + b.FoughtTurn + " "
            + string.Join(",", b.Sections.Select(s => s.Health))));
        // A retreat hex is drawn at random after the rounds, so only the retreating Brigade's hex may differ.
        if (summary.Outcome != BattleOutcome.AttackerWins) Assert.Equal(State(typed), State(auto));
        else
        {
            string Sections(GameState g) => string.Join(";", g.Brigades.Select(b => b.Id + " " + g.MoraleOf(b) + " " + b.FoughtTurn + " "
                + string.Join(",", b.Sections.Select(s => s.Health))));
            Assert.Equal(Sections(typed), Sections(auto));
            Assert.Equal(Get(typed, Attacker).Position, Get(auto, Attacker).Position);
        }
    }

    [Fact]
    public void BIN_025_TRN_013_a_losing_defender_retreats_and_the_attacker_moves_in()
    {
        var game = Agreed(types: WeakTypesJson);
        SetHealth(game, Defender, 90);
        var summary = Resolve(game);

        Assert.Equal(BattleOutcome.AttackerWins, summary.Outcome);
        Assert.NotEqual(At(0, 1), Get(game, Defender).Position);
        Assert.Equal(At(0, 1), Get(game, Attacker).Position);
    }

    [Theory]
    [InlineData(90, BattleOutcome.DefenderWins)]
    [InlineData(100, BattleOutcome.Draw)]
    public void BIN_025_TRN_015_VIC_008_a_losing_attacker_stays_and_equal_totals_move_nobody(int attackerHealth, BattleOutcome expected)
    {
        var game = Agreed(types: WeakTypesJson);
        SetHealth(game, Attacker, attackerHealth);
        Assert.Equal(expected, Resolve(game).Outcome);
        Assert.Equal(At(0, 0), Get(game, Attacker).Position);
        Assert.Equal(At(0, 1), Get(game, Defender).Position);
    }

    [Fact]
    public void MOR_004_BIN_022_each_Brigade_starts_with_its_base_morale_and_plain_ground_gives_no_bonus()
    {
        var game = Agreed(before: g => g.ChangeMorale(Get(g, Attacker), 7));
        // Both start Well Supplied (90 of 105).
        Assert.Equal(67, Input(game, Attacker).Morale);
        Assert.Equal(60, Input(game, Defender).Morale);
        Assert.Equal(0m, Input(game, Defender).DefenceBonus);
    }

    [Theory]
    [InlineData(90, 100, 100)]
    [InlineData(90, 50, 60)]
    [InlineData(50, 50, 50)]
    [InlineData(10, 50, 40)]
    [InlineData(10, 5, 0)]
    public void SUP_003_supply_at_the_start_of_the_battle_changes_starting_morale_only(int sp, int baseMorale, int expected)
    {
        var game = Contact(attackerSp: sp);
        game.ChangeMorale(Get(game, Attacker), baseMorale - 50);
        Get(game, Attacker).SP = 50; // BIN-002: later changes do not count

        Assert.Equal(expected, Input(game, Attacker).Morale);
        Assert.Equal(baseMorale, game.MoraleOf(Get(game, Attacker)));
    }

    [Fact]
    public void BIN_022_a_defender_on_trenches_gets_P_MAP_08_and_the_attacker_and_reinforcement_do_not()
    {
        var game = Agreed(eastJoins: EastFriend, before: g => { g.AddTrenches(At(0, 1)); g.AddTrenches(At(0, 0)); g.AddTrenches(At(0, 2)); });

        Assert.Equal((70, 0.10m, 1), (Input(game, Defender).Morale, Input(game, Defender).DefenceBonus, Input(game, Defender).JoinsRound));
        Assert.Equal((60, 0m, 1), (Input(game, Attacker).Morale, Input(game, Attacker).DefenceBonus, Input(game, Attacker).JoinsRound));
        // The reinforcement has its own supply state (SP 10: Overextended).
        Assert.Equal((40, 0m, 2), (Input(game, EastFriend).Morale, Input(game, EastFriend).DefenceBonus, Input(game, EastFriend).JoinsRound));
    }

    private static AutoResolveRules Rules() => new(ParameterTable.Parse(Shipped), SectionTypeTable.Parse(TypesJson));

    private static AutoResolveBrigade Side(int health, int joins = 1) => new(new[] { new Section("infantry", health) }, 100, 0m, joins);

    [Fact]
    public void BIN_022_defence_points_reduce_the_damage_taken()
    {
        int Left(decimal bonus) => Rules().Resolve(new[] { Side(100) },
            new[] { new AutoResolveBrigade(new[] { new Section("infantry", 100) }, 100, bonus) }, new SeededRandom(1)).SecondHealth[0];

        Assert.Equal(40, Left(0m)); // 6 rounds of 10
        Assert.Equal(46, Left(0.10m)); // 6 rounds of 9
    }

    [Fact]
    public void BIN_022_a_reinforcement_neither_fires_nor_is_targeted_before_its_round()
    {
        var late = Rules().Resolve(new[] { Side(100), Side(100, joins: 7) }, new[] { Side(100) }, new SeededRandom(1));
        Assert.Equal(100, late.FirstHealth[1]);
        Assert.Equal(40, late.SecondHealth[0]); // only one Section fired for 6 rounds

        var joined = Rules().Resolve(new[] { Side(100), Side(100, joins: 2) }, new[] { Side(100) }, new SeededRandom(1));
        Assert.True(joined.SecondHealth[0] < late.SecondHealth[0]); // it fires from round 2

        var before = Rules().Resolve(new[] { Side(100), Side(100, joins: 2) }, new[] { Side(10) }, new SeededRandom(1));
        Assert.Equal(1, before.Rounds); // over before it arrives
        Assert.Equal(100, before.FirstHealth[1]);
    }

    [Fact]
    public void BIN_022_a_side_with_a_reinforcement_still_to_arrive_has_not_lost()
    {
        var result = Rules().Resolve(new[] { Side(5), Side(100, joins: 2) }, new[] { Side(30) }, new SeededRandom(1));

        Assert.Equal(AutoResolveOutcome.FirstWins, result.Outcome);
        Assert.Equal(0, result.FirstHealth[0]);
        Assert.Equal(0, result.SecondHealth[0]);
        Assert.Equal(3, result.Rounds);
    }

    [Fact]
    public void BIN_023_the_summary_is_given_after_to_the_two_sides_only()
    {
        var game = Agreed(westJoins: WestFriend, before: g => SetHealth(g, Defender, 10));
        Assert.Null(AutoResolveSummary.For(game, "west"));
        Assert.Null(AutoResolveSummary.For(game, "east"));

        var summary = Resolve(game);

        Assert.Same(summary, AutoResolveSummary.For(game, "east"));
        Assert.Null(AutoResolveSummary.For(game, "north"));
        Assert.Equal(BattleOutcome.AttackerWins, summary.Outcome);
        Assert.InRange(summary.Rounds, 1, 6);
        Assert.Equal(new[] { Attacker, WestFriend, Defender }, summary.Brigades.Select(b => b.BrigadeId));
        var wiped = summary.Brigades.Single(b => b.BrigadeId == Defender).Sections;
        Assert.All(wiped, s => Assert.True(s.Destroyed && !s.Routed && s.HealthLost == 10));
        Assert.DoesNotContain(game.Brigades, b => b.Id == Defender);
        Assert.Contains(game.EventsFor("east").SelectMany(e => e.Results), r => r.Kind == EventResultKind.BattleLost);
        Assert.Contains("autoresolve=", game.CanonicalText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BIN_023_a_later_battle_ended_another_way_clears_the_summary(bool retreat)
    {
        var game = Agreed(types: WeakTypesJson);
        Resolve(game); // equal totals: nobody moves
        Assert.NotNull(AutoResolveSummary.For(game, "west"));
        // A second battle, placed directly: the attacker has already moved and fought this turn.
        game.StartBattle(Attacker, Defender);
        Assert.NotNull(AutoResolveSummary.For(game, "west")); // still the latest finished one

        if (retreat) Accept(game, BattleChoices.Next(game)!.Retreats[0].Command);
        else
        {
            Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
            Accept(game, new ReinforceCommand("east", Attacker, null));
            Accept(game, new ReinforceCommand("west", Attacker, null));
            Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.Draw, new SectionLoss[0]));
        }

        Assert.Null(AutoResolveSummary.For(game, "west"));
        Assert.DoesNotContain("autoresolve=", game.CanonicalText());
    }

    [Fact]
    public void BIN_020_DLV_013_a_replayed_auto_resolve_gives_the_same_state_hash()
    {
        var first = Agreed();
        Accept(first, new AutoResolveCommand("east", Attacker));
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;
        var second = Contact();
        foreach (var entry in log.Entries.Skip(second.Log.Count)) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }

    // Any damaged Section routs, and attack 1 destroys nobody.
    private static readonly string RoutingParameters = Shipped.Replace("P-MOR-02 = 20\nP-MOR-03 = 5", "P-MOR-02 = 100\nP-MOR-03 = 0");

    // Moves the random stream on, so each try rolls differently.
    private static Action<GameState> Skip(int draws) => g => { for (var i = 0; i < draws; i++) g.Random.NextInt(100); };

    // Settles a battle and checks each Brigade's base morale: the win or loss change, then 2 less per routed Section.
    private static AutoResolveSummary CheckMorale(GameState game, int baseMorale)
    {
        foreach (var b in game.Brigades) game.ChangeMorale(b, baseMorale - game.MoraleOf(b));
        var summary = Resolve(game);
        foreach (var b in summary.Brigades)
        {
            var change = summary.Outcome == BattleOutcome.Draw ? 0
                : b.Attacking == (summary.Outcome == BattleOutcome.AttackerWins) ? 10 : -10;
            var expected = Math.Clamp(Math.Clamp(baseMorale + change, 0, 100) - 2 * b.Sections.Count(s => s.Routed), 0, 100);
            Assert.Equal(expected, game.MoraleOf(Get(game, b.BrigadeId)));
        }
        return summary;
    }

    [Theory]
    [InlineData(50)]
    [InlineData(1)] // not below 0
    public void VIC_009_each_escaped_routed_Section_lowers_base_morale_in_a_draw(int baseMorale)
    {
        var drawRouted = false;
        for (var draws = 0; draws < 200 && !drawRouted; draws++)
        {
            var game = Agreed(before: Skip(draws), types: WeakTypesJson, parameters: RoutingParameters);
            var summary = CheckMorale(game, baseMorale);
            drawRouted = summary.Outcome == BattleOutcome.Draw && summary.Brigades.Any(b => b.Sections.Count(s => s.Routed) > 1);
        }

        Assert.True(drawRouted);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(99)] // the win stops at 100 before the penalty
    public void VIC_009_MOR_015_it_applies_on_top_of_a_win_or_loss_to_the_winner_too(int baseMorale)
    {
        var winnerRouted = false;
        for (var draws = 0; draws < 200 && !winnerRouted; draws++)
        {
            var game = Agreed(westJoins: WestFriend, before: Skip(draws), types: WeakTypesJson, parameters: RoutingParameters);
            var summary = CheckMorale(game, baseMorale);
            winnerRouted = summary.Outcome != BattleOutcome.Draw && summary.Brigades.Any(b =>
                b.Attacking == (summary.Outcome == BattleOutcome.AttackerWins) && b.Sections.Count(s => s.Routed) > 1);
        }

        Assert.True(winnerRouted);
    }

    [Fact]
    public void VIC_009_a_typed_result_changes_nothing_extra()
    {
        var game = Agreed(parameters: RoutingParameters);
        Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.Draw, new[] { new SectionLoss(Attacker, 0, 90) }));

        Assert.All(game.Brigades, b => Assert.Equal(50, game.MoraleOf(b)));
    }

    [Fact]
    public void DLV_014_the_shipped_values_are_placeholders()
    {
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal((10, -10, 2, 2), (shipped.GetInt("P-SUP-05"), shipped.GetInt("P-SUP-07"), shipped.GetInt("P-BIN-07"), shipped.GetInt("P-VIC-03")));
        Assert.All(new[] { "P-SUP-05", "P-SUP-07", "P-BIN-07", "P-VIC-03" }, id => Assert.True(shipped.IsPlaceholder(id)));
    }
}
