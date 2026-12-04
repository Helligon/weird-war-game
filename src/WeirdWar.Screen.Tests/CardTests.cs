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

    [Fact]
    public void SCR_006_a_card_aimed_at_a_hex_is_not_played_yet()
    {
        var s = Holding("recon");
        s.ClickCard("recon");
        Assert.Equal("RECON CANNOT BE PLAYED ON THE SCREEN YET", s.BottomLine);
        Assert.Single(East(s).Hand);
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
