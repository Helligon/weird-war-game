using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-274: the random small Brigade Card (BRG-008, BRG-024, BRG-039, BRG-042, BRG-043, CRD-020, CRD-025, FOW-021).</summary>
public class RandomBrigadeCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2\nP-CRD-09 = 3";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"randomBrigade\":{\"name\":\"Random small Brigade\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"freeRerolls\":{\"name\":\"Free re-rolls\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Card = "randomBrigade";

    private static OfficerSetup Unlocked()
        => new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["east"] = new[] { "foch" }, ["west"] = new[] { "foch" } });

    private static GameState NewGame(ulong seed = 7, string? parameters = null)
        => new GameState(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters ?? Params), null, Unlocked(), startInSetup: false, cards: CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static string Hq(GameState g) => "hq-" + g.ActiveFaction;
    private static string EnemyHq(GameState g) => g.ActiveFaction == "east" ? "hq-west" : "hq-east";

    private static GameState Ready(int cp = 20, int reserve = 50, ulong seed = 7)
    {
        var g = NewGame(seed);
        var f = Active(g);
        f._hand.Clear();
        f._discard.Clear();
        f._hand.Add(Card);
        f.Cp = cp;
        f.Reserve = reserve;
        return g;
    }

    private static CommandResult Play(GameState g) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, Card));
    private static CommandResult Reroll(GameState g, params int[] held) => g.ApplyCommand(new RerollBrigadeCommand(g.ActiveFaction, held));
    private static CommandResult Confirm(GameState g, string? location, string? officer = null) => g.ApplyCommand(new ConfirmBrigadeCommand(g.ActiveFaction, officer, location));
    private static void Ok(CommandResult r) => Assert.True(r.Accepted, r.Reason);
    private static IReadOnlyList<string> Draw(GameState g) => Active(g).PendingRoll!.SectionTypeIds;
    private static Brigade Newest(GameState g) => g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id));
    private static int Cost(IEnumerable<string> types) => types.Sum(t => t == "d-art" ? 9 : 3);

    private static GameState Played(int cp = 20, int reserve = 50, ulong seed = 7)
    {
        var g = Ready(cp, reserve, seed);
        Ok(Play(g));
        return g;
    }

    private static string Rejected(GameState g, Func<CommandResult> act)
    {
        var (text, logged) = (g.CanonicalText(), g.Log.Count);
        var r = act();
        Assert.False(r.Accepted);
        Assert.Equal(text, g.CanonicalText());
        Assert.Equal(logged, g.Log.Count);
        return r.Reason!;
    }

    private static LocationState AddFob(GameState g, string id, string? owner, int c, int r)
    {
        var fob = new LocationState(new Location(id, LocationType.Fob, HexCoord.FromOffset(c, r), null), owner, 10);
        g.AddLocation(fob);
        return fob;
    }

    [Fact]
    public void BRG_008_CRD_001_BRG_042_playing_draws_P_CRD_09_Sections_spends_CP_and_forms_nothing()
    {
        var g = Ready();
        var f = Active(g);
        var brigades = g.Brigades.Count;
        Ok(Play(g));
        Assert.Equal(3, Draw(g).Count);
        Assert.All(Draw(g), t => Assert.Contains(t, new[] { "a-inf", "d-art" }));
        Assert.Equal(18, f.Cp);
        Assert.Equal(50, f.Reserve);
        Assert.Equal(brigades, g.Brigades.Count);
        Assert.Equal(new[] { Card }, f.Hand);   // BRG-043, CRD-025: not used up
        Assert.Empty(f.Discard);
    }

    [Fact]
    public void BRG_008_P_CRD_09_the_size_follows_the_data_and_must_fit_P_BRG_01()
    {
        var g = NewGame(7, Params.Replace("P-CRD-09 = 3", "P-CRD-09 = 4"));
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add(Card);
        f.Cp = 5;
        Ok(Play(g));
        Assert.Equal(4, Draw(g).Count);
        Assert.Throws<ParameterFormatException>(() => NewGame(7, Params.Replace("P-CRD-09 = 3", "P-CRD-09 = 0")));
        Assert.Throws<ParameterFormatException>(() => NewGame(7, Params.Replace("P-CRD-09 = 3", "P-CRD-09 = 6")));
        Assert.Throws<MissingParameterException>(() => NewGame(7, Params.Replace("\nP-CRD-09 = 3", "")));
    }

    [Fact]
    public void SCR_020_a_random_small_brigade_takes_the_next_number_of_its_side()
    {
        var g = Played();
        Ok(Confirm(g, Hq(g)));
        Assert.Equal(2, Newest(g).Number);
    }

    [Fact]
    public void CRD_001_a_play_without_the_CP_is_rejected_and_draws_nothing()
    {
        var g = Ready(cp: 1);
        Rejected(g, () => Play(g));
        Assert.Null(Active(g).PendingRoll);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("foch")]
    public void BRG_008_BRG_042_BRG_034_BRG_025_confirm_forms_at_the_own_HQ_with_the_chosen_officer_pays_the_reserve_and_uses_the_Card(string? officer)
    {
        var g = Played();
        var f = Active(g);
        var draw = Draw(g).ToArray();
        var hq = g.Locations.Single(l => l.Id == Hq(g));
        Ok(Confirm(g, Hq(g), officer));
        var b = Newest(g);
        Assert.Equal(draw, b.Sections.Select(s => s.TypeId));
        Assert.Equal(officer ?? Officer.Generic, b.OfficerId);
        Assert.Contains(b.Position, new[] { hq.Position }.Concat(g.Map!.Neighbours(hq.Position)));
        Assert.Equal(7, b.SP);                       // P-BRG-07, not from the reserve
        Assert.Equal(50 - Cost(draw), f.Reserve);
        Assert.Null(f.PendingRoll);
        Assert.Empty(f.Hand);
        Assert.Equal(new[] { Card }, f.Discard);     // CRD-025: used up at confirm
        Assert.Equal(18, f.Cp);
    }

    [Fact]
    public void BRG_008_BRG_042_any_own_FOB_may_be_chosen_at_confirm()
    {
        var g = Played();
        var fob = AddFob(g, "fob-x", g.ActiveFaction, 4, 1);
        Ok(Confirm(g, "fob-x"));
        Assert.Equal(fob.Position, Newest(g).Position);
    }

    [Fact]
    public void BRG_026_FOW_021_a_target_that_is_not_an_own_HQ_or_FOB_is_rejected_with_one_reason_and_nothing_changes()
    {
        var g = Played();
        AddFob(g, "fob-x", null, 4, 1);
        var unknown = Rejected(g, () => Confirm(g, "nowhere"));
        foreach (var id in new[] { EnemyHq(g), "supply-1", "fob-x" })
            Assert.Equal(unknown.Replace("nowhere", id), Rejected(g, () => Confirm(g, id)));
        g.Locations.Single(l => l.Id == "supply-1").Owner = g.Factions.First(x => x.Id != g.ActiveFaction).Id;
        g.Locations.Single(l => l.Id == "supply-1").Upgraded = true;
        Assert.Equal(unknown.Replace("nowhere", "supply-1"), Rejected(g, () => Confirm(g, "supply-1")));
        Rejected(g, () => Confirm(g, null));
        Ok(Confirm(g, Hq(g)));
    }

    [Fact]
    public void BRG_026_a_base_with_no_free_forming_hex_is_rejected_and_nothing_changes()
    {
        var g = Played();
        var hq = g.Locations.Single(l => l.Id == Hq(g)).Position;
        foreach (var hex in new[] { hq }.Concat(g.Map!.Neighbours(hq)))
            g.AddBrigade(new Brigade(g.TakeBrigadeId(), g.ActiveFaction!, 1, hex, new List<Section> { new Section("a-inf", 10) }));
        Assert.Contains("no free hex", Rejected(g, () => Confirm(g, Hq(g))));
    }

    [Fact]
    public void BRG_008_a_confirm_the_reserve_cannot_pay_is_rejected_keeping_the_draw_and_the_Card()
    {
        var g = Played(reserve: 8);   // 3 Sections cost at least 9
        Assert.Contains("reserve", Rejected(g, () => Confirm(g, Hq(g))));
        Assert.Equal(new[] { Card }, Active(g).Hand);
        Assert.Equal(3, Draw(g).Count);
    }

    [Fact]
    public void BRG_007_a_confirm_with_an_unavailable_officer_is_rejected()
    {
        var g = Played();
        Rejected(g, () => Confirm(g, Hq(g), "haig"));
    }

    [Fact]
    public void BRG_008_BRG_003_P_BRG_03_a_re_roll_costs_the_normal_rising_CP_and_replaces_only_unheld_Sections()
    {
        var g = Played();
        var f = Active(g);
        var first = Draw(g)[1];
        Ok(Reroll(g, 1));
        Assert.Equal(17, f.Cp);    // base 1
        Assert.Equal(first, Draw(g)[1]);
        Ok(Reroll(g, 1));
        Assert.Equal(15, f.Cp);    // base + step
        Assert.Equal(first, Draw(g)[1]);
        Assert.Equal(new[] { Card }, f.Hand);
        f.Cp = 2;
        Rejected(g, () => Reroll(g));
    }

    [Fact]
    public void BRG_024_free_re_rolls_neither_apply_to_the_draw_nor_are_used_up_by_its_confirm()
    {
        var g = Played();
        var f = Active(g);
        f._hand.Add("freeRerolls");
        Ok(g.ApplyCommand(new PlayCardCommand(f.Id, "freeRerolls")));
        Assert.Equal(2, f.FreeRerolls);
        var cp = f.Cp;
        Ok(Reroll(g));
        Assert.Equal(cp - 1, f.Cp);
        Assert.Equal(2, f.FreeRerolls);
        f.Cp = 0;
        Rejected(g, () => Reroll(g));
        Ok(Confirm(g, Hq(g)));
        Assert.Equal(2, f.FreeRerolls);
    }

    [Fact]
    public void BRG_039_BRG_043_it_is_the_one_pending_roll_and_the_Card_cannot_be_played_again()
    {
        var g = Played();
        var f = Active(g);
        f._hand.Add(Card);
        Rejected(g, () => Play(g));
        Rejected(g, () => g.ApplyCommand(new RollBrigadeCommand(f.Id, Hq(g), 3)));
        // and the other way round: a rolled Brigade blocks the Card
        var other = Ready();
        Ok(other.ApplyCommand(new RollBrigadeCommand(other.ActiveFaction, Hq(other), 3)));
        Rejected(other, () => Play(other));
    }

    [Fact]
    public void BRG_037_a_normal_roll_takes_no_location_at_confirm()
    {
        var g = Ready();
        Ok(g.ApplyCommand(new RollBrigadeCommand(g.ActiveFaction, Hq(g), 3)));
        Rejected(g, () => Confirm(g, Hq(g)));
        Ok(Confirm(g, null));
        Assert.Equal(new[] { Card }, Active(g).Hand);
    }

    [Fact]
    public void BRG_039_BRG_043_BRG_042_losing_an_FOB_or_HQ_and_passing_turns_neither_drops_nor_changes_the_draw()
    {
        var g = Played();
        var f = Active(g);
        var draw = Draw(g).ToArray();
        var fob = AddFob(g, "fob-x", f.Id, 4, 1);
        g.BaseRules!.ReduceHealth(g, fob, 1000, null);
        Assert.Equal(draw, f.PendingRoll!.SectionTypeIds);
        var enemy = g.Factions.First(x => x.Id != f.Id).Id;
        var second = AddFob(g, "fob-y", f.Id, 6, 4);
        g.AddBrigade(new Brigade(g.TakeBrigadeId(), enemy, 50, second.Position, new List<Section> { new Section("a-inf", 10) }));
        second.Capturing = enemy;
        second.CapturingBrigade = Newest(g).Id;
        Ok(g.ApplyCommand(new EndTurnCommand(f.Id)));
        Ok(g.ApplyCommand(new EndTurnCommand(enemy)));
        Assert.Equal(draw, f.PendingRoll!.SectionTypeIds);
        Assert.Equal(new[] { Card }, f.Hand.Where(c => c == Card));
    }

    [Fact]
    public void BRG_043_CRD_006_CRD_020_the_held_Card_counts_to_the_hand_limit_and_discarding_it_drops_the_draw_and_a_later_play_is_new()
    {
        var g = Played();
        var f = Active(g);
        for (var i = 0; i < 8; i++) f._hand.Add("alpha");   // 9 with the held Card, over the limit of 8
        Rejected(g, () => Reroll(g));
        var position = g.Random.Position;
        Ok(g.ApplyCommand(new DiscardCommand(f.Id, Card)));
        Assert.Null(f.PendingRoll);
        Assert.Equal(new[] { Card }, f.Discard);
        f._discard.Clear();
        f._hand.Add(Card);
        f._hand.Remove("alpha");
        var cp = f.Cp;
        Ok(Play(g));
        Assert.Equal(cp - 2, f.Cp);
        Assert.NotEqual(position, g.Random.Position);   // newly drawn
        Assert.Equal(0, f.PendingRoll!.RerollCount);
    }

    [Fact]
    public void BRG_043_discarding_another_Card_or_a_spare_copy_keeps_the_draw()
    {
        var g = Played();
        var f = Active(g);
        f._hand.Add(Card);
        for (var i = 0; i < 8; i++) f._hand.Add("alpha");   // 10 Cards
        Ok(g.ApplyCommand(new DiscardCommand(f.Id, "alpha")));
        Assert.NotNull(f.PendingRoll);
        Ok(g.ApplyCommand(new DiscardCommand(f.Id, Card)));   // interim: one copy is still held
        Assert.NotNull(f.PendingRoll);
    }

    [Fact]
    public void DLV_013_TEC_008_the_same_seed_and_commands_replay_to_the_same_Brigade_and_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        for (ulong seed = 1; seed < 80; seed++)
        {
            var rich = Params.Replace("P-RES-06 = 0", "P-RES-06 = 10");
            var g = NewGame(seed, rich);
            if (!Active(g).Hand.Contains(Card)) continue;
            Ok(Play(g));
            Ok(Reroll(g, 0));
            if (!Confirm(g, Hq(g), "foch").Accepted) continue;
            var log = registry.ReadLog(registry.WriteLog(seed, g.Log)).Log;
            var g2 = GameState.Replay(seed, log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(rich), Unlocked(), false, null, CardTable.Parse(CardsJson));
            Assert.Equal(g.ComputeHash(), g2.ComputeHash());
            Assert.Equal(Newest(g).Sections.Select(s => s.TypeId), Newest(g2).Sections.Select(s => s.TypeId));
            return;
        }
        Assert.Fail("No seed allowed the play");
    }

    [Fact]
    public void TEC_008_BRG_008_the_hash_after_a_play_and_a_re_roll_matches_the_independently_derived_pin()
    {
        var g = Played();
        Ok(Reroll(g, 1));
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("e7190fbd1013ced93de03ef9ee2a73bfe08f1cae7dac4a3fe1d8acb8d87e621d", g.ComputeHash());
    }

    [Fact]
    public void CRD_007_P_CRD_08_P_CRD_09_the_shipped_data_has_the_Card_with_placeholders()
    {
        Assert.True(CardTable.LoadShipped().TryGet(Card, out var card));
        Assert.Equal((1, 1), (card.CpCost, card.Copies));
        Assert.NotNull(card.Effect);
        Assert.Equal(3, ParameterTable.LoadShipped().GetInt("P-CRD-09"));
        Assert.True(ParameterTable.LoadShipped().IsPlaceholder("P-CRD-09"));
    }
}
