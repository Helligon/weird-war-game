using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class TurnEndTests
{
    private static CampaignSession Start() => new CampaignSession(DemoGame.Start());

    private static FactionView View(CampaignSession s, string? faction = null) =>
        s.State.FogOfWar!.ViewFor(s.State, faction ?? s.State.ActiveFaction!);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static void DiscardDown(CampaignSession s)
    {
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
    }

    /// <summary>Ends turns until the side to move holds more than the limit.</summary>
    private static CampaignSession OverTheLimit()
    {
        var s = Start();
        for (var i = 0; i < 30 && !s.MustDiscard; i++) Assert.True(s.EndTurn());
        Assert.True(s.MustDiscard);
        return s;
    }

    [Theory]
    [InlineData("start")]
    [InlineData("second-turn")]
    [InlineData("contact")]
    [InlineData("spotted")]
    [InlineData("brigade-lost")]
    [InlineData("few-turns")]
    [InlineData("desertion")]
    public void DEM_008_every_screenshot_situation_builds_within_the_move_limit(string name)
    {
        Assert.NotNull(Situations.Build(name).ActiveFaction);
    }

    [Fact]
    public void DEM_008_SCR_012_SCR_015_a_brigade_at_its_move_limit_is_offered_nowhere_until_its_next_turn()
    {
        var s = Start();
        var own = View(s).OwnBrigades.Single(b => b.Number == 1);
        var hex = own.Position;
        Click(s, hex.ToOffset());
        var longest = Reach.Of(s.State, "east", own.Id).Moves.OrderByDescending(m => m.Path.Count).First();
        Assert.Equal(6, longest.Path.Count);

        Click(s, longest.Hex.ToOffset());

        Assert.Empty(s.MoveHexes);
        Assert.Equal("1ST INFANTRY CANNOT MOVE NOW. CLICK ANOTHER BRIGADE", s.BottomLine);
        // One hex more is refused in plain words, with no rule id.
        var back = longest.Path[^2];
        Assert.False(s.Send(new MoveBrigadeCommand("east", own.Id, new[] { back })));
        Assert.Contains("may move 6 hexes a turn", s.BottomLine);
        Assert.DoesNotContain("DEM-008", s.BottomLine);

        s.EndTurn();
        s.EndTurn();
        Click(s, longest.Hex.ToOffset());
        Assert.NotEmpty(s.MoveHexes);
    }

    [Fact]
    public void SCR_006_end_turn_shows_the_other_sides_turn()
    {
        var s = Start();

        Assert.True(s.EndTurn());

        Assert.Equal("west", s.State.ActiveFaction);
        Assert.Equal("WEST'S TURN", TopBarText.For(View(s)).Turn);
    }

    [Fact]
    public void SCR_006_over_the_limit_a_card_is_discarded_and_the_game_carries_on()
    {
        var s = OverTheLimit();
        var held = s.Hand.Count;

        Assert.False(s.EndTurn());
        Assert.Contains("discard down to", s.BottomLine);
        Assert.DoesNotContain("CRD-", s.BottomLine);

        Assert.True(s.Discard(s.Hand[0].Id));

        Assert.Equal(held - 1, s.Hand.Count);
        Assert.False(s.MustDiscard);
        Assert.True(s.EndTurn());
    }

    [Fact]
    public void SCR_006_SCR_012_over_the_limit_the_bottom_bar_says_to_discard_and_no_move_is_offered()
    {
        var s = OverTheLimit();

        Click(s, View(s).OwnBrigades[0].Position.ToOffset());

        Assert.NotNull(s.Panel);
        Assert.Empty(s.MoveHexes);
        Assert.Equal("TOO MANY CARDS: CLICK A CARD TO DISCARD IT", s.BottomLine);
    }

    [Fact]
    public void SCR_006_a_game_of_six_turns_a_side_can_always_end_the_turn()
    {
        var s = Start();
        var discards = 0;
        for (var turn = 0; turn < 16; turn++)
        {
            foreach (var brigade in View(s).OwnBrigades)
            {
                Click(s, brigade.Position.ToOffset());
                if (s.MoveHexes.Count > 0) Click(s, s.MoveHexes[turn % s.MoveHexes.Count]);
            }
            while (s.MustDiscard)
            {
                Assert.True(s.Discard(s.Hand[^1].Id));
                discards++;
            }
            var faction = s.State.ActiveFaction;

            Assert.True(s.EndTurn(), s.BottomLine);

            Assert.NotEqual(faction, s.State.ActiveFaction);
            Assert.Empty(s.State.Battles);
        }
        Assert.True(discards > 0);
    }

    [Fact]
    public void SCR_014_after_end_turn_every_model_is_the_new_sides_and_nothing_stays_selected()
    {
        var s = Start();
        Click(s, View(s).OwnBrigades[0].Position.ToOffset());

        s.EndTurn();

        var west = View(s, "west");
        Assert.Equal("WEST'S TURN", TopBarText.For(View(s)).Turn);
        Assert.Equal(west.Hand.Select(c => c.Id), s.Hand.Select(c => c.Id));
        Assert.Equal(LogText.Lines(west, 284, HandLayout.LogTextSize), s.Log(284));
        Assert.Equal(MapModel.For(s.State).Brigades.Select(b => b.Label), s.Map().Brigades.Select(b => b.Label));
        Assert.Null(s.Panel);
        Assert.Null(s.SelectedHex);
        Assert.Empty(s.MoveHexes);
    }

    [Fact]
    public void SCR_011_the_hand_is_the_sides_own_with_names_and_costs_and_all_of_it_fits()
    {
        var s = OverTheLimit();

        Assert.Equal(View(s).Hand.Select(c => (c.Name, c.CpCost)), s.Hand.Select(c => (c.Name, c.CpCost)));
        for (var cards = 0; cards <= 12; cards++)
        {
            var layout = HandLayout.For(cards);
            Assert.True(layout.Step >= 18);
            Assert.True(layout.LogLines >= 6, cards + " Cards leave no log");
        }
    }

    [Fact]
    public void SCR_010_UPK_012_the_deserting_brigades_are_those_the_projection_names()
    {
        var state = Situations.Build("desertion");
        var view = state.FogOfWar!.ViewFor(state, state.ActiveFaction!);
        Assert.NotEmpty(view.Upkeep.DesertingBrigades);
        var names = view.OwnBrigades.Where(b => view.Upkeep.DesertingBrigades.Contains(b.Id))
            .Select(b => ScreenText.Label(b.Number, state.BrigadeTitles!.TitleOf(b.Sections.Select(x => x.TypeId).ToList())));

        Assert.Equal("DESERTING: " + string.Join(", ", names), TopBarText.Desertion(view, state.BrigadeTitles!));
    }

    [Fact]
    public void SCR_010_with_no_desertion_nothing_is_highlighted()
    {
        var s = Start();

        Assert.Empty(View(s).Upkeep.DesertingBrigades);
        Assert.Null(TopBarText.Desertion(View(s), s.State.BrigadeTitles!));
    }

    [Fact]
    public void SCR_012_a_long_refusal_is_broken_into_lines_the_bar_grows_to_hold()
    {
        var text = string.Join(" ", Enumerable.Repeat("WORDS", 60));

        var lines = TextWrap.Lines(text, ScreenLayout.Width - 16, ScreenLayout.PanelTextSize);

        Assert.True(lines.Count > 1);
        Assert.Equal(text, string.Join(" ", lines));
        Assert.All(lines, l => Assert.True(TextWrap.WidthOf(l, ScreenLayout.PanelTextSize) <= ScreenLayout.Width - 16));
        Assert.Equal(ScreenLayout.BarHeight, Start().BottomBarHeight);
    }

    // A command the core refuses with a reason too long for one line.
    private sealed class LongRefusal : ICommand
    {
        public string Type => "longRefusal";
        public string Issuer => "east";
        public TurnPhase? RequiredPhase => null;
        public string? Validate(GameState state) => string.Join(" ", Enumerable.Repeat("WORDS", 60));
        public void Apply(GameState state) { }
        public Dictionary<string, object?> ToJson() => new Dictionary<string, object?>();
    }

    [Fact]
    public void SCR_012_a_two_line_bottom_bar_grows_upwards_over_neither_the_log_nor_a_clickable_map()
    {
        var s = Start();
        // A point at the foot of the map, clear of a one-line bar.
        const float x = 100, y = 690;
        s.PointerDown(x, y);
        Assert.True(s.PointerUp(x, y));

        Assert.False(s.Send(new LongRefusal()));

        Assert.True(s.BottomLines.Count > 1);
        var barTop = ScreenLayout.Height - s.BottomBarHeight;
        Assert.True(barTop < y);
        s.PointerDown(x, y);
        Assert.False(s.PointerUp(x, y));
        for (var cards = 0; cards <= 9; cards++)
        {
            var layout = HandLayout.For(cards, s.BottomBarHeight);
            var logFoot = ScreenLayout.PanelY + 2 + layout.LogTop + layout.LogLines * HandLayout.LogLineHeight;
            Assert.True(logFoot <= barTop, cards + " Cards: the log reaches " + logFoot);
        }
    }

    [Fact]
    public void TRN_041_an_outlined_hex_holding_an_unseen_enemy_stops_the_move_short_with_no_battle()
    {
        var s = Start();
        for (var turn = 0; turn < 30; turn++)
        {
            DiscardDown(s);
            var faction = s.State.ActiveFaction!;
            var enemyHq = s.State.Locations.Single(l => l.Type == LocationType.Hq && l.Owner != faction).Position;
            foreach (var own in View(s).OwnBrigades)
            {
                Click(s, own.Position.ToOffset());
                var seen = s.State.FogOfWar!.VisibleHexes(s.State, faction).ToHashSet();
                var hidden = s.State.Brigades.FirstOrDefault(f =>
                    f.Faction != faction && !seen.Contains(f.Position) && s.MoveHexes.Contains(f.Position.ToOffset()));
                if (hidden != null)
                {
                    Click(s, hidden.Position.ToOffset());

                    Assert.Empty(s.State.Battles);
                    Assert.NotEqual(hidden.Position, s.State.Brigades.Single(b => b.Id == own.Id).Position);
                    Assert.True(s.EndTurn(), s.BottomLine);
                    return;
                }
                // March towards the other side's HQ.
                var best = s.MoveHexes.OrderBy(h => HexCoord.FromOffset(h.Column, h.Row).DistanceTo(enemyHq)).ToList();
                if (best.Count > 0) Click(s, best[0]);
            }
            Assert.True(s.EndTurn(), s.BottomLine);
        }
        Assert.Fail("No outlined hex ever held an unseen enemy");
    }
}
