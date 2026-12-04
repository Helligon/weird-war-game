using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleSettlementTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"thrall\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0,\"slow\":true}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[5,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"forcedMarch\":{\"name\":\"Forced march\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10" + "\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-CRD-06 = 3";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private const int Defender = 1, Attacker = 2, WestFriend = 3, EastFriend = 4; // map setup: east is Brigade 1, west is 2
    private static readonly HexCoord St = HexCoord.FromOffset(5, 3);
    private static readonly HexCoord From = HexCoord.FromOffset(4, 3);

    private static Brigade Get(GameState game, int id) => game.Brigades.Single(b => b.Id == id);
    private static LocationState Supply(GameState game) => game.Locations.Single(l => l.Id == "supply-1");

    private static void Place(GameState game, int id, string faction, HexCoord at)
        => ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, 90, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 10), new Section("infantry", 10) }));

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void RejectedAsFought(GameState game, ICommand command)
    {
        var hash = game.ComputeHash();
        var result = game.ApplyCommand(command);
        Assert.False(result.Accepted);
        Assert.Contains("TRN-031", result.Reason);
        Assert.Equal(hash, game.ComputeHash());
    }

    private static void EndTurn(GameState game) => Accept(game, new EndTurnCommand(game.ActiveFaction));

    /// <summary>West's turn: the defender (east) stands on the ST, the attacker (west) two hexes west of it.</summary>
    private static GameState Game(string mapJson = MapJson)
    {
        var game = StartedGame.New(7, MapImporter.Parse(mapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal("west", game.ActiveFaction);
        Get(game, Defender).Position = St;
        Get(game, Attacker).Position = At(3, 3);
        Place(game, WestFriend, "west", At(5, 2));
        Place(game, EastFriend, "east", At(5, 4));
        return game;
    }

    /// <summary>West walks one hex and attacks the ST; both sides reinforce if asked, and the battle ends as given.</summary>
    private static void Fight(GameState game, BattleOutcome outcome, bool reinforced = false)
    {
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { From, St }));
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, reinforced ? EastFriend : null));
        Accept(game, new ReinforceCommand("west", Attacker, reinforced ? WestFriend : null));
        Accept(game, new BattleResultCommand("west", Attacker, outcome, new SectionLoss[0]));
        Assert.Empty(game.Battles);
    }

    private static PlayCardCommand ForcedMarch(GameState game, int brigade, string path)
    {
        var f = game.Factions.Single(x => x.Id == game.ActiveFaction);
        f._hand.Clear();
        f._hand.Add("forcedMarch");
        f.Cp = 5;
        return new PlayCardCommand(f.Id, "forcedMarch", brigade + " " + path);
    }

    [Fact]
    public void TRN_010_TRN_012_the_defender_of_an_st_wins_stays_and_its_capture_carries_on()
    {
        var game = Game();
        EndTurn(game); // west
        EndTurn(game); // east ends its turn on the ST, so the capture starts (TRN-009)
        Assert.Equal("east", Supply(game).Capturing);

        Fight(game, BattleOutcome.DefenderWins);

        Assert.Equal(St, Get(game, Defender).Position);
        Assert.Equal("east", Supply(game).Capturing);
        Assert.Equal(Defender, Supply(game).CapturingBrigade);
        EndTurn(game); // the capture completes at the start of east's turn
        Assert.Equal("east", Supply(game).Owner);
    }

    [Fact]
    public void TRN_015_the_beaten_attacker_stays_on_the_hex_it_attacked_from()
    {
        var game = Game();

        Fight(game, BattleOutcome.DefenderWins);

        Assert.Equal(From, Get(game, Attacker).Position);
        Assert.Equal(St, Get(game, Defender).Position);
    }

    [Fact]
    public void VIC_008_a_draw_moves_nobody_and_changes_no_capture()
    {
        var game = Game();
        EndTurn(game);
        EndTurn(game);

        Fight(game, BattleOutcome.Draw);

        Assert.Equal(From, Get(game, Attacker).Position);
        Assert.Equal(St, Get(game, Defender).Position);
        Assert.Null(Supply(game).Owner);
        Assert.Equal("east", Supply(game).Capturing);
        Assert.Equal(Defender, Supply(game).CapturingBrigade);
    }

    [Theory]
    [InlineData(LocationType.Supply)]
    [InlineData(LocationType.Fob)]
    public void TRN_016_after_a_lost_attack_the_owner_gets_no_income_from_the_location_the_enemy_holds(LocationType type)
    {
        var game = Game();
        Supply(game).Upgraded = type == LocationType.Fob;
        Assert.Equal(type, Supply(game).Type);
        Supply(game).Owner = "west";

        Fight(game, BattleOutcome.DefenderWins);

        var blocked = game.IncomeRules!.Calculate(game, "west");
        Get(game, Defender).Position = At(8, 3);
        var free = game.IncomeRules.Calculate(game, "west");
        Assert.True(free.Sp + free.Cp > blocked.Sp + blocked.Cp);
    }

    [Theory]
    [InlineData(BattleOutcome.DefenderWins)]
    [InlineData(BattleOutcome.Draw)]
    [InlineData(BattleOutcome.AttackerWins)]
    public void BIN_015_reinforcing_brigades_do_not_move(BattleOutcome outcome)
    {
        var game = Game();

        Fight(game, outcome, reinforced: true);

        Assert.Equal(At(5, 2), Get(game, WestFriend).Position);
        Assert.Equal(At(5, 4), Get(game, EastFriend).Position);
    }

    [Theory]
    [InlineData(Attacker, BattleOutcome.DefenderWins, "3,3")]
    [InlineData(Attacker, BattleOutcome.Draw, "3,3")]
    [InlineData(WestFriend, BattleOutcome.DefenderWins, "6,2")]
    [InlineData(WestFriend, BattleOutcome.Draw, "6,2")]
    public void TRN_031_BIN_018_a_brigade_that_fought_cannot_move_limp_or_forced_march_that_turn(int id, BattleOutcome outcome, string to)
    {
        var game = Game();
        Fight(game, outcome, reinforced: true);
        var parts = to.Split(',');
        var hex = At(int.Parse(parts[0]), int.Parse(parts[1]));

        RejectedAsFought(game, new MoveBrigadeCommand("west", id, new[] { hex }));
        RejectedAsFought(game, ForcedMarch(game, id, to));
        Get(game, id).SP = 0;
        RejectedAsFought(game, new MoveBrigadeCommand("west", id, new[] { hex })); // the limp (TRN-039)
    }

    [Fact]
    public void TRN_031_BIN_018_every_brigade_in_the_battle_counts_as_having_fought_that_turn_only()
    {
        var game = Game();
        var turn = game.TurnNumber;

        Fight(game, BattleOutcome.DefenderWins, reinforced: true);

        foreach (var id in new[] { Attacker, Defender, WestFriend, EastFriend })
        {
            Assert.True(Get(game, id).HasFoughtIn(turn));
            Assert.False(Get(game, id).HasFoughtIn(turn + 1));
        }
    }

    [Fact]
    public void TRN_031_a_brigade_not_in_the_battle_may_still_move()
    {
        var game = Game();
        Fight(game, BattleOutcome.DefenderWins);

        Accept(game, new MoveBrigadeCommand("west", WestFriend, new[] { At(6, 2) }));
    }

    [Theory]
    [InlineData(Attacker, "3,3")]
    [InlineData(WestFriend, "6,2")]
    [InlineData(Defender, "6,3")]
    [InlineData(EastFriend, "6,4")]
    public void TRN_031_it_can_move_on_its_owners_next_turn(int id, string to)
    {
        var game = Game();
        Fight(game, BattleOutcome.DefenderWins, reinforced: true);
        var owner = Get(game, id).Faction;
        do EndTurn(game); while (game.ActiveFaction != owner);
        var parts = to.Split(',');

        Accept(game, new MoveBrigadeCommand(owner, id, new[] { At(int.Parse(parts[0]), int.Parse(parts[1])) }));
    }

    // The three retreat hexes of the defender on (5,3) attacked from (4,3) are (6,4), (6,3) and (5,4). EastFriend holds (5,4),
    // so that line is passed through to (5,5) (TRN-021).
    private static readonly HexCoord[] RetreatEnds = { At(6, 4), At(6, 3), At(5, 5) };

    [Fact]
    public void TRN_013_TRN_011_attacker_wins_the_defender_retreats_and_the_attacker_moves_in_for_no_sp()
    {
        var game = Game();
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { From, St }));
        var sp = Get(game, Attacker).SP;
        var defenderSp = Get(game, Defender).SP;
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));

        Accept(game, new BattleResultCommand("east", Attacker, BattleOutcome.AttackerWins, new SectionLoss[0]));

        Assert.Empty(game.Battles);
        Assert.Contains(Get(game, Defender).Position, RetreatEnds);
        Assert.Equal(St, Get(game, Attacker).Position);
        Assert.Equal(sp, Get(game, Attacker).SP);
        Assert.Equal(defenderSp, Get(game, Defender).SP);
    }

    [Fact]
    public void TRN_011_a_limp_attacker_with_0_sp_still_moves_in()
    {
        var game = Game();
        Get(game, Attacker).Position = From;
        Get(game, Attacker).SP = 0;

        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { St }));
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.AttackerWins, new SectionLoss[0]));

        Assert.Equal(St, Get(game, Attacker).Position);
        Assert.Equal(0, Get(game, Attacker).SP);
    }

    [Fact]
    public void TRN_011_TRN_009_the_attacker_that_moves_into_an_st_captures_it()
    {
        var game = Game();
        EndTurn(game);
        EndTurn(game); // east has a capture pending on the ST

        Fight(game, BattleOutcome.AttackerWins);
        EndTurn(game); // west ends its turn on the ST

        Assert.Equal("west", Supply(game).Capturing);
        Assert.Equal(Attacker, Supply(game).CapturingBrigade);
        Assert.Null(Supply(game).Owner);
        EndTurn(game);
        Assert.Equal("west", Supply(game).Owner);
    }

    [Fact]
    public void TRN_009_a_brigade_beaten_on_its_hq_retreats_and_the_hq_is_not_captured_by_standing_on_it()
    {
        // The east HQ takes the ST's place, and the ST moves out of the way.
        var game = Game(MapJson.Replace("[11,7]", "[5,3]").Replace("\"supply\",\"at\":[5,3]", "\"supply\",\"at\":[9,1]"));
        var hq = game.Locations.Single(l => l.Id == "hq-east");

        Fight(game, BattleOutcome.AttackerWins);
        for (var i = 0; i < 3; i++) EndTurn(game);

        Assert.Equal(St, Get(game, Attacker).Position);
        Assert.NotEqual(St, Get(game, Defender).Position);
        Assert.Null(hq.Capturing);
        Assert.Equal("east", hq.Owner);
    }

    [Fact]
    public void TRN_014_TRN_011_with_no_usable_hex_the_defender_is_destroyed_and_the_attacker_moves_in()
    {
        var game = Game();
        Get(game, EastFriend).Position = At(8, 6);
        Place(game, 5, "west", At(6, 4));
        Place(game, 6, "west", At(6, 3));
        Place(game, 7, "west", At(5, 4));

        Fight(game, BattleOutcome.AttackerWins);

        Assert.DoesNotContain(game.Brigades, b => b.Id == Defender);
        Assert.Equal(St, Get(game, Attacker).Position);
    }

    private static void Settle(GameState game, params int[] wipedOut)
    {
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { From, St }));
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        var losses = wipedOut.SelectMany(id => Enumerable.Range(0, 3).Select(i => new SectionLoss(id, i, 10)));
        Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.AttackerWins, losses));
    }

    [Fact]
    public void TRN_011_a_defender_destroyed_by_its_losses_still_lets_the_attacker_move_in()
    {
        var game = Game();

        Settle(game, Defender);

        Assert.DoesNotContain(game.Brigades, b => b.Id == Defender);
        Assert.Equal(St, Get(game, Attacker).Position);
    }

    [Fact]
    public void TRN_013_TRN_011_when_the_attacker_is_wiped_out_the_defender_still_retreats_and_nobody_moves_in()
    {
        var game = Game();

        Settle(game, Attacker);

        Assert.DoesNotContain(game.Brigades, b => b.Id == Attacker);
        Assert.Contains(Get(game, Defender).Position, RetreatEnds);
        Assert.DoesNotContain(game.Brigades, b => b.Position == St);
    }

    [Fact]
    public void TRN_011_when_both_are_wiped_out_nobody_moves_in()
    {
        var game = Game();

        Settle(game, Attacker, Defender);

        Assert.DoesNotContain(game.Brigades, b => b.Id == Attacker || b.Id == Defender);
        Assert.DoesNotContain(game.Brigades, b => b.Position == St);
    }

    [Fact]
    public void TRN_013_TRN_021_losses_apply_before_the_beaten_defender_retreats()
    {
        // Only the line through (5,4) is usable, and its reinforcer there is wiped out by the losses, so the retreat ends on (5,4).
        var game = Game();
        Place(game, 5, "west", At(6, 4));
        Place(game, 6, "west", At(6, 3));
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { From, St }));
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, EastFriend));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        var losses = Enumerable.Range(0, 3).Select(i => new SectionLoss(EastFriend, i, 10));

        Accept(game, new BattleResultCommand("west", Attacker, BattleOutcome.AttackerWins, losses));

        Assert.DoesNotContain(game.Brigades, b => b.Id == EastFriend);
        Assert.Equal(At(5, 4), Get(game, Defender).Position);
    }

    [Fact]
    public void TRN_014_TRN_019_a_defender_destroyed_by_its_losses_draws_no_random_number()
    {
        var game = Game();
        var random = game.Random.Position;

        Settle(game, Defender);

        Assert.Equal(random, game.Random.Position);
    }

    [Fact]
    public void TRN_019_a_surviving_beaten_defender_draws_its_hex_from_the_seeded_source()
    {
        var game = Game();
        var random = game.Random.Position;

        Settle(game);

        Assert.NotEqual(random, game.Random.Position);
    }

    [Fact]
    public void TRN_031_the_attacker_that_moved_in_cannot_move_again_that_turn()
    {
        var game = Game();

        Fight(game, BattleOutcome.AttackerWins);

        RejectedAsFought(game, new MoveBrigadeCommand("west", Attacker, new[] { From }));
        RejectedAsFought(game, ForcedMarch(game, Attacker, "4,3"));
    }

    [Fact]
    public void TEC_008_the_same_commands_replay_an_attacker_win_to_the_same_hash()
    {
        var first = Game();
        Fight(first, BattleOutcome.AttackerWins, reinforced: true);
        var second = Game();
        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        foreach (var entry in first.Log.Entries.Skip(second.Log.Count)) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }

    [Fact]
    public void TRN_031_TEC_008_having_fought_is_part_of_the_hashed_state()
    {
        var game = Game();
        Assert.DoesNotContain(" fought=", game.CanonicalText());

        Fight(game, BattleOutcome.Draw);

        Assert.Equal(2, game.CanonicalText().Split(" fought=1").Length - 1);
    }
}
