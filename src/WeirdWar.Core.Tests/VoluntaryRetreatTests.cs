using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class VoluntaryRetreatTests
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

    private static void EndTurn(GameState game) => Accept(game, new EndTurnCommand(game.ActiveFaction));

    /// <summary>West's turn: the defender (east) stands on the ST, the attacker (west) two hexes west of it.</summary>
    private static GameState Game(string? parameters = null)
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters ?? Params), CardTable.Parse(CardsJson));
        Assert.Equal("west", game.ActiveFaction);
        Get(game, Defender).Position = St;
        Get(game, Attacker).Position = At(3, 3);
        Place(game, WestFriend, "west", At(5, 2));
        Place(game, EastFriend, "east", At(5, 4));
        return game;
    }

    private static PlayCardCommand ForcedMarch(GameState game, int brigade, string path)
    {
        var f = game.Factions.Single(x => x.Id == game.ActiveFaction);
        f._hand.Clear();
        f._hand.Add("forcedMarch");
        f.Cp = 5;
        return new PlayCardCommand(f.Id, "forcedMarch", brigade + " " + path);
    }

    /// <summary>West walks one hex and attacks the east Brigade on the ST. East has not chosen yet.</summary>
    private static GameState Battle(string? parameters = null)
    {
        var game = Game(parameters);
        Attack(game);
        return game;
    }

    [Fact]
    public void SCR_023_an_enemy_that_blocks_a_retreat_line_is_always_in_the_defenders_sight()
    {
        var game = Game();
        // Straight away from the attack: a friendly Brigade to pass through (TRN-021), then an enemy.
        var through = new HexCoord(2 * St.Q - From.Q, 2 * St.R - From.R);
        var beyond = new HexCoord(3 * St.Q - 2 * From.Q, 3 * St.R - 2 * From.R);
        Place(game, 5, "east", through);
        Place(game, 6, "west", beyond);
        Attack(game);

        Assert.Equal(2, St.DistanceTo(beyond)); // beyond the defender's own sight of 1
        Assert.Contains(beyond, game.FogOfWar!.VisibleHexes(game, "east")); // FOW-006: the Brigade passed through sees it
        Assert.DoesNotContain(through, BattleChoices.Next(game)!.Retreats.Select(r => r.Hex));
    }

    private static void Attack(GameState game) => Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { From, St }));

    private static RetreatCommand Run(HexCoord to, string faction = "east") => new(faction, Attacker, to);

    // The retreat hexes of the defender on (5,3) attacked from (4,3): (6,4), (6,3) and (5,4). EastFriend holds (5,4).
    private static readonly HexCoord Open = HexCoord.FromOffset(6, 3);
    private static readonly HexCoord ThroughFriend = HexCoord.FromOffset(5, 4);
    private static readonly HexCoord PastFriend = HexCoord.FromOffset(5, 5);

    [Fact]
    public void BIN_005_TRN_019_TRN_011_the_defender_retreats_to_the_hex_it_picks_and_the_attacker_moves_in_for_no_sp()
    {
        foreach (var pick in new[] { At(6, 4), Open })
        {
            var game = Battle();
            var attackerSp = Get(game, Attacker).SP;
            var random = game.Random.Position;

            Accept(game, Run(pick));

            Assert.Empty(game.Battles); // no battle is fought and the game is unlocked (BIN-014)
            Assert.Equal(pick, Get(game, Defender).Position);
            Assert.Equal(St, Get(game, Attacker).Position);
            Assert.Equal(attackerSp, Get(game, Attacker).SP);
            Assert.Equal(random, game.Random.Position);
            EndTurn(game);
        }
    }

    [Theory]
    [InlineData(6, 3, 6, 3)]
    [InlineData(5, 4, 5, 5)]
    public void BIN_005_TRN_017_TRN_021_a_retreat_costs_exactly_P_BIN_01_sp_also_through_a_friendly_brigade(int c, int r, int endC, int endR)
    {
        var game = Battle();
        var sp = Get(game, Defender).SP;
        var friendSp = Get(game, EastFriend).SP;

        Accept(game, Run(At(c, r)));

        Assert.Equal(At(endC, endR), Get(game, Defender).Position);
        Assert.Equal(sp - 1, Get(game, Defender).SP);
        Assert.Equal(friendSp, Get(game, EastFriend).SP);
    }

    [Fact]
    public void BIN_005_a_defender_with_exactly_P_BIN_01_sp_may_retreat()
    {
        var game = Battle(Params.Replace("P-BIN-01 = 1", "P-BIN-01 = 40"));
        Get(game, Defender).SP = 40; // after the start, so the supply state stays as fixed

        Accept(game, Run(Open));

        Assert.Equal(0, Get(game, Defender).SP);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(40, 39)]
    public void BIN_005_with_less_than_P_BIN_01_sp_retreat_is_rejected(int cost, int sp)
    {
        var game = Battle(Params.Replace("P-BIN-01 = 1", "P-BIN-01 = " + cost));
        Get(game, Defender).SP = sp;

        Rejected(game, Run(Open), "P-BIN-01");
    }

    [Fact]
    public void BIN_006_BIN_002_a_defender_overextended_when_the_battle_started_cannot_retreat()
    {
        var game = Game();
        Get(game, Defender).SP = 5;
        Attack(game);
        Assert.Equal(SupplyState.Overextended, Assert.Single(game.Battles).DefenderSupply);
        Get(game, Defender).SP = 90; // the state fixed at the start still counts

        Rejected(game, Run(Open), "BIN-006");
    }

    [Fact]
    public void BIN_006_BIN_002_a_defender_that_becomes_overextended_after_the_start_may_still_retreat()
    {
        var game = Battle();
        Get(game, Defender).SP = 5;

        Accept(game, Run(Open));

        Assert.Equal(4, Get(game, Defender).SP);
    }

    [Fact]
    public void BIN_006_an_overextended_attacker_does_not_stop_the_defender_retreating()
    {
        var game = Game();
        Get(game, Attacker).SP = 5;
        Attack(game);

        Accept(game, Run(Open));
    }

    [Fact]
    public void BIN_005_with_no_usable_hex_retreat_is_rejected_and_the_defender_is_not_destroyed()
    {
        var game = Game();
        Get(game, EastFriend).Position = At(8, 6);
        Place(game, 5, "west", At(6, 4));
        Place(game, 6, "west", Open);
        Place(game, 7, "west", ThroughFriend);
        Attack(game);

        foreach (var pick in new[] { At(6, 4), Open, ThroughFriend }) Rejected(game, Run(pick), "TRN-017");

        Assert.Equal(St, Get(game, Defender).Position);
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
    }

    [Theory]
    [InlineData(4, 3)] // the hex the attack came from
    [InlineData(4, 2)] // next to it
    [InlineData(5, 3)] // the defender's own hex
    [InlineData(5, 5)] // not next to the defender
    [InlineData(60, 60)] // off the map
    public void TRN_017_TRN_019_a_hex_that_is_not_a_usable_retreat_hex_is_rejected(int c, int r)
        => Rejected(Battle(), Run(At(c, r)), "TRN-017");

    [Theory] // FOW-021: a Faction outside the battle is told what an unknown Brigade id would get
    [InlineData("west", "TRN-019")]
    [InlineData("north", "no pending battle")]
    [InlineData("", "no pending battle")]
    public void BIN_005_TRN_019_only_the_defender_may_retreat(string faction, string reason)
        => Rejected(Battle(), Run(Open, faction), reason);

    [Fact]
    public void BIN_005_a_retreat_with_no_such_battle_is_rejected()
    {
        Rejected(Game(), Run(Open), "no pending battle");
        Rejected(Battle(), new RetreatCommand("east", Defender, Open), "no pending battle");
    }

    [Theory]
    [InlineData(DefenderChoice.Fight)]
    [InlineData(DefenderChoice.OfferAutoResolve)]
    public void BIN_005_a_defender_that_has_chosen_cannot_then_retreat(DefenderChoice choice)
    {
        var game = Battle();
        Accept(game, new ChooseBattleCommand("east", Attacker, choice));

        Rejected(game, Run(Open), "already chosen");
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Rejected(game, Run(Open), "already chosen");
    }

    [Fact]
    public void BIN_005_BIN_009_BIN_010_after_a_retreat_nothing_more_answers_the_battle_and_no_one_reinforces()
    {
        var game = Battle();
        Rejected(game, new ReinforceCommand("east", Attacker, EastFriend), "BIN-005");
        Rejected(game, new ReinforceCommand("west", Attacker, WestFriend), "BIN-005");

        Accept(game, Run(Open));

        Rejected(game, Run(Open), "no pending battle");
        Rejected(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight), "no pending battle");
        Rejected(game, new ReinforceCommand("east", Attacker, EastFriend), "no pending battle");
        Rejected(game, new ReinforceCommand("west", Attacker, WestFriend), "no pending battle");
        Assert.False(Get(game, EastFriend).HasFoughtIn(game.TurnNumber));
        Assert.False(Get(game, WestFriend).HasFoughtIn(game.TurnNumber));
    }

    [Fact]
    public void BIN_016_TRN_031_the_attacker_counts_as_having_fought_and_cannot_move_again_that_turn()
    {
        var game = Battle();
        var turn = game.TurnNumber;

        Accept(game, Run(Open));

        Assert.True(Get(game, Attacker).HasFoughtIn(turn));
        Assert.False(Get(game, Defender).HasFoughtIn(turn));
        Rejected(game, new MoveBrigadeCommand("west", Attacker, new[] { From }), "TRN-031");
        Rejected(game, ForcedMarch(game, Attacker, "4,3"), "TRN-031");
    }

    [Fact]
    public void TRN_011_TRN_009_the_attacker_that_moves_into_the_vacated_st_begins_capturing_it()
    {
        var game = Battle();
        Accept(game, Run(Open));

        EndTurn(game);

        Assert.Equal("west", Supply(game).Capturing);
        Assert.Equal(Attacker, Supply(game).CapturingBrigade);
    }

    [Fact]
    public void BIN_005_a_hand_over_the_limit_does_not_stop_the_defender_retreating()
    {
        var game = Battle();
        var east = game.Factions.Single(f => f.Id == "east");
        while (east._hand.Count <= game.HandLimit) east._hand.Add("alpha");

        Accept(game, Run(Open));
    }

    [Theory]
    [InlineData(50, 10, 40)]
    [InlineData(10, 10, 0)]
    [InlineData(4, 10, 0)] // not below 0 (morale.md edge case)
    [InlineData(50, 0, 50)]
    public void BIN_005_P_BIN_02_a_voluntary_retreat_lowers_the_retreating_brigades_morale_by_P_MOR_07(int start, int change, int after)
    {
        var game = Battle(Params.Replace("P-MOR-01 = 50", "P-MOR-01 = " + start).Replace("P-MOR-07 = 10", "P-MOR-07 = " + change));

        Accept(game, Run(ThroughFriend));

        Assert.Equal(after, game.MoraleOf(Get(game, Defender)));
        // The friendly Brigade passed through, and every other Brigade, keeps its morale.
        foreach (var id in new[] { Attacker, WestFriend, EastFriend }) Assert.Equal(start, game.MoraleOf(Get(game, id)));
    }

    [Fact]
    public void MOR_015_BIN_016_a_voluntary_retreat_gives_the_attacker_no_winners_rise()
    {
        var game = Battle();
        var attacker = Get(game, Attacker);
        var before = game.MoraleOf(attacker);

        Accept(game, Run(Open));

        Assert.Equal(before, game.MoraleOf(attacker));
    }

    [Theory]
    [InlineData("east", 60, 60)] // not a usable hex
    [InlineData("west", 6, 3)] // not the defender
    public void BIN_005_a_rejected_retreat_changes_no_morale(string faction, int c, int r)
    {
        var game = Battle();

        Rejected(game, Run(At(c, r), faction), "TRN-0");

        foreach (var brigade in game.Brigades) Assert.Equal(50, game.MoraleOf(brigade));
    }

    [Fact]
    public void BIN_005_DLV_014_TEC_008_the_penalty_follows_P_MOR_07_in_data_and_replays_to_the_same_hash()
    {
        var parameters = Params.Replace("P-MOR-07 = 10", "P-MOR-07 = 23");
        var first = Battle(parameters);
        Accept(first, Run(Open));
        var second = Game(parameters);
        var registry = CommandRegistry.CreateDefault();
        foreach (var entry in first.Log.Entries) Accept(second, registry.ReadCommand(registry.WriteCommand(entry.Command)));

        Assert.Equal(27, second.MoraleOf(Get(second, Defender)));
        Assert.Equal(first.ComputeHash(), second.ComputeHash());
        Assert.Contains("morale=27", first.CanonicalText());
    }

    [Fact]
    public void DLV_014_the_retreat_cost_follows_P_BIN_01_in_data()
    {
        var game = Battle(Params.Replace("P-BIN-01 = 1", "P-BIN-01 = 7"));
        var sp = Get(game, Defender).SP;

        Accept(game, Run(Open));

        Assert.Equal(sp - 7, Get(game, Defender).SP);
        Assert.Equal(1, ParameterTable.LoadShipped().GetInt("P-BIN-01"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\nP-BIN-01 = -1")]
    public void DLV_014_a_missing_or_negative_P_BIN_01_fails_at_game_start(string line)
    {
        var error = Assert.ThrowsAny<Exception>(() => Game(Params.Replace("\nP-BIN-01 = 1", line)));
        Assert.Contains("P-BIN-01", error.Message);
    }

    [Fact]
    public void DLV_013_TEC_008_the_retreat_command_reads_back_equal_and_replays_to_the_same_hash()
    {
        var first = Battle();
        Accept(first, Run(ThroughFriend));
        var registry = CommandRegistry.CreateDefault();
        var command = Run(ThroughFriend);
        var json = registry.WriteCommand(command);
        Assert.Equal("{\"attacker\":2,\"faction\":\"east\",\"to\":[5,4],\"type\":\"retreat\"}", json);
        Assert.Equal(command, registry.ReadCommand(json));
        var second = Game();
        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        foreach (var entry in first.Log.Entries) Accept(second, registry.ReadCommand(registry.WriteCommand(entry.Command)));

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }

    [Theory]
    [InlineData("\"attacker\":2")]
    [InlineData("\"attacker\":2,\"to\":5")]
    [InlineData("\"attacker\":2,\"to\":[5]")]
    [InlineData("\"attacker\":2,\"to\":[-1,4]")]
    [InlineData("\"to\":[5,4]")]
    public void TEC_008_a_malformed_retreat_is_refused_when_read(string fields)
        => Assert.Throws<JsonException>(() => CommandRegistry.CreateDefault().ReadCommand("{\"type\":\"retreat\"," + fields + "}"));
}
