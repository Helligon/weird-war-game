using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>Card targets and follow-ups (SCR-006, CRD-031). Shipped Cards, Section types and parameters.</summary>
public class CardTargetsTests
{
    // West's Brigade stands at (3,2); the river hex (4,2) has land on both sides; east's supply ST (12,2) is far off.
    private const string MapJson =
        "{\"version\":1,\"width\":16,\"height\":6,\"terrain\":{\"river\":[[4,2]],\"mountain\":[[3,1]]},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[15,2],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-e\",\"type\":\"supply\",\"at\":[12,2]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"riflemen\",\"riflemen\"]}}}}";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static Brigade Of(GameState g, string faction) => g.Brigades.First(b => b.Faction == faction);
    private static FactionState West(GameState g) => g.Factions.Single(f => f.Id == "west");
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);

    private static GameState Game(params string[] hand)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        var f = West(g);
        f._hand.Clear();
        f._hand.AddRange(hand);
        f.Cp = 10;
        f.Reserve = 100;
        Of(g, "west").Position = At(3, 2);
        Of(g, "west").SP = 5;
        Of(g, "east").Position = At(14, 4);
        return g;
    }

    // A state in which every shipped Card has something to be played on.
    private static GameState ReadyFor(string card)
    {
        var g = Game(card);
        Loc(g, "hq-west").Health -= 5;
        Loc(g, "hq-west").BombardReadyTurn = g.TurnNumber + 2;
        Of(g, "west").Sections[0].Health -= 1;
        Loc(g, "supply-e").Owner = "east";
        g.AddReconReveal("west", At(12, 2));
        return g;
    }

    private static CardOptions Options(GameState g, string card) => CardTargets.Of(g, "west", card);

    private static List<(PlayCardCommand, bool)> Marches(GameState g)
        => Options(g, "forcedMarch").Targets.Select(t => (t.Command, t.IsAttack)).ToList();

    public static IEnumerable<object[]> Shipped() => CardTable.LoadShipped().All.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Shipped))]
    public void SCR_006_every_target_offered_for_each_dealt_Card_is_accepted_by_the_play_command(string card)
    {
        var options = Options(ReadyFor(card), card);
        Assert.True(options.Playable, card);
        foreach (var t in options.Targets)
        {
            var result = ReadyFor(card).ApplyCommand(t.Command);
            Assert.True(result.Accepted, t.Command.Target + ": " + result.Reason);
        }
    }

    [Theory]
    [MemberData(nameof(Shipped))]
    public void SCR_006_a_Card_with_too_little_CP_or_not_in_hand_is_not_playable(string card)
    {
        var poor = ReadyFor(card);
        West(poor).Cp = 0;
        Assert.False(Options(poor, card).Playable);
        var none = ReadyFor(card);
        West(none)._hand.Clear();
        Assert.False(Options(none, card).Playable);
    }

    [Theory]
    [InlineData("hastyRepairs")]
    [InlineData("fortifiedPosition")]
    [InlineData("healBrigade")]
    [InlineData("sabotage")]
    [InlineData("continuousShelling")]
    public void SCR_006_a_Card_with_no_valid_target_is_not_playable(string card)
        => Assert.False(Options(Game(card), card).Playable);

    // Every "<brigade> <column,row>" or "<column,row>" target the state accepts, as hexes, judged without the query.
    private static List<HexCoord> LegalHexes(GameState g, string card) =>
        (from c in Enumerable.Range(0, 16)
         from r in Enumerable.Range(0, 6)
         let command = new PlayCardCommand("west", card, (card == "digIn" ? "" : Of(g, "west").Id + " ") + c + "," + r)
         where g.CheckTurn(command) == null && command.Validate(g) == null
         let h = At(c, r)
         orderby h.Q, h.R
         select h).ToList();

    [Theory]
    [InlineData("bridgelayer")]
    [InlineData("fieldDepot")]
    [InlineData("newFob")]
    [InlineData("digIn")]
    public void CRD_019_CRD_023_CRD_028_placement_offers_all_and_only_the_legal_hexes(string card)
    {
        var g = ReadyFor(card);
        var legal = LegalHexes(g, card);
        Assert.NotEmpty(legal);
        Assert.Equal(legal, Options(g, card).Targets.Select(t => t.Hex!.Value));
    }

    [Fact]
    public void CRD_024_Sabotage_offers_no_location_the_player_cannot_see()
    {
        var g = Game("sabotage");
        Loc(g, "supply-e").Owner = "east";
        Assert.Empty(Options(g, "sabotage").Targets);
        g.AddReconReveal("west", At(12, 2));
        Assert.Equal("supply-e", Assert.Single(Options(g, "sabotage").Targets).LocationId);
    }

    [Theory]
    [InlineData("bridgelayer")]
    [InlineData("fieldDepot")]
    [InlineData("newFob")]
    [InlineData("digIn")]
    public void CRD_032_placement_offers_only_seen_hexes_whatever_stands_unseen(string card)
    {
        var g = ReadyFor(card);
        var seen = g.FogOfWar!.VisibleHexes(g, "west");
        Assert.All(Options(g, card).Targets, t => Assert.Contains(t.Hex!.Value, seen));
        var before = Options(g, card).Targets.Select(t => t.Command).ToList();
        Of(g, "east").Position = At(9, 5);
        Assert.Equal(before, Options(g, card).Targets.Select(t => t.Command));
    }

    [Theory]
    [InlineData("extraSection")]
    [InlineData("healBrigade")]
    [InlineData("rousingSpeech")]
    [InlineData("resupply")]
    public void CRD_029_CRD_030_FOW_021_Brigade_Cards_offer_only_own_eligible_Brigades(string card)
    {
        var g = ReadyFor(card);
        Of(g, "east").Sections[0].Health -= 1;
        g.AddReconReveal("west", Of(g, "east").Position);
        Assert.Equal(Of(g, "west").Id, Assert.Single(Options(g, card).Targets).BrigadeId);
    }

    [Fact]
    public void SUP_028_Resupply_offers_the_amounts_up_to_the_room_or_the_reserve()
    {
        var g = ReadyFor("resupply");
        West(g).Reserve = 3;
        Assert.Equal(3, Assert.Single(Options(g, "resupply").Targets).MaxAmount);
        West(g).Reserve = 0;
        Assert.False(Options(g, "resupply").Playable);
    }

    [Fact]
    public void CRD_022_P_CRD_06_Forced_march_offers_paths_and_attacks_up_to_the_limit_free_of_SP()
    {
        var g = ReadyFor("forcedMarch");
        Of(g, "west").SP = 0;
        Of(g, "east").Position = At(1, 2);
        g.AddReconReveal("west", At(1, 2));
        var targets = Options(g, "forcedMarch").Targets;
        Assert.Equal(3, targets.Max(t => t.Path!.Count));
        Assert.Contains(targets, t => t.IsAttack && t.Hex == At(1, 2) && t.Path!.Count == 2);
        Assert.All(targets, t => Assert.Equal(t.IsAttack, t.Hex == At(1, 2)));
        Assert.DoesNotContain(targets, t => t.Path!.Contains(At(3, 1)));
    }

    [Fact]
    public void CRD_022_TRN_041_an_unseen_enemy_does_not_change_what_Forced_march_offers()
    {
        var g = ReadyFor("forcedMarch");
        Of(g, "west").Position = At(5, 4);
        Assert.DoesNotContain(At(8, 4), g.FogOfWar!.VisibleHexes(g, "west"));
        var before = Marches(g);
        Assert.Contains(before, t => t.Item1.Target.EndsWith(" 8,4"));
        Of(g, "east").Position = At(8, 4);
        Assert.Equal(before, Marches(g));
    }

    private static GameState Halted()
    {
        var g = ReadyFor("forcedMarch");
        Of(g, "west").Position = At(5, 4);
        Of(g, "east").Position = At(8, 4);
        var r = g.ApplyCommand(new PlayCardCommand("west", "forcedMarch", Of(g, "west").Id + " 6,4 7,4 8,4"));
        Assert.True(r.Accepted, r.Reason);
        return g;
    }

    [Fact]
    public void CRD_031_a_halted_march_offers_the_Brigade_its_unspent_hexes_and_legal_further_paths()
    {
        var g = Halted();
        var up = Assert.Single(CardTargets.ForcedMarch(g, "west"));
        Assert.Equal(Of(g, "west").Id, up.BrigadeId);
        Assert.Equal(1, up.HexesLeft);
        Assert.All(up.Orders, o => Assert.Single(o.Command.Path));
        Assert.All(up.Orders, o => Assert.Null(o.Command.Validate(g)));
        Assert.Contains(up.Orders, o => o.IsAttack); // the enemy is now seen
        Assert.True(g.ApplyCommand(up.Orders[0].Command).Accepted);
        Assert.Empty(CardTargets.ForcedMarch(g, "west"));
    }

    [Fact]
    public void CRD_031_no_further_paths_after_the_turn_ends_or_after_a_battle()
    {
        var ended = Halted();
        var result = ended.ApplyCommand(new EndTurnCommand("west"));
        Assert.True(result.Accepted, result.Reason);
        Assert.Empty(CardTargets.ForcedMarch(ended, "west"));

        var fought = Halted();
        Of(fought, "west").FoughtTurn = fought.TurnNumber;
        Assert.Empty(CardTargets.ForcedMarch(fought, "west"));
    }

    [Fact]
    public void BRG_032_Call_In_The_Big_Guns_gives_places_types_with_costs_counts_and_officers()
    {
        var types = SectionTypeTable.LoadShipped();
        var g = ReadyFor("bigGuns");
        var choices = Options(g, "bigGuns").BigGuns!;
        Assert.Equal(new[] { "hq-west" }, choices.Locations);
        Assert.Equal(types.All.Select(t => (t.Id, t.SpCost)), choices.Sections.Select(s => (s.TypeId, s.SpCost)));
        Assert.Equal(new[] { 3, 4, 5 }, choices.Counts);
        Assert.Contains(Officer.Generic, choices.Officers);
        Assert.Equal(100, choices.Reserve);
        var result = g.ApplyCommand(choices.Command("hq-west", Enumerable.Repeat(choices.Sections[0].TypeId, 3)));
        Assert.True(result.Accepted, result.Reason);

        var cheapest = types.All.Min(t => t.SpCost);
        var tight = ReadyFor("bigGuns");
        West(tight).Reserve = cheapest * 3;
        Assert.Equal(new[] { 3 }, Options(tight, "bigGuns").BigGuns!.Counts);
        West(tight).Reserve = cheapest * 3 - 1;
        Assert.False(Options(tight, "bigGuns").Playable);
    }

    [Fact]
    public void BRG_043_the_Random_small_Brigade_roll_is_given_until_it_is_confirmed()
    {
        var g = ReadyFor("randomBrigade");
        Assert.Null(CardTargets.PendingRoll(g, "west"));
        Assert.True(g.ApplyCommand(Options(g, "randomBrigade").Targets[0].Command).Accepted);
        var roll = CardTargets.PendingRoll(g, "west")!;
        Assert.Equal(West(g).PendingRoll!.SectionTypeIds, roll.Sections.Select(s => s.TypeId));
        Assert.True(roll.CanReroll);
        Assert.Equal(new[] { "hq-west" }, roll.Locations);
        Assert.Contains(Officer.Generic, roll.Officers);
        Assert.False(Options(g, "randomBrigade").Playable); // one roll at a time (BRG-039)
        Assert.True(g.ApplyCommand(new ConfirmBrigadeCommand("west", roll.Officers[0], roll.Locations[0])).Accepted);
        Assert.Null(CardTargets.PendingRoll(g, "west"));
    }

    [Fact]
    public void SCR_006_Refusal_says_why_a_Card_cannot_be_played_and_is_null_when_it_can()
    {
        var g = Game("hastyRepairs", "gainSp");
        Assert.Null(CardTargets.Refusal(g, "west", "gainSp"));
        Assert.Equal("Hasty Repairs has no valid target now", CardTargets.Refusal(g, "west", "hastyRepairs"));
        West(g).Cp = 0;
        Assert.Contains("CP", CardTargets.Refusal(g, "west", "hastyRepairs"));
    }

    [Fact]
    public void SCR_006_SUP_028_Targets_Resupply_is_the_most_the_command_would_move()
    {
        var g = Game();
        var b = Of(g, "west");
        Assert.Equal(0, Targets.Resupply(g, "west", b.Id)); // (3,2) is out of range of the HQ
        b.Position = At(1, 2);
        West(g).Reserve = 4;
        Assert.Equal(4, Targets.Resupply(g, "west", b.Id));
        Assert.Equal(0, Targets.Resupply(g, "east", b.Id));
    }

    [Fact]
    public void SCR_015_CRD_020_Reach_offers_nothing_while_the_hand_is_over_the_limit()
    {
        var g = Game();
        var id = Of(g, "west").Id;
        Assert.NotEmpty(Reach.Of(g, "west", id).Moves);
        West(g)._hand.AddRange(Enumerable.Repeat("gainSp", 12));
        Assert.Empty(Reach.Of(g, "west", id).Moves);
        Assert.Empty(Reach.Of(g, "west", id).Attacks);
    }

    [Theory]
    [MemberData(nameof(Shipped))]
    public void DLV_013_TEC_008_the_Card_queries_change_nothing_and_draw_nothing(string card)
    {
        var g = ReadyFor(card);
        var (hash, position, log) = (g.ComputeHash(), g.Random.Position, g.Log.Count);
        Options(g, card);
        CardTargets.ForcedMarch(g, "west");
        CardTargets.PendingRoll(g, "west");
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(position, g.Random.Position);
        Assert.Equal(log, g.Log.Count);
    }

    [Fact]
    public void SCR_012_Big_Guns_says_the_SP_cost_when_only_the_first_location_has_no_free_hex()
    {
        var g = Game("bigGuns");
        West(g).Reserve = 0;
        // Sorts before hq-west, and its own and every adjacent hex are taken.
        var full = At(8, 3);
        g.AddLocation(new LocationState(new Location("fob-8-3", LocationType.Fob, full, null), "west", 20));
        var id = 100;
        foreach (var hex in full.Neighbours().Append(full))
            g.AddBrigade(new Brigade(id++, "west", 1, hex, new List<Section> { new Section("riflemen", 1) }, Officer.Generic));

        Assert.StartsWith("The Sections cost", CardTargets.Refusal(g, "west", "bigGuns"));
    }

    [Fact]
    public void SCR_012_a_draw_with_nowhere_to_go_is_not_asked_of_a_full_location()
    {
        var g = Game("randomBrigade");
        Assert.True(g.ApplyCommand(CardTargets.Of(g, "west", "randomBrigade").Targets[0].Command).Accepted);
        West(g).Reserve = 0;
        var full = At(8, 3);
        g.AddLocation(new LocationState(new Location("fob-8-3", LocationType.Fob, full, null), "west", 20));
        var id = 100;
        foreach (var hex in full.Neighbours().Append(full))
            g.AddBrigade(new Brigade(id++, "west", 1, hex, new List<Section> { new Section("riflemen", 1) }, Officer.Generic));

        var roll = CardTargets.PendingRoll(g, "west")!;

        Assert.Empty(roll.Locations);
        Assert.Equal("hq-west", roll.RefusalLocation);
    }
}
