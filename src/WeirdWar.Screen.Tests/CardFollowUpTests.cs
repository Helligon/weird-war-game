using WeirdWar.Core;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>Call In The Big Guns and Random small Brigade on the screen (SCR-006). East is to move; its hand and figures are set.</summary>
public class CardFollowUpTests
{
    private static CampaignSession Holding(int reserve, params string[] hand)
    {
        var state = DemoGame.Start();
        var east = state.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.AddRange(hand);
        east.Cp = 10;
        east.Reserve = reserve;
        return new CampaignSession(state);
    }

    private static FactionState East(CampaignSession s) => s.State.Factions.Single(f => f.Id == "east");

    private static IReadOnlyList<string> Drawn(CampaignSession s) => East(s).PendingRoll!.SectionTypeIds.ToList();

    private static CampaignSession Played()
    {
        var s = Holding(100, "randomBrigade");
        s.ClickCard("randomBrigade");
        Assert.True(s.ConfirmAction());
        return s;
    }

    [Fact]
    public void SCR_006_Big_Guns_is_played_with_the_location_Sections_and_officer_picked()
    {
        var s = Holding(100, "bigGuns");
        var brigades = s.State.Brigades.Count;

        s.ClickCard("bigGuns");
        var form = s.BigGuns!;
        Assert.Equal("CALL IN THE BIG GUNS", form.Title);
        Assert.Equal("AT: HQ", form.PlaceText);
        Assert.Equal("OFFICER: GENERIC", form.OfficerText);
        Assert.False(form.Ready);
        Assert.False(s.PlayBigGuns());

        s.AddSection("field-gun");
        s.AddSection("riflemen");
        s.AddSection("medic");
        s.RemoveSection(2);
        s.AddSection("snipers");
        Assert.True(s.BigGuns!.Ready);
        Assert.Equal(new[] { "FIELD GUN", "RIFLEMEN", "SNIPERS" }, s.BigGuns.Picked);
        Assert.Equal("COST 42 OF 100 SP", s.BigGuns.CostText);
        Assert.True(s.PlayBigGuns());

        Assert.Equal(brigades + 1, s.State.Brigades.Count);
        Assert.Equal(new[] { "field-gun", "riflemen", "snipers" }, s.State.Brigades.Last().Sections.Select(x => x.TypeId));
        Assert.Empty(East(s).Hand);
        Assert.Equal(58, East(s).Reserve);
        Assert.Null(s.BigGuns);
    }

    [Fact]
    public void SCR_006_Big_Guns_accepts_only_counts_and_Sections_the_reserve_can_pay_for()
    {
        // Four of the cheapest (8) cost 32; five cost 40.
        var s = Holding(36, "bigGuns");
        s.ClickCard("bigGuns");
        Assert.Equal(new[] { 3, 4 }, s.BigGuns!.Counts);
        // 36 less two medics leaves 20, so every type still fits a Brigade of 3.
        Assert.All(s.BigGuns.Sections, x => Assert.True(x.Open, x.TypeId));

        s.AddSection("field-gun");
        Assert.False(s.BigGuns!.Sections.Single(x => x.TypeId == "field-gun").Open);
        s.AddSection("field-gun");
        Assert.Single(s.BigGuns.Picked);

        s.PickCount(5);
        Assert.Equal(3, s.BigGuns.Count);
        s.PickCount(4);
        Assert.Empty(s.BigGuns.Picked);
        Assert.False(s.BigGuns.Sections.Single(x => x.TypeId == "field-gun").Open);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("map")]
    public void SCR_006_backing_out_of_Big_Guns_keeps_the_Card(string how)
    {
        var s = Holding(100, "bigGuns");
        s.ClickCard("bigGuns");
        s.AddSection("riflemen");

        if (how == "cancel") s.CancelTargeting();
        else
        {
            s.PointerDown(5, 100);
            s.PointerUp(5, 100);
        }

        Assert.Null(s.BigGuns);
        Assert.Equal("bigGuns", Assert.Single(s.Hand).Id);
        s.ClickCard("bigGuns");
        Assert.Empty(s.BigGuns!.Picked);
    }

    [Fact]
    public void SCR_012_Big_Guns_the_reserve_cannot_pay_says_why()
    {
        var s = Holding(10, "bigGuns");
        s.ClickCard("bigGuns");
        Assert.Null(s.BigGuns);
        Assert.StartsWith("The Sections cost", s.BottomLine);
    }

