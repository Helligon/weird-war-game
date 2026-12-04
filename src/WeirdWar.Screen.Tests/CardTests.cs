using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>Resupply and Cards on the screen (SCR-006). East is to move in the demo; its hand and figures are set.</summary>
public class CardTests
{
    private static readonly (int Column, int Row) Hq = (2, 6);
    private static readonly (int Column, int Row) Guns = (2, 5);

    private static CampaignSession Holding(params string[] hand)
    {
        var state = DemoGame.Start();
        var east = state.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.AddRange(hand);
        east.Cp = 10;
        east.Reserve = 100;
        return new CampaignSession(state);
    }

    private static FactionState East(CampaignSession s) => s.State.Factions.Single(f => f.Id == "east");

    private static Brigade At(CampaignSession s, (int Column, int Row) hex) =>
        s.State.Brigades.Single(b => b.Position.ToOffset() == hex);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    // East's HQ is reloading and its gun Brigade has fired, so both can be reloaded (BOM-022).
    private static CampaignSession Fired()
    {
        var s = Holding("continuousShelling");
        s.State.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Hq).BombardReadyTurn = s.State.TurnNumber + 2;
        At(s, Guns).BombardedTurn = s.State.TurnNumber;
        return s;
    }

    private static void AssertPlayed(CampaignSession s, string name)
    {
        Assert.Empty(East(s).Hand);
        Assert.Null(s.CardAction);
        Assert.Contains("YOU PLAYED " + name, string.Join(" ", s.Log(1000)));
    }

    [Fact]
    public void SCR_006_a_brigade_is_resupplied_by_the_amount_picked_and_confirmed()
    {
        var s = Holding();
        At(s, Guns).SP = 5;
        Click(s, Guns);
        Assert.True(s.CanResupply);

        s.OpenResupply();
        var most = s.CardAction!.Amount!.Value;
        Assert.True(most > 3);
        s.ChangeAmount(1000);
        Assert.Equal(most, s.CardAction!.Amount);
        s.ChangeAmount(-1000);
        s.ChangeAmount(2);
        Assert.Equal(3, s.CardAction!.Amount);
        Assert.Equal(5, At(s, Guns).SP);
        Assert.Empty(s.MoveHexes);

        Assert.True(s.ConfirmAction());

        Assert.Equal(8, At(s, Guns).SP);
        Assert.Equal(97, East(s).Reserve);
        Assert.Null(s.CardAction);
        Assert.StartsWith("SP 8", s.Panel!.SupplyLine);
    }

    [Fact]
    public void SCR_006_a_brigade_the_core_will_not_resupply_has_no_resupply_button()
    {
        var s = Holding();
        At(s, (4, 6)).SP = 1;
        Click(s, (4, 6));
        Assert.False(s.CanResupply);
    }

    [Theory]
    [InlineData("draw2", "DRAW 2")]
    [InlineData("freeRerolls", "FREE RE-ROLLS")]
    [InlineData("gainSp", "GAIN SP")]
    public void SCR_006_a_card_with_no_target_is_played_once_confirmed(string card, string name)
    {
        var s = Holding(card);
        var cost = s.Hand[0].CpCost;

        s.ClickCard(card);

        Assert.Equal(name, s.CardAction!.Title);
        Assert.Equal("PLAY", s.CardAction.ConfirmText);
        Assert.Equal(10, East(s).Cp);
        Assert.True(s.ConfirmAction());
        Assert.Null(s.CardAction);
        Assert.Equal(10 - cost, East(s).Cp);
        Assert.Contains("YOU PLAYED " + name, string.Join(" ", s.Log(1000)));
    }

    [Theory]
    [InlineData("extraSection", "EXTRA SECTION")]
    [InlineData("healBrigade", "HEAL BRIGADE")]
    [InlineData("rousingSpeech", "ROUSING SPEECH")]
    public void SCR_006_a_brigade_card_marks_only_the_cores_targets_and_a_click_plays_it(string card, string name)
    {
        var s = Holding(card);
        At(s, Guns).Sections[0].Health -= 1;

        s.ClickCard(card);

        var valid = CardTargets.Of(s.State, "east", card).Targets
            .Select(t => s.State.Brigades.Single(b => b.Id == t.BrigadeId).Position.ToOffset()).ToList();
        Assert.NotEmpty(valid);
        Assert.Equal(valid.OrderBy(h => h), s.TargetHexes.OrderBy(h => h));
        Click(s, valid[0]);
        AssertPlayed(s, name);
    }

    [Fact]
    public void SCR_006_the_resupply_card_asks_for_a_brigade_then_an_amount()
    {
        var s = Holding("resupply");
        At(s, (4, 6)).SP = 5;

        s.ClickCard("resupply");
        Assert.Equal(CoreHexes(s, "resupply"), s.TargetHexes.OrderBy(h => h));
        Click(s, (4, 6));

        Assert.Equal("PLAY", s.CardAction!.ConfirmText);
        s.ChangeAmount(4 - s.CardAction.Amount!.Value);
        Assert.True(s.ConfirmAction());
        Assert.Equal(9, At(s, (4, 6)).SP);
        Assert.Equal(96, East(s).Reserve);
        AssertPlayed(s, "RESUPPLY");
    }

    [Theory]
    [InlineData("hastyRepairs", "HASTY REPAIRS")]
    [InlineData("fortifiedPosition", "FORTIFIED POSITION")]
    public void SCR_006_a_repair_card_is_played_on_a_marked_location(string card, string name)
    {
        var s = Holding(card);
        s.State.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Hq).Health -= 5;

        s.ClickCard(card);

        Assert.Equal(CoreHexes(s, card), s.TargetHexes.OrderBy(h => h));
        Assert.Equal(new[] { Hq }, s.TargetHexes);
        Click(s, Hq);
        AssertPlayed(s, name);
    }

    [Fact]
    public void SCR_006_sabotage_is_played_on_a_marked_location()
    {
        var s = Holding("sabotage");
        var land = s.State.Locations.First(l => l.Type == LocationType.Supply);
        land.Owner = "west";
        s.State.AddReconReveal("east", land.Position);

        s.ClickCard("sabotage");

        Assert.Equal(CoreHexes(s, "sabotage"), s.TargetHexes.OrderBy(h => h));
        Assert.Contains(land.Position.ToOffset(), s.TargetHexes);
        Click(s, land.Position.ToOffset());
        AssertPlayed(s, "SABOTAGE");
    }

    [Fact]
    public void SCR_006_continuous_shelling_offers_the_choice_when_a_hex_holds_a_brigade_and_a_location()
    {
        var s = Fired();
        At(s, Guns).Position = HexCoord.FromOffset(Hq.Column, Hq.Row);

        s.ClickCard("continuousShelling");
        Click(s, Hq);

        Assert.Equal(new[] { "HQ", "2ND SUP" }, s.CardAction!.Choices);
        Assert.Single(East(s).Hand);
        s.Choose(1);

        // The Brigade was chosen: it may fire again, and the HQ is still reloading.
        Assert.True(At(s, Hq).IsReloadedIn(s.State.TurnNumber));
        Assert.True(HqReloading(s));
        AssertPlayed(s, "CONTINUOUS SHELLING");
    }

    private static bool HqReloading(CampaignSession s) =>
        s.State.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Hq).BombardReadyTurn > s.State.TurnNumber;

    [Fact]
    public void SCR_006_continuous_shelling_is_played_on_a_location()
    {
        var s = Fired();
        s.ClickCard("continuousShelling");
        Assert.Equal(CoreHexes(s, "continuousShelling"), s.TargetHexes.OrderBy(h => h));

        Click(s, Hq);

        Assert.False(HqReloading(s));
        Assert.False(At(s, Guns).IsReloadedIn(s.State.TurnNumber));
        AssertPlayed(s, "CONTINUOUS SHELLING");
    }

    [Fact]
    public void SCR_006_continuous_shelling_is_played_on_a_marked_brigade_or_location()
    {
        var s = Fired();
        s.ClickCard("continuousShelling");
        Assert.Contains(Hq, s.TargetHexes);
        Assert.Contains(Guns, s.TargetHexes);
        Click(s, Guns);
        AssertPlayed(s, "CONTINUOUS SHELLING");
    }

    [Fact]
    public void SCR_006_SCR_012_a_card_with_too_little_cp_is_not_played_and_the_bar_says_why()
    {
        var s = Holding("gainSp");
        East(s).Cp = 0;

        s.ClickCard("gainSp");

        Assert.Null(s.CardAction);
        Assert.Contains("costs", s.BottomLine);
        Assert.Contains("CP", s.BottomLine);
        Assert.Single(East(s).Hand);
    }

    [Fact]
    public void SCR_006_SCR_012_a_card_with_no_valid_target_is_not_played_and_the_bar_says_why()
    {
        var s = Holding("hastyRepairs");

        s.ClickCard("hastyRepairs");

        Assert.Null(s.CardAction);
        Assert.Equal("Hasty Repairs has no valid target now", s.BottomLine);
        Assert.Single(East(s).Hand);
    }

    [Fact]
    public void SCR_006_targeting_is_cancelled_by_the_button_or_a_click_elsewhere()
    {
        var s = Holding("rousingSpeech");
        s.ClickCard("rousingSpeech");
        s.CancelTargeting();
        Assert.Null(s.CardAction);

        s.ClickCard("rousingSpeech");
        Click(s, (8, 1));

        Assert.Null(s.CardAction);
        Assert.Empty(s.TargetHexes);
        Assert.Single(East(s).Hand);
    }

    private static List<(int Column, int Row)> CoreHexes(CampaignSession s, string card) => CardTargets.Of(s.State, "east", card).Targets
        .Select(t => (t.Hex
            ?? (t.BrigadeId is int id ? s.State.Brigades.Single(b => b.Id == id).Position
                : s.State.Locations.Single(l => l.Id == t.LocationId).Position)).ToOffset())
        .Distinct().OrderBy(h => h).ToList();

    [Theory]
    [InlineData("recon", "RECON")]
    [InlineData("digIn", "DIG IN")]
    [InlineData("bridgelayer", "BRIDGELAYER")]
    [InlineData("fieldDepot", "FIELD DEPOT")]
    [InlineData("newFob", "NEW FOB")]
    public void SCR_006_a_hex_card_marks_only_the_cores_hexes_and_a_click_plays_it(string card, string name)
    {
        var s = Holding(card);
        // Beside the river, so that there is a hex to bridge.
        if (card == "bridgelayer") At(s, Guns).Position = BesideRiver(s);

        s.ClickCard(card);

        var valid = CoreHexes(s, card);
        Assert.NotEmpty(valid);
        Assert.Equal(valid, s.TargetHexes.OrderBy(h => h));
        Click(s, valid[0]);
        AssertPlayed(s, name);
    }

    private static HexCoord BesideRiver(CampaignSession s)
    {
        var map = s.State.Map!;
        return (from c in Enumerable.Range(0, map.Width)
                from r in Enumerable.Range(0, map.Height)
                let h = HexCoord.FromOffset(c, r)
                where s.State.Brigades.All(b => b.Position != h) && map.TerrainAt(h) == TerrainType.Open
                    && h.Neighbours().Any(n => map.Contains(n) && map.TerrainAt(n) == TerrainType.River)
                select h).First();
    }

    private static HexCoord Offset((int Column, int Row) hex) => HexCoord.FromOffset(hex.Column, hex.Row);

    private static IReadOnlyList<CardTarget> Marches(CampaignSession s) => CardTargets.Of(s.State, "east", "forcedMarch").Targets;

    [Fact]
    public void SCR_006_CRD_022_forced_march_picks_a_brigade_then_a_destination_and_marches_in_one_order()
    {
        var s = Holding("forcedMarch");
        var guns = At(s, Guns);

        s.ClickCard("forcedMarch");
        Assert.Equal(Marches(s).Select(t => s.State.Brigades.Single(b => b.Id == t.BrigadeId).Position.ToOffset()).Distinct().OrderBy(h => h),
            s.TargetHexes.OrderBy(h => h));
        Click(s, Guns);

        var ends = Marches(s).Where(t => t.BrigadeId == guns.Id && t.Hex != guns.Position).ToList();
        // The destinations and the other marchers to switch to, and nothing else.
        var others = Marches(s).Where(t => t.BrigadeId != guns.Id)
            .Select(t => s.State.Brigades.Single(b => b.Id == t.BrigadeId).Position);
        Assert.Equal(ends.Select(t => t.Hex!.Value).Concat(others).Select(h => h.ToOffset()).Distinct().OrderBy(h => h),
            s.TargetHexes.OrderBy(h => h));
        Assert.Single(East(s).Hand);
        var far = ends.First(t => t.Path!.Count == 3).Hex!.Value;
        var logged = s.State.Log.Count;
        Click(s, far.ToOffset());

        Assert.Equal(far, guns.Position);
        Assert.Equal(logged + 1, s.State.Log.Count);
        Assert.False(s.CanMarch);
        AssertPlayed(s, "FORCED MARCH");
    }

    [Fact]
    public void SCR_006_forced_march_can_change_the_brigade_before_the_destination()
    {
        var s = Holding("forcedMarch");
        var other = At(s, (4, 6));
        s.ClickCard("forcedMarch");
        Click(s, Guns);
        var first = s.CardAction!.Lines.Last();
        Click(s, (4, 6));

        Assert.NotEqual(first, s.CardAction!.Lines.Last());
        Assert.Single(East(s).Hand);
        var to = s.TargetHexes.First(h => Offset(h).DistanceTo(other.Position) == 3);
        Click(s, to);
        Assert.Equal(Offset(to), other.Position);
    }

    private static readonly (int Column, int Row) Away = (9, 4);

    // Puts an unseen west Brigade at the end of one of the marches and returns that hex.
    private static HexCoord Ambush(CampaignSession s, IEnumerable<HexCoord> ends, int brigade)
    {
        var seen = s.State.FogOfWar!.VisibleHexes(s.State, "east");
        var hex = ends.First(h => !seen.Contains(h) && s.State.Brigades.All(b => b.Position != h));
        s.State.Brigades.Where(b => b.Faction == "west").ElementAt(brigade).Position = hex;
        return hex;
    }

    // East's gun Brigade, out of its base's sight, marches into an unseen enemy two hexes off: one hex is walked and
    // two are left.
    private static (CampaignSession, Brigade, HexCoord) Halted()
    {
        var s = Holding("forcedMarch");
        var guns = At(s, Guns);
        guns.Position = Offset(Away);
        var foe = Ambush(s, Marches(s).Where(t => t.BrigadeId == guns.Id && t.Path!.Count == 2).Select(t => t.Hex!.Value), 0);
        s.ClickCard("forcedMarch");
        Click(s, Away);
        Click(s, foe.ToOffset());
        return (s, guns, foe);
    }

    [Fact]
    public void CRD_031_a_halted_march_spends_the_card_is_not_rerouted_and_the_bar_offers_the_unspent_hexes()
    {
        var (s, guns, foe) = Halted();

        Assert.Empty(East(s).Hand);
        Assert.Equal(1, guns.Position.DistanceTo(foe));
        Assert.Equal(1, guns.Position.DistanceTo(Offset(Away)));
        Assert.True(s.CanMarch);
        Assert.Contains("HAS 2 FORCED MARCH HEXES LEFT: PRESS MARCH", s.BottomLine);
        // Nothing selected: the bar still says so.
        Click(s, (19, 0));
        Assert.Contains("SELECT IT AND PRESS MARCH", s.BottomLine);
    }

    [Fact]
    public void CRD_031_the_further_order_needs_no_card_and_is_offered_again_after_another_halt()
    {
        var (s, guns, _) = Halted();
        var cp = East(s).Cp;
        var up = Assert.Single(CardTargets.ForcedMarch(s.State, "east"));
        var second = Ambush(s, up.Orders.Where(o => o.Command.Path.Count == 2).Select(o => o.Command.Path[1]), 1);

        s.March();
        Assert.True(s.Marching);
        Assert.Equal(CardTargets.ForcedMarch(s.State, "east").Single().Orders.Select(o => o.Command.Path.Last())
            .Where(h => h != guns.Position).Distinct().Select(h => h.ToOffset()).OrderBy(h => h), s.TargetHexes.OrderBy(h => h));
        Click(s, second.ToOffset());

        Assert.Equal(cp, East(s).Cp);
        Assert.Equal(1, guns.Position.DistanceTo(second));
        Assert.Contains("HAS 1 FORCED MARCH HEX LEFT", s.BottomLine);

        s.March();
        var last = s.TargetHexes.First(h => Offset(h) != second);
        Click(s, last);

        Assert.Equal(Offset(last), guns.Position);
        Assert.False(s.CanMarch);
        Assert.DoesNotContain("FORCED MARCH H", s.BottomLine);
    }

    [Fact]
    public void CRD_031_the_further_order_can_be_cancelled()
    {
        var (s, guns, _) = Halted();
        var at = guns.Position;
        s.March();
        s.CancelTargeting();
        Assert.False(s.Marching);
        // SCR-007: the march targets go; only the selected Brigade's attacks on the enemy now seen are marked.
        Assert.Equal(Reach.Of(s.State, "east", guns.Id).Attacks.Select(a => a.Hex.ToOffset()), s.TargetHexes);
        Assert.Equal(at, guns.Position);
        Assert.True(s.CanMarch);
    }

    [Fact]
    public void CRD_031_no_further_order_once_the_brigade_has_fought_or_the_turn_has_ended()
    {
        var (fought, guns, _) = Halted();
        guns.FoughtTurn = fought.State.TurnNumber;
        Assert.False(fought.CanMarch);
        Assert.DoesNotContain("FORCED MARCH H", fought.BottomLine);

        // Round to east again, with the Brigade selected, so that only the turn's end can have removed the order.
        var (ended, marched, _) = Halted();
        for (var side = 0; side < 2; side++)
        {
            while (ended.MustDiscard) Assert.True(ended.Discard(ended.Hand[0].Id));
            Assert.True(ended.EndTurn());
        }
        Click(ended, marched.Position.ToOffset());
        Assert.Equal(marched.Position.ToOffset(), ended.SelectedHex);
        Assert.False(ended.CanMarch);
        Assert.DoesNotContain("FORCED MARCH H", ended.BottomLine);
    }

    [Fact]
    public void DEM_008_a_demo_brigade_that_has_used_its_movement_limit_is_still_offered_forced_march()
    {
        var s = Holding("forcedMarch");
        var b = At(s, (4, 6));
        var path = new[] { (5, 5), (6, 5), (7, 4), (8, 4), (9, 3), (10, 4) };
        Assert.True(s.Send(new MoveBrigadeCommand("east", b.Id, path.Select(Offset))));
        Assert.False(s.State.ApplyCommand(new MoveBrigadeCommand("east", b.Id, new[] { Offset((11, 4)) })).Accepted);
        var from = b.Position;

        s.ClickCard("forcedMarch");
        Assert.Contains(from.ToOffset(), s.TargetHexes);
        Click(s, from.ToOffset());
        var to = s.TargetHexes.First(h => Offset(h).DistanceTo(from) == 3);
        Click(s, to);

        Assert.Equal(Offset(to), b.Position);
    }

    [Fact]
    public void SCR_006_over_the_limit_a_click_discards_the_card_and_does_not_play_it()
    {
        var s = Holding(Enumerable.Repeat("gainSp", 12).ToArray());
        Assert.True(s.MustDiscard);

        s.ClickCard("gainSp");

        Assert.Equal(11, East(s).Hand.Count);
        Assert.Null(s.CardAction);
        Assert.Equal(10, East(s).Cp);
        Assert.Equal(100, East(s).Reserve);
    }
}
