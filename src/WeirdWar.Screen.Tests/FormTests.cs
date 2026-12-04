using WeirdWar.Core;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class FormTests
{
    private static readonly (int Column, int Row) EastHq = (2, 6);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static void Discard(CampaignSession s)
    {
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
    }

    /// <summary>Turns pass until east, to move, can pay for any three Sections.</summary>
    private static CampaignSession Saved(CampaignSession s)
    {
        for (var turn = 0; turn < 100; turn++)
        {
            Discard(s);
            if (s.State.ActiveFaction == "east" && East(s).Reserve >= 60) return s;
            Assert.True(s.EndTurn());
        }
        throw new InvalidOperationException("East never saved 60 SP");
    }

    private static CampaignSession Opened(CampaignSession? s = null)
    {
        s ??= new CampaignSession(DemoGame.Start());
        Click(s, EastHq);
        Assert.Equal("FORM", s.FormButton);
        s.OpenForm();
        return s;
    }

    private static FactionState East(CampaignSession s) => s.State.Factions.Single(f => f.Id == "east");

    private static IReadOnlyList<string> Pending(CampaignSession s) => East(s).PendingRoll!.SectionTypeIds.ToList();

    [Fact]
    public void SCR_006_picking_a_count_and_rolling_shows_the_sections_and_their_sp_costs()
    {
        var s = Opened();
        Assert.Equal(new[] { 3, 4, 5 }, s.Form!.Counts);
        Assert.Equal(3, s.Form.Count);
        Assert.False(s.Form.Rolled);
        Assert.Equal("PICK HOW MANY SECTIONS AND PRESS ROLL, OR CLOSE", s.BottomLine);

        s.PickCount(4);
        Assert.True(s.Roll());

        var form = s.Form!;
        Assert.Equal("ROLLED AT HQ", form.Title);
        Assert.Equal(4, form.Rows.Count);
        Assert.Equal(Pending(s).Select(id => s.State.SectionTypes!.Get(id).SpCost), form.Rows.Select(r => r.SpCost));
        Assert.Equal(Pending(s).Select(id => id.Replace('-', ' ').ToUpperInvariant()), form.Rows.Select(r => r.Name));
        Assert.Equal("COST " + form.Rows.Sum(r => r.SpCost) + " SP", form.CostText);
        Assert.Equal("OFFICER: GENERIC", form.OfficerText);
        Assert.Equal("CLICK A SECTION TO HOLD IT, THEN RE-ROLL, OR CONFIRM", s.BottomLine);
    }

    [Fact]
    public void SCR_006_a_reroll_changes_only_sections_not_held_and_shows_the_next_cp_cost()
    {
        var s = Opened();
        s.PickCount(5);
        s.Roll();
        var next = s.State.BrigadeRules!.RerollCp(0);
        Assert.Equal("RE-ROLL: " + next + " CP", s.Form!.RerollText);
        s.ToggleHold(0);
        s.ToggleHold(2);
        s.ToggleHold(3);
        s.ToggleHold(3);
        Assert.Equal(new[] { true, false, true, false, false }, s.Form.Rows.Select(r => r.Held));
        var before = Pending(s);
        var cp = East(s).Cp;

        Assert.True(s.Reroll());

        Assert.Equal(new RerollBrigadeCommand("east", new[] { 0, 2 }), s.State.Log.Entries.Last().Command);
        Assert.Equal(before[0], Pending(s)[0]);
        Assert.Equal(before[2], Pending(s)[2]);
        Assert.Equal(cp - next, East(s).Cp);
        Assert.Equal("RE-ROLL: " + s.State.BrigadeRules.RerollCp(1) + " CP", s.Form!.RerollText);
    }

    [Fact]
    public void BRG_024_a_free_reroll_shows_as_free_with_the_number_left()
    {
        var s = new CampaignSession(DemoGame.Start());
        for (var turn = 0; turn < 200; turn++)
        {
            while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "freeRerolls").Id));
            if (s.State.ActiveFaction == "east" && s.Hand.Any(c => c.Id == "freeRerolls")
                && s.Send(new PlayCardCommand("east", "freeRerolls", ""))) break;
            Assert.True(s.EndTurn());
        }
        var free = East(s).FreeRerolls;
        Assert.True(free > 0);
        Opened(s);
        s.Roll();
        Assert.Equal("RE-ROLL: FREE (" + free + " LEFT)", s.Form!.RerollText);
        var cp = East(s).Cp;

        Assert.True(s.Reroll());

        Assert.Equal(cp, East(s).Cp);
        Assert.Equal(free > 1 ? "RE-ROLL: FREE (" + (free - 1) + " LEFT)" : "RE-ROLL: " + s.State.BrigadeRules!.RerollCp(1) + " CP",
            s.Form!.RerollText);
    }

    [Fact]
    public void SCR_006_picking_an_officer_and_confirming_puts_the_new_brigade_on_the_map()
    {
        var parameters = ParameterTable.LoadShippedDemo();
        var map = MapImporter.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-map.json")), parameters);
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["east"] = new[] { "iron-anna" } });
        var scenario = Scenario.Parse("{\"version\":1,\"brigades\":["
            + "{\"faction\":\"east\",\"at\":[6,6],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]},"
            + "{\"faction\":\"west\",\"at\":[15,5],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}]}");
        var s = Opened(Saved(new CampaignSession(scenario.Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), parameters,
            officers, CardTable.LoadShipped()))));
        s.Roll();
        s.NextOfficer();
        Assert.Equal("OFFICER: IRON ANNA", s.Form!.OfficerText);
        var count = s.Map().Brigades.Count;

        Assert.True(s.Confirm());

        Assert.Equal(new ConfirmBrigadeCommand("east", "iron-anna"), s.State.Log.Entries.Last().Command);
        Assert.Equal("iron-anna", s.State.Brigades.Last().OfficerId);
        Assert.Equal(count + 1, s.Map().Brigades.Count);
        Assert.Null(s.Form);
        Assert.Null(East(s).PendingRoll);
    }

    [Theory]
    [InlineData("close")]
    [InlineData("brigade")]
    [InlineData("nothing")]
    [InlineData("turn")]
    public void SCR_006_a_closed_or_left_roll_can_still_be_reached_and_confirmed(string how)
    {
        var s = Opened(Saved(new CampaignSession(DemoGame.Start())));
        s.Roll();
        var rolled = Pending(s);

        if (how == "close") s.CloseForm();
        else if (how == "brigade") Click(s, (4, 6));
        else if (how == "nothing") Click(s, (7, 7));
        else
        {
            for (var i = 0; i < 2; i++)
            {
                Discard(s);
                Assert.True(s.EndTurn());
            }
            Discard(s);
        }

        Assert.Null(s.Form);
        Assert.Equal("FORMING", s.FormButton);
        s.OpenForm();
        Assert.Equal(rolled, Pending(s));
        Assert.Equal(rolled.Count, s.Form!.Rows.Count);
        Assert.Equal(EastHq, s.SelectedHex);
        Assert.True(s.Confirm());
    }

    [Fact]
    public void SCR_006_the_saved_situation_can_pay_for_a_confirm()
    {
        var s = Opened(new CampaignSession(Situations.Build("saved")));
        s.Roll();

        Assert.True(s.Confirm());
    }

    [Fact]
    public void SCR_012_a_confirm_the_reserve_cannot_pay_says_why_and_keeps_the_roll()
    {
        var s = Opened();
        s.Roll();

        Assert.False(s.Confirm());

        Assert.StartsWith("The Sections cost", s.BottomLine);
        Assert.True(s.Form!.Rolled);
    }

    [Fact]
    public void SCR_012_a_refused_reroll_says_why_and_keeps_the_roll()
    {
        var s = Opened();
        s.PickCount(5);
        s.Roll();
        for (var i = 0; i < 5; i++) s.ToggleHold(i);

        Assert.False(s.Reroll());

        Assert.StartsWith("A re-roll must leave", s.BottomLine);
        Assert.True(s.Form!.Rolled);
    }

    [Fact]
    public void SCR_006_no_form_is_offered_with_nothing_or_an_own_brigade_selected()
    {
        var s = new CampaignSession(DemoGame.Start());
        Assert.Null(s.FormButton);
        s.OpenForm();
        Assert.Null(s.Form);

        Click(s, (4, 6));
        Assert.Null(s.FormButton);
    }
}
