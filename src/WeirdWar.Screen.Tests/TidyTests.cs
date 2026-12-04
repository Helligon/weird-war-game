using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>CS2-459: the carried review nits.</summary>
public class TidyTests
{
    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static readonly (int Column, int Row) EastHq = (2, 6);
    private const string Waiting = "A ROLLED BRIGADE IS WAITING";

    private static CampaignSession Rolled(CampaignSession s)
    {
        Click(s, EastHq);
        s.OpenForm();
        Assert.True(s.Roll());
        s.CloseForm();
        return s;
    }

    [Fact]
    public void SCR_012_a_waiting_roll_the_reserve_cannot_pay_does_not_replace_the_hints()
    {
        var s = Rolled(new CampaignSession(DemoGame.Start()));
        Assert.StartsWith("YOUR HQ:", s.BottomLine);

        Click(s, (7, 7));

        Assert.Equal("CLICK ONE OF YOUR BRIGADES TO SELECT IT", s.BottomLine);
        Assert.Equal("FORMING", s.FormButton);
    }

    [Fact]
    public void SCR_012_a_waiting_roll_that_can_be_confirmed_is_said_only_with_nothing_selected()
    {
        var s = Rolled(new CampaignSession(Situations.Build("saved")));
        Assert.StartsWith("YOUR HQ:", s.BottomLine);

        Click(s, (7, 7));

        Assert.StartsWith(Waiting, s.BottomLine);
    }

    [Fact]
    public void SCR_006_BRG_005_a_Brigade_is_formed_at_a_FOB()
    {
        var state = DemoGame.Start();
        var east = state.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.Add("newFob");
        east.Cp = 10;
        east.Reserve = 100;
        var s = new CampaignSession(state);
        Assert.True(s.Send(CardTargets.Of(state, "east", "newFob").Targets[0].Command));
        var fob = state.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Fob);
        // A second click reaches a base under a Brigade.
        Click(s, fob.Position.ToOffset());
        if (s.Base == null) Click(s, fob.Position.ToOffset());
        Assert.Equal("FORM", s.FormButton);
        s.OpenForm();
        Assert.Equal("FORM AT FOB", s.Form!.Title);
        Assert.True(s.Roll());
        var brigades = state.Brigades.Count;

        Assert.True(s.Confirm());

        Assert.Equal(brigades + 1, state.Brigades.Count);
        Assert.True(state.Brigades.Last().Position.DistanceTo(fob.Position) <= 1);
    }

    [Fact]
    public void SCR_006_Esc_closes_the_form_and_keeps_the_roll()
    {
        var s = new CampaignSession(DemoGame.Start());
        Click(s, EastHq);
        s.OpenForm();
        Assert.True(s.Roll());

        s.Escape();

        Assert.Null(s.Form);
        Assert.Equal("FORMING", s.FormButton);
    }

    [Fact]
    public void SCR_012_after_the_win_the_arrow_keys_and_R_do_nothing()
    {
        var s = new CampaignSession(Situations.Build("won"));
        var before = (s.Scroll.X, s.Scroll.Y, s.Reveal);

        s.Arrows(1, 1, 1f);
        s.Arrows(-1, -1, 1f);
        s.Arrows(-1, 0, 1f);
        s.ToggleReveal();

        Assert.Equal(before, (s.Scroll.X, s.Scroll.Y, s.Reveal));
    }

    [Fact]
    public void SCR_007_while_a_retreat_hex_is_picked_only_the_choices_are_marked()
    {
        var s = new CampaignSession(Situations.Build("contact"));
        Click(s, (8, 6));
        Click(s, (10, 4));
        Assert.NotEmpty(s.BattleHexes);

        s.PickRetreat();
        Assert.Empty(s.BattleHexes);

        s.PickRetreat();
        Assert.NotEmpty(s.BattleHexes);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void SCR_007_SCR_011_the_reinforcement_buttons_stay_above_the_cards(int buttons)
    {
        // Under the panel's most lines: the title, five lines of text, one of them wrapped, and the gap.
        const int panelTop = 12, top = 29 + 6 * 20 + 8;

        var places = BattleLayout.Reinforcements(buttons, top);

        Assert.Equal(buttons, places.Count);
        Assert.All(places, p => Assert.True(panelTop + p.Y + BattleLayout.ButtonHeight <= HandLayout.HeadingTop, p.ToString()));
        Assert.All(places, p => Assert.True(p.X + p.Width <= BattleLayout.Width));
        Assert.Equal(buttons, places.Select(p => (p.X, p.Y)).Distinct().Count());
    }

    // The view with `count` own Brigades, numbered from 1, all of them deserting.
    private static FactionView Deserting(FactionView v, int count)
    {
        var like = v.OwnBrigades[0];
        var brigades = Enumerable.Range(1, count)
            .Select(i => new ViewOwnBrigade(i, i, 0, like.Position, like.Sections, like.SupplyState)).ToList();
        return new FactionView(v.Faction, v.Terrain, v.Locations, brigades, v.EnemyBrigades, v.Reserve, v.Cp, v.Winner, v.IsDraw,
            v.Battles, v.Trenches, new UpkeepProjection(brigades.Select(b => new BrigadeUpkeep(b.Id, 0)).ToList(), brigades.Select(b => b.Id).ToList()), v.Hand, v.Bridges, v.Events, v.Income, v.HandLimit);
    }

    [Theory]
    [InlineData(5, "DESERTING: 1ST, 2ND, 3RD, 4TH, 5TH")]
    [InlineData(12, "DESERTING: 1ST, 2ND, 3RD, 4TH, 5TH, 6TH, 7TH, 8TH, 9TH, 10TH + 2 MORE")]
    public void SCR_010_UPK_012_more_than_four_deserting_Brigades_are_still_named(int count, string expected)
    {
        var state = Situations.Build("desertion");
        var view = state.FogOfWar!.ViewFor(state, state.ActiveFaction!);

        Assert.Equal(expected, TopBarText.Desertion(Deserting(view, count), state.BrigadeTitles!));
    }
}