    [Fact]
    public void SCR_006_a_random_Brigade_draw_shows_is_rerolled_with_holds_and_is_confirmed()
    {
        var s = Played();
        var form = s.Form!;
        Assert.Equal("DRAWN BRIGADE", form.Title);
        Assert.Equal(Drawn(s).Count, form.Rows.Count);
        Assert.Equal("COST " + form.Rows.Sum(r => r.SpCost) + " SP", form.CostText);
        Assert.Equal("AT: HQ", form.PlaceText);
        Assert.Equal("RE-ROLL: " + s.State.BrigadeRules!.RerollCp(0) + " CP", form.RerollText);

        var held = Drawn(s)[1];
        s.ToggleHold(1);
        Assert.True(s.Reroll());
        Assert.Equal(held, Drawn(s)[1]);
        Assert.Equal(new RerollBrigadeCommand("east", new[] { 1 }), s.State.Log.Entries.Last().Command);

        var brigades = s.State.Brigades.Count;
        var hq = s.State.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Hq);
        Assert.True(s.Confirm());
        Assert.Equal(new ConfirmBrigadeCommand("east", "generic", hq.Id), s.State.Log.Entries.Last().Command);
        Assert.Equal(brigades + 1, s.State.Brigades.Count);
        Assert.Empty(East(s).Hand);
        Assert.Null(s.Form);
    }

    [Theory]
    [InlineData("card", false)]
    [InlineData("button", false)]
    [InlineData("card", true)]
    [InlineData("button", true)]
    public void SCR_006_an_unconfirmed_draw_keeps_the_Card_and_can_be_reopened(string how, bool later)
    {
        var s = Played();
        var drawn = Drawn(s);
        s.CloseForm();
        if (later)
            for (var i = 0; i < 2; i++)
            {
                while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "randomBrigade").Id));
                Assert.True(s.EndTurn());
            }
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "randomBrigade").Id));

        Assert.Contains(s.Hand, c => c.Id == "randomBrigade");
        Assert.Null(s.Form);
        Assert.Equal("FORMING", s.FormButton);
        if (how == "card") s.ClickCard("randomBrigade");
        else s.OpenForm();
        Assert.Equal(drawn, Drawn(s));
        Assert.Equal(drawn.Count, s.Form!.Rows.Count);
        Assert.True(s.Confirm());
        Assert.DoesNotContain(s.Hand, c => c.Id == "randomBrigade");
    }

    [Fact]
    public void SCR_006_a_draw_is_confirmed_at_the_HQ_or_FOB_picked()
    {
        var s = Holding(100, "newFob", "randomBrigade");
        Assert.True(s.Send(CardTargets.Of(s.State, "east", "newFob").Targets[0].Command));
        s.ClickCard("randomBrigade");
        Assert.True(s.ConfirmAction());
        var hq = s.State.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Hq);
        var first = s.Form!.PlaceText;
        Assert.EndsWith("OF 2)", first);

        s.NextPlace();
        Assert.NotEqual(first, s.Form!.PlaceText);
        var expected = CardTargets.PendingRoll(s.State, "east")!.Locations
            .Single(id => (id == hq.Id) == s.Form.PlaceText.StartsWith("AT: HQ"));
        Assert.True(s.Confirm());

        Assert.Equal(expected, ((ConfirmBrigadeCommand)s.State.Log.Entries.Last().Command).LocationId);
    }

    [Fact]
    public void SCR_012_a_draw_the_reserve_cannot_pay_says_why_and_stays()
    {
        var s = Holding(0, "randomBrigade");
        s.ClickCard("randomBrigade");
        s.ConfirmAction();

        Assert.False(s.Confirm());

        Assert.StartsWith("The Sections cost", s.BottomLine);
        Assert.NotNull(s.Form);
    }

    [Theory]
    [InlineData("big-guns", "bigGuns", 3)]
    [InlineData("random-brigade", "randomBrigade", 7)]
    public void SCR_006_the_situations_hold_the_Card_ready_to_play(string name, string card, int index)
    {
        var s = new CampaignSession(Situations.Build(name));
        Assert.False(s.MustDiscard);
        Assert.Equal(card, s.Hand[index].Id);
        Assert.Null(CardTargets.Refusal(s.State, s.State.ActiveFaction!, card));
    }

    [Fact]
    public void SCR_006_Big_Guns_forms_the_Brigade_at_the_location_and_with_the_officer_picked()
    {
        var parameters = ParameterTable.LoadShippedDemo();
        var map = MapImporter.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-map.json")), parameters);
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["east"] = new[] { "iron-anna" } });
        var scenario = Scenario.Parse("{\"version\":1,\"brigades\":["
            + "{\"faction\":\"east\",\"at\":[4,6],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]},"
            + "{\"faction\":\"west\",\"at\":[15,5],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}]}");
        var state = scenario.Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), parameters, officers, CardTable.LoadShipped());
        var east = state.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.AddRange(new[] { "newFob", "bigGuns" });
        east.Cp = 10;
        east.Reserve = 100;
        var s = new CampaignSession(state);
        Assert.True(s.Send(CardTargets.Of(state, "east", "newFob").Targets[0].Command));
        var fob = state.Locations.Single(l => l.Owner == "east" && l.Type == LocationType.Fob);

        s.ClickCard("bigGuns");
        for (var i = 0; i < 2 && !s.BigGuns!.PlaceText.StartsWith("AT: FOB"); i++) s.NextPlace();
        Assert.StartsWith("AT: FOB", s.BigGuns!.PlaceText);
        s.NextOfficer();
        Assert.Equal("OFFICER: IRON ANNA", s.BigGuns.OfficerText);
        for (var i = 0; i < 3; i++) s.AddSection("riflemen");
        Assert.True(s.PlayBigGuns());

        var made = state.Brigades.Last();
        Assert.Equal("iron-anna", made.OfficerId);
        Assert.True(made.Position.DistanceTo(fob.Position) <= 1);
    }

    [Fact]
    public void SCR_006_picking_the_count_already_picked_keeps_the_Sections()
    {
        var s = Holding(100, "bigGuns");
        s.ClickCard("bigGuns");
        s.AddSection("riflemen");

        s.PickCount(s.BigGuns!.Count);

        Assert.Single(s.BigGuns!.Picked);
    }
}
