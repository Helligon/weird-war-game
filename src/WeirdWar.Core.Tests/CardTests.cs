using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class CardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string BaseParams = "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n";

    private static ParameterTable Params(int hand = 5, int extra = 1, int draw = 1, int limit = 8) => ParameterTable.Parse(BaseParams + "P-CRD-01 = " + hand + "\nP-TRN-01 = " + extra + "\nP-CRD-02 = " + draw + "\nP-CRD-03 = " + limit);

    /// <summary>The test parameters plus P-RES-07, which the shipped Card data needs for its Gain SP Card.</summary>
    private static ParameterTable ShippedCardParams(int hand = 5, int extra = 1) => ParameterTable.Parse(BaseParams + "P-CRD-01 = " + hand + "\nP-TRN-01 = " + extra + "\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10\nP-CRD-06 = 3\nP-BRG-08 = 2\nP-CRD-07 = 10\nP-CRD-09 = 3");

    private static CardTable TestCards() => CardTable.Load(Path.Combine(AppContext.BaseDirectory, "data", "test-cards.json"));

    private static GameState NewGame(ulong seed = 7, ParameterTable? p = null, CardTable? cards = null)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), p ?? Params(), cards ?? TestCards());

    private static string Second(GameState g) => g.Factions.Single(f => f.Id != g.ActiveFaction).Id;

    private static FactionState Of(GameState g, string id) => g.Factions.Single(f => f.Id == id);

    private static IEnumerable<ulong> Seeds => Enumerable.Range(1, 12).Select(i => (ulong)i);

    [Fact]
    public void CRD_003_each_faction_has_a_deck_a_hand_and_an_empty_discard_pile_in_the_hash_and_text()
    {
        var game = NewGame();
        foreach (var f in game.Factions)
        {
            Assert.NotEmpty(f.Deck);
            Assert.NotEmpty(f.Hand);
            Assert.Empty(f.Discard);
            Assert.Contains("cardstate=" + f.Id + " deck=" + string.Join(",", f.Deck) + " hand=" + string.Join(",", f.Hand) + " discard=\n", game.CanonicalText());
        }
        // The hash follows the cards: other Card data gives another hash.
        var other = NewGame(7, null, CardTable.Parse("{\"version\":1,\"cards\":{\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":20}}}"));
        Assert.NotEqual(game.ComputeHash(), other.ComputeHash());
    }

    [Fact]
    public void CRD_003_a_game_without_card_data_has_no_cards_and_its_text_has_no_card_lines()
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params());
        Assert.All(game.Factions, f => { Assert.Empty(f.Deck); Assert.Empty(f.Hand); });
        Assert.DoesNotContain("cardstate=", game.CanonicalText());
    }

    [Fact]
    public void CRD_016_deck_and_hand_together_hold_every_listed_card_with_its_copies()
    {
        foreach (var seed in Seeds)
        {
            var game = NewGame(seed);
            foreach (var f in game.Factions)
            {
                var all = f.Deck.Concat(f.Hand).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
                Assert.Equal(new Dictionary<string, int> { ["alpha"] = 3, ["bravo"] = 2, ["gamma"] = 4 }.OrderBy(k => k.Key), all.OrderBy(k => k.Key));
            }
        }
    }

    [Fact]
    public void CRD_011_every_shipped_card_is_core_and_an_unknown_pool_is_rejected_on_load()
    {
        Assert.All(CardTable.LoadShipped().All, c => Assert.Equal(CardPool.Core, c.Pool));
        Assert.All(TestCards().All, c => Assert.Equal(CardPool.Core, c.Pool));
        var e = Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Wild\",\"cpCost\":1,\"copies\":1}}}"));
        Assert.Contains("unknown pool \"Wild\"", e.Message);
        Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"cpCost\":1,\"copies\":1}}}"));
    }

    [Fact]
    public void CRD_011_CRD_007_the_shipped_card_data_loads_with_Bridgelayer_Draw_2_Extra_Section_Field_depot_Gain_SP_New_FOB_Recon_Resupply_Sabotage_Forced_march_Hasty_Repairs_and_Fortified_Position_Call_In_The_Big_Guns_Free_re_rolls_Heal_Brigade_Continuous_Shelling_Rousing_Speech_Dig_in_Random_small_Brigade_and_a_game_on_it_deals_it()
    {
        var cards = CardTable.LoadShipped();
        Assert.Equal(new[] { "bigGuns", "bridgelayer", "continuousShelling", "digIn", "draw2", "extraSection", "fieldDepot", "forcedMarch", "fortifiedPosition", "freeRerolls", "gainSp", "hastyRepairs", "healBrigade", "newFob", "randomBrigade", "recon", "resupply", "rousingSpeech", "sabotage" }, cards.All.Select(c => c.Id));
        // CRD-026: with P-CRD-01 = 5 and P-TRN-01 = 1 the second player's 6 Cards are dealt from the shipped deck of 22.
        var game = NewGame(7, ShippedCardParams(hand: 5, extra: 1), cards);
        Assert.All(game.Factions, f => Assert.Equal(22, f.Deck.Count + f.Hand.Count));
    }

    private static CardTable Deck(int copies)
        => CardTable.Parse("{\"version\":1,\"cards\":{\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":" + copies + "}}}");

    [Fact]
    public void CRD_026_a_deck_one_Card_short_of_the_second_players_hand_fails_at_game_start_and_no_state_is_created()
    {
        // Hand 5 + 1 extra for the second player = 6 Cards needed; the deck has 5.
        var e = Assert.Throws<InvalidOperationException>(() => NewGame(7, Params(), Deck(5)));
        Assert.Contains("CRD-026", e.Message);
    }

    [Fact]
    public void CRD_026_a_deck_that_deals_every_starting_hand_exactly_starts_the_game()
    {
        foreach (var seed in Seeds)
        {
            var game = NewGame(seed, Params(), Deck(6));
            Assert.Equal(6, Of(game, game.ActiveFaction!).Hand.Count); // 5 dealt + the turn-1 draw (TRN-038)
            Assert.Equal(6, Of(game, Second(game)).Hand.Count);
        }
    }

    [Fact]
    public void CRD_026_the_turn_1_draw_is_not_counted_because_an_empty_pile_draws_nothing_CRD_027()
    {
        // Each Faction has its own deck of 6: the second player's deck is empty after the deal.
        var game = NewGame(7, Params(), Deck(6));
        Assert.Empty(Of(game, Second(game)).Deck);
    }

    [Fact]
    public void CRD_026_the_shipped_card_data_deals_the_decided_starting_hands_from_the_22_Card_deck()
    {
        // The shipped deck is 22 Cards (Forced march made it 6, Field depot 7, New FOB 8, Bridgelayer 9, Sabotage 10, Recon 11, Hasty Repairs 12, Fortified Position 13, Call In The Big Guns 14, Free re-rolls 15, Heal Brigade 16, Continuous Shelling 17, Rousing Speech 18, Dig in 19, DEC-149 second copies of Rousing Speech and Dig in 21, Random small Brigade 22), so it covers the second player's 6 (P-CRD-01 + P-TRN-01).
        // The failing case is still covered by the one-Card-short test above.
        var game = NewGame(7, ShippedCardParams(), CardTable.LoadShipped());
        Assert.All(game.Factions, f => Assert.Equal(22, f.Deck.Count + f.Hand.Count));
    }

    [Fact]
    public void CRD_011_a_card_entry_carries_name_cp_copies_and_the_single_use_flag()
    {
        Assert.True(TestCards().TryGet("gamma", out var gamma));
        Assert.Equal(("Gamma", 3, 4, true), (gamma.Name, gamma.CpCost, gamma.Copies, gamma.SingleUse));
        Assert.True(TestCards().TryGet("alpha", out var alpha));
        Assert.False(alpha.SingleUse);
    }

    [Fact]
    public void CRD_004_P_CRD_01_the_first_player_starts_with_the_listed_hand_size()
    {
        foreach (var seed in Seeds)
        {
            var game = NewGame(seed);
            Assert.Equal(5 + 1, Of(game, game.ActiveFaction!).Hand.Count); // the first player also draws on turn 1 (CRD-005)
        }
        var three = NewGame(7, Params(hand: 3));
        Assert.Equal(3 + 1, Of(three, three.ActiveFaction!).Hand.Count);
    }

    [Fact]
    public void CRD_018_P_TRN_01_the_second_player_starts_with_extra_cards()
    {
        var game = NewGame();
        Assert.Equal(5 + 1, Of(game, game.ActiveFaction!).Hand.Count); // 5 dealt, 1 drawn on turn 1 (CRD-005)
        Assert.Equal(6, Of(game, Second(game)).Hand.Count); // 5 dealt, 1 extra, not yet drawn
        var two = NewGame(7, Params(extra: 2));
        Assert.Equal(7, Of(two, Second(two)).Hand.Count);
        Assert.Equal(5 + 1, Of(two, two.ActiveFaction!).Hand.Count);
    }

    [Fact]
    public void TRN_033_the_extra_card_goes_to_whoever_goes_second_under_each_seed()
    {
        var firsts = new HashSet<string>();
        foreach (var seed in Seeds)
        {
            var game = NewGame(seed);
            firsts.Add(game.ActiveFaction!);
            Assert.Equal(5 + 1, Of(game, game.ActiveFaction!).Hand.Count); // dealt 5, drew 1
            Assert.Equal(5 + 1, Of(game, Second(game)).Hand.Count); // dealt 5 plus the extra Card
        }
        Assert.Equal(2, firsts.Count);
    }

    [Fact]
    public void TEC_008_same_seed_gives_the_same_decks_hands_and_hash_and_other_seeds_differ()
    {
        var a = NewGame(7);
        var b = NewGame(7);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        foreach (var f in a.Factions)
        {
            Assert.Equal(Of(b, f.Id).Deck, f.Deck);
            Assert.Equal(Of(b, f.Id).Hand, f.Hand);
        }
        var orders = Seeds.Select(s => string.Join("|", NewGame(s).Factions.Select(f => string.Join(",", f.Hand.Concat(f.Deck))))).Distinct().Count();
        Assert.True(orders > 1, "different seeds should give at least one different deck order");
    }

    [Fact]
    public void TEC_008_replay_rebuilds_the_same_cards()
    {
        var game = NewGame(7);
        Assert.True(game.ApplyCommand(new EndTurnCommand(game.ActiveFaction!)).Accepted);
        var replayed = StartedGame.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params(), TestCards());
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void DLV_014_a_missing_hand_size_or_extra_card_parameter_fails_the_load_naming_it()
    {
        var noHand = ParameterTable.Parse(BaseParams + "P-TRN-01 = 1");
        var noExtra = ParameterTable.Parse(BaseParams + "P-CRD-01 = 5");
        Assert.Contains("P-CRD-01", Assert.Throws<MissingParameterException>(() => NewGame(7, noHand)).Message);
        Assert.Contains("P-TRN-01", Assert.Throws<MissingParameterException>(() => NewGame(7, noExtra)).Message);
    }

    [Fact]
    public void DLV_014_a_missing_cards_per_turn_parameter_fails_the_load_naming_it()
    {
        var none = ParameterTable.Parse(BaseParams + "P-CRD-01 = 5\nP-TRN-01 = 1");
        Assert.Contains("P-CRD-02", Assert.Throws<MissingParameterException>(() => NewGame(7, none)).Message);
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(1, shipped.GetInt("P-CRD-02"));
        Assert.False(shipped.IsPlaceholder("P-CRD-02"));
    }

    [Fact]
    public void DLV_014_a_card_with_no_copies_or_no_cp_cost_is_a_load_error_naming_it()
    {
        var noCopies = Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1}}}"));
        Assert.Contains("\"copies\"", noCopies.Message);
        var noCost = Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"copies\":1}}}"));
        Assert.Contains("\"cpCost\"", noCost.Message);
        Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":0}}}"));
    }

    [Fact]
    public void CRD_001_a_card_with_a_cp_cost_below_1_is_a_load_error()
    {
        var e = Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":0,\"copies\":1}}}"));
        Assert.Contains("cpCost must be at least 1", e.Message);
        Assert.Equal(1, CardTable.Parse("{\"version\":1,\"cards\":{\"x\":{\"name\":\"X\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}}}").Count);
    }

    [Theory]
    [InlineData("A\\nB")]
    [InlineData("A\\rB")]
    [InlineData("A pool=Core")]
    public void TEC_008_a_card_name_with_a_line_break_or_a_pool_marker_is_a_load_error(string escapedName)
    {
        var json = "{\"version\":1,\"cards\":{\"x\":{\"name\":\"" + escapedName + "\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}}}";
        Assert.Contains("name must not contain", Assert.Throws<CardFormatException>(() => CardTable.Parse(json)).Message);
    }

    [Fact]
    public void DLV_014_the_shipped_hand_size_and_extra_card_are_decided_values_without_a_placeholder_marker()
    {
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(5, shipped.GetInt("P-CRD-01"));
        Assert.Equal(1, shipped.GetInt("P-TRN-01"));
        Assert.False(shipped.IsPlaceholder("P-CRD-01"));
        Assert.False(shipped.IsPlaceholder("P-TRN-01"));
    }

    [Fact]
    public void TEC_019_the_card_state_text_has_no_floating_point_value()
    {
        var text = NewGame().CanonicalText();
        var cardLines = text.Split('\n').Where(l => l.StartsWith("cardstate=") || l.StartsWith("cards="));
        Assert.All(cardLines, l => Assert.DoesNotMatch(@"[0-9]\.[0-9]", l));
        foreach (var t in new[] { typeof(FactionState), typeof(CardType) })
            // CardType.RepairShare is the one decimal: TEC-019 allows decimals, and it is a fixed fraction read from data (TEC-018), not a computed state value.
            Assert.DoesNotContain(t.GetProperties(), p => p.PropertyType == typeof(double) || p.PropertyType == typeof(float) || (p.PropertyType == typeof(decimal) && (p.Name != nameof(CardType.RepairShare) && p.Name != nameof(CardType.HealShare))));
    }

    [Fact]
    public void TEC_008_a_new_game_with_cards_has_a_pinned_canonical_text_and_hash()
    {
        // First computed independently in Python (scratchpad pin139.py), not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = NewGame(7);
        Assert.Equal(PinnedText, game.CanonicalText());
        Assert.Equal(PinnedHash, game.ComputeHash());
    }

    // ---- Draw step (CD1-140)

    private static void End(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction!)).Accepted);

    private static readonly string[] Pile = { "alpha", "bravo", "gamma", "gamma" };

    [Fact]
    public void TRN_005_the_phases_run_start_of_turn_income_draw_actions_with_cards()
    {
        var seen = new List<TurnPhase>();
        var game = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params(), (p, f) => seen.Add(p), TestCards());
        Assert.Equal(new[] { TurnPhase.StartOfTurn, TurnPhase.Income, TurnPhase.Draw, TurnPhase.Actions }, seen);
        seen.Clear();
        End(game);
        Assert.Equal(new[] { TurnPhase.EndOfTurn, TurnPhase.StartOfTurn, TurnPhase.Income, TurnPhase.Draw, TurnPhase.Actions }, seen);
    }

    [Fact]
    public void CRD_005_P_CRD_02_a_faction_draws_one_card_from_the_top_of_its_deck_into_its_hand()
    {
        var game = NewGame(7);
        var next = Of(game, Second(game));
        var top = next.Deck[0];
        var deckBefore = next.Deck.Count;
        var handBefore = next.Hand.ToList();
        End(game);
        Assert.Equal(deckBefore - 1, next.Deck.Count);
        Assert.Equal(handBefore.Append(top), next.Hand);
    }

    [Fact]
    public void CRD_005_P_CRD_02_two_cards_are_drawn_when_the_data_says_2()
    {
        var game = NewGame(7, Params(draw: 2));
        Assert.Equal(5 + 2, Of(game, game.ActiveFaction!).Hand.Count); // turn 1 draws too
        var next = Of(game, Second(game));
        var top = next.Deck.Take(2).ToList();
        var handBefore = next.Hand.ToList();
        End(game);
        Assert.Equal(handBefore.Concat(top), next.Hand);
    }

    [Fact]
    public void CRD_005_the_first_player_draws_on_turn_1_under_each_seed()
    {
        foreach (var seed in Seeds)
        {
            var game = NewGame(seed);
            var first = Of(game, game.ActiveFaction!);
            Assert.Equal(1, game.TurnNumber);
            Assert.Equal(5 + 1, first.Hand.Count);
            Assert.Equal(9 - 5 - 1, first.Deck.Count);
        }
    }

    [Fact]
    public void TRN_005_only_the_active_faction_draws()
    {
        var game = NewGame(7);
        var waiting = Of(game, Second(game));
        var (deck, hand) = (waiting.Deck.ToList(), waiting.Hand.ToList());
        TurnPhases.Draw(game, game.ActiveFaction!);
        Assert.Equal(deck, waiting.Deck);
        Assert.Equal(hand, waiting.Hand);
    }

    [Fact]
    public void CRD_015_an_empty_deck_is_made_from_the_shuffled_discard_pile_and_one_card_is_drawn()
    {
        var game = NewGame(7);
        var east = Of(game, "east"); // east goes second under seed 7
        Assert.Equal("west", game.ActiveFaction);
        east._deck.Clear();
        east._discard.AddRange(Pile);
        var handBefore = east.Hand.Count;
        End(game);
        // Fixed values from an independent Python model of the seeded source and the shuffle (SplitMix64, first player, two deck shuffles, then this reshuffle).
        Assert.Equal(new[] { "alpha", "gamma", "gamma" }, east.Deck);
        Assert.Equal(handBefore + 1, east.Hand.Count);
        Assert.Equal("bravo", east.Hand[^1]);
        Assert.Empty(east.Discard);
        Assert.Contains("random=6653367501949350315\n", game.CanonicalText());
    }

    [Fact]
    public void CRD_015_the_discard_pile_is_left_alone_while_the_deck_has_cards()
    {
        var game = NewGame(7);
        var east = Of(game, "east");
        east._discard.Add("alpha");
        var random = game.CanonicalText().Split('\n').Single(l => l.StartsWith("random="));
        End(game);
        Assert.Equal(new[] { "alpha" }, east.Discard);
        Assert.Contains(random + "\n", game.CanonicalText());
    }

    private static string RunReshuffle(ulong seed)
    {
        var g = NewGame(seed);
        var next = Of(g, Second(g));
        next._deck.Clear();
        next._discard.AddRange(Pile);
        End(g);
        return g.ComputeHash() + string.Join(",", next.Deck) + next.Hand[^1];
    }

    [Fact]
    public void CRD_015_TEC_008_the_same_seed_and_commands_give_the_same_reshuffle_and_hash()
    {
        Assert.Equal(RunReshuffle(7), RunReshuffle(7));
        Assert.True(Seeds.Select(RunReshuffle).Distinct().Count() > 1, "different seeds should differ");
    }

    [Fact]
    public void CRD_014_a_hand_of_8_still_draws_and_holds_9()
    {
        var game = NewGame(7);
        var east = Of(game, "east");
        east._deck.AddRange(east._hand);
        east._hand.Clear();
        east._hand.AddRange(east._deck.GetRange(east._deck.Count - 8, 8));
        east._deck.RemoveRange(east._deck.Count - 8, 8);
        Assert.Equal(8, east.Hand.Count);
        End(game);
        Assert.Equal(9, east.Hand.Count);
    }

    [Fact]
    public void CRD_005_with_deck_and_discard_both_empty_nothing_is_drawn_and_the_turn_goes_on()
    {
        // Not specified by any rule; assumed here, Alex to confirm.
        var game = NewGame(7);
        var east = Of(game, "east");
        east._deck.Clear();
        var before = east.Hand.ToList();
        var random = game.CanonicalText().Split('\n').Single(l => l.StartsWith("random="));
        End(game);
        Assert.Equal(before, east.Hand);
        Assert.Equal("east", game.ActiveFaction);
        Assert.Equal(TurnPhase.Actions, game.Phase);
        Assert.Contains(random + "\n", game.CanonicalText());
    }

    [Fact]
    public void DLV_013_a_game_replayed_from_its_seed_and_log_has_the_same_draws_and_hash()
    {
        var game = NewGame(7);
        for (var i = 0; i < 5; i++) End(game);
        var replayed = StartedGame.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params(), TestCards());
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(game.Factions.Select(f => string.Join(",", f.Hand)), replayed.Factions.Select(f => string.Join(",", f.Hand)));
    }

    [Fact]
    public void DLV_013_CRD_015_CRD_006_a_game_built_by_commands_fills_the_discard_pile_reshuffles_and_replays_to_the_same_hash()
    {
        // Draw 4 a turn with a limit of 5: each turn ends with 4 discards (the first Card of the hand each time), so the discard
        // pile fills through commands only and west's third turn reshuffles it. Fixed values come from an independent Python model
        // of the seeded source and the shuffle (SplitMix64, first player, two deck shuffles, then west's reshuffle of its 4-Card pile).
        var p = Params(draw: 4, limit: 5);
        var game = NewGame(7, p);
        void DiscardDown(string faction)
        {
            var f = Of(game, faction);
            while (f.Hand.Count > 5) Assert.True(game.ApplyCommand(new DiscardCommand(faction, f.Hand[0])).Accepted);
        }
        var west = Of(game, "west");
        var east = Of(game, "east");
        DiscardDown("west");
        End(game);
        DiscardDown("east");
        Assert.Equal(new[] { "gamma", "alpha", "gamma", "gamma" }, east.Discard);
        End(game);
        Assert.Equal(9, west.Hand.Count);
        Assert.Contains("random=6653367501949350315\n", game.CanonicalText());
        DiscardDown("west");
        Assert.Equal(new[] { "gamma", "gamma", "gamma", "gamma", "alpha" }, west.Hand);
        Assert.Equal(new[] { "bravo", "alpha", "alpha", "bravo" }, west.Discard);
        Assert.Empty(west.Deck);

        var replayed = StartedGame.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), p, TestCards());
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(game.Factions.Select(f => string.Join(",", f.Hand) + "|" + string.Join(",", f.Discard)),
                     replayed.Factions.Select(f => string.Join(",", f.Hand) + "|" + string.Join(",", f.Discard)));
    }

    [Fact]
    public void FOW_008_a_Recon_reveal_adds_one_recon_line_before_the_turn_line_and_the_hash_is_pinned()
    {
        // First computed independently in Python (scratchpad pin153.py) from PinnedText with the line inserted, not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = NewGame(7);
        game.AddReconReveal("west", HexCoord.FromOffset(3, 1));
        Assert.Equal(PinnedText.Replace("turn=1 active=west", "recon=west at=3,1 until=2\nturn=1 active=west"), game.CanonicalText());
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("8db3370c772908f8b0fcd142261c4400c5085efd30e8f1b18133318aca1ef85b", game.ComputeHash());
    }

    private const string PinnedText =
        "weirdwar.state.v1\n" +
        "seed=7\n" +
        "random=9344711191398858092\n" +
        "tally=0\n" +
        "map=9e42203dc85df636af50dbd2072184e378bafb5e4b3c8c8c1f089dcb0262202b\n" +
        "parameters=4148b4939cbe9dcdcc9417aa1d13863d782923fc4154296105c7da9cc07121b7\n" +
        "sectiontypes=548e75c529dc4f67da18a144d4a059345b5b59f5a3400791a0baf4e2563d0bb5\n" +
        "faction=east reserve=5 cp=0 brigades=1\n" +
        "faction=west reserve=10 cp=2 brigades=1\n" +
        "cards=f124f0993e5806815a9423432390938e4fe4e65d7b7880c4bcefe64c1b6e7327\n" +
        "cardstate=east deck=bravo,alpha,gamma hand=gamma,alpha,gamma,gamma,alpha,bravo discard=\n" +
        "cardstate=west deck=alpha,bravo,gamma hand=gamma,gamma,gamma,alpha,bravo,alpha discard=\n" +
        "location=hq-east owner=east\n" +
        "location=hq-west owner=west\n" +
        "known=east hq-east owner=east type=Hq\n" +
        "known=west hq-west owner=west type=Hq\n" +
        "nextbrigade=3\n" +
        "brigade=1 faction=east number=1 sp=90 sections=infantry:10,infantry:10,infantry:10 at=5,1\n" +
        "brigade=2 faction=west number=1 sp=90 sections=infantry:10,infantry:10,infantry:10 at=0,2\n" +
        "turn=1 active=west phase=Actions\n" +
        "log=0\n" +
        "digest=0000000000000000000000000000000000000000000000000000000000000000\n";
    // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
    private const string PinnedHash = "e61e244bb237744f63f430cf203fb5c95177eb8254a42229c7f61ad7e398b218";
}
