using WeirdWar.Core;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class SelectionTests
{
    private static CampaignSession Start() => new CampaignSession(DemoGame.Start());

    private static ViewOwnBrigade Own(CampaignSession s, int number) =>
        s.State.FogOfWar!.ViewFor(s.State, s.State.ActiveFaction!).OwnBrigades.Single(b => b.Number == number);

    /// <summary>Where a hex's centre is on the layout, with the map scrolled.</summary>
    private static (float X, float Y) OnScreen(CampaignSession s, HexCoord hex)
    {
        var (column, row) = hex.ToOffset();
        var (x, y) = HexLayout.Centre(column, row);
        return (x - s.Scroll.X, ScreenLayout.PanelY + y - s.Scroll.Y);
    }

    private static void Click(CampaignSession s, float x, float y)
    {
        s.PointerDown(x, y);
        s.PointerUp(x, y);
    }

    private static GameState ShellFromContact()
    {
        var start = Situations.Build("contact");
        foreach (var gun in start.Brigades.Where(g => g.Faction == "east"))
            foreach (var move in Reach.Of(start, "east", gun.Id).Moves)
            {
                var state = Situations.Build("contact");
                state.ApplyCommand(new MoveBrigadeCommand("east", gun.Id, move.Path));
                var shell = state.Brigades.Where(b => b.Faction == "west")
                    .Select(b => new BombardCommand("east", null, b.Position, gun.Id))
                    .FirstOrDefault(c => c.Validate(state) == null);
                if (shell != null && state.ApplyCommand(shell).Accepted) return state;
            }
        throw new InvalidOperationException("No shot found");
    }

    private static void Select(CampaignSession s, int number)
    {
        var (x, y) = OnScreen(s, Own(s, number).Position);
        Click(s, x, y);
    }

    [Fact]
    public void SCR_003_the_panel_shows_sections_health_sp_and_supply_state()
    {
        var s = Start();
        var own = Own(s, 1);

        Select(s, 1);

        var panel = s.Panel!;
        Assert.Equal("1ST INFANTRY", panel.Title);
        Assert.Equal("SP " + own.SP + "  " + BrigadePanel.SupplyText(own.SupplyState), panel.SupplyLine);
        Assert.Equal(new[] { "RIFLEMEN", "RIFLEMEN", "RIFLEMEN", "SNIPERS" }, panel.Sections.Select(r => r.Name));
        Assert.Equal(own.Sections.Select(x => x.Health), panel.Sections.Select(r => r.Health));
        Assert.Equal(own.Sections.Select(x => s.State.SectionTypes!.Get(x.TypeId).Health), panel.Sections.Select(r => r.MaxHealth));
    }

    [Fact]
    public void SCR_003_a_damaged_section_shows_its_health_of_the_maximum()
    {
        var row = new SectionRow("HEAVY INFANTRY", 7, SectionTypeTable.LoadShipped().Get("heavy-infantry").Health);

        Assert.Equal("7/12", row.HealthText);
    }

    [Fact]
    public void SCR_003_the_panel_made_for_a_damaged_brigade_shows_the_damage()
    {
        // East's guns close up and shell a west Brigade; this is west's view of it.
        var state = ShellFromContact();
        var damaged = state.FogOfWar!.ViewFor(state, "west").OwnBrigades
            .First(b => b.Sections.Any(x => x.Health < state.SectionTypes!.Get(x.TypeId).Health));

        var panel = BrigadePanel.For(damaged, state.SectionTypes!, state.BrigadeTitles!);

        Assert.Equal(damaged.Sections.Select(x => x.Health), panel.Sections.Select(r => r.Health));
        Assert.Equal(damaged.Sections.Select(x => state.SectionTypes!.Get(x.TypeId).Health), panel.Sections.Select(r => r.MaxHealth));
        Assert.Contains(panel.Sections, r => r.Health < r.MaxHealth && r.HealthText == r.Health + "/" + r.MaxHealth);
    }

    [Theory]
    [InlineData(SupplyState.Overextended, "OVEREXTENDED")]
    [InlineData(SupplyState.Supplied, "SUPPLIED")]
    [InlineData(SupplyState.WellSupplied, "WELL SUPPLIED")]
    public void SCR_003_SUP_004_every_supply_state_has_its_words(SupplyState state, string text)
    {
        Assert.Equal(text, BrigadePanel.SupplyText(state));
    }

    [Fact]
    public void SCR_003_multi_word_section_types_are_named_in_words()
    {
        var s = Start();

        Select(s, 2);

        Assert.Equal(new[] { "FIELD GUN", "MEDIC", "SAPPERS" }, s.Panel!.Sections.Select(r => r.Name));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]   // P-BRG-01 max plus P-BRG-06
    public void SCR_003_every_section_row_fits_above_the_action_buttons(int count)
    {
        var rows = PanelLayout.For(count);

        var bottom = PanelLayout.FirstRowTop + rows.Step * (count - 1) + rows.BarTop + rows.BarHeight;

        Assert.True(bottom <= PanelLayout.SelectionHeight);
        Assert.True(rows.Step >= rows.BarTop + rows.BarHeight);
    }

    [Fact]
    public void SCR_003_nothing_is_selected_and_there_is_no_panel_at_the_start()
    {
        var s = Start();

        Assert.Null(s.Panel);
        Assert.Null(s.SelectedHex);
    }

    [Fact]
    public void SCR_003_clicking_empty_ground_clears_the_selection()
    {
        var s = Start();
        Select(s, 1);
        // Ground it cannot move to: an outlined hex would be a move order (SCR-006).
        var nowhere = s.Map().Hexes.First(h => h.Terrain == TerrainType.Sea);
        s.Scroll.CentreOn(HexLayout.Centre(nowhere.Column, nowhere.Row));
        var (x, y) = OnScreen(s, HexCoord.FromOffset(nowhere.Column, nowhere.Row));

        Click(s, x, y);

        Assert.Null(s.Panel);
    }

    [Theory]
    [InlineData(1200, 300)]   // side panel
    [InlineData(100, 10)]     // top bar
    [InlineData(100, 710)]    // bottom bar
    [InlineData(-20, 300)]    // letterbox
    public void SCR_016_a_click_off_the_map_leaves_the_selection_and_the_view_alone(float x, float y)
    {
        var s = Start();
        Select(s, 1);
        var scroll = (s.Scroll.X, s.Scroll.Y);

        Click(s, x, y);

        Assert.NotNull(s.Panel);
        Assert.Equal(scroll, (s.Scroll.X, s.Scroll.Y));
    }

    [Fact]
    public void SCR_003_only_an_own_brigade_can_be_selected()
    {
        var s = new CampaignSession(Situations.Build("contact"), reveal: true);
        var enemy = s.State.Brigades.First(b => b.Faction != s.State.ActiveFaction);
        s.Scroll.CentreOn(HexLayout.Centre(enemy.Position.ToOffset().Item1, enemy.Position.ToOffset().Item2));
        var (x, y) = OnScreen(s, enemy.Position);

        Click(s, x, y);

        Assert.Null(s.Panel);
    }

    [Fact]
    public void SCR_015_the_selected_brigade_has_corner_brackets_and_no_other()
    {
        var s = Start();
        var plain = MapPainter.Paint(s.Map());
        Select(s, 1);

        var bracketed = MapPainter.Paint(s.Map(), s.SelectedHex);

        var (column, row) = Own(s, 1).Position.ToOffset();
        var (cx, cy) = HexLayout.Centre(column, row);
        var changed = Enumerable.Range(0, plain.Pixels.Length).Where(i => plain.Pixels[i] != bracketed.Pixels[i])
            .Select(i => (X: i % plain.Width - cx, Y: i / plain.Width - cy)).ToList();
        Assert.All(changed, p => Assert.Equal(MapPainter.SelectionGold, bracketed.At(cx + p.X, cy + p.Y)));
        // Four corners, each with arms, and nothing in the middle of any side.
        Assert.Contains(changed, p => p.X < -20 && p.Y < -20);
        Assert.Contains(changed, p => p.X > 20 && p.Y < -20);
        Assert.Contains(changed, p => p.X < -20 && p.Y > 0);
        Assert.Contains(changed, p => p.X > 20 && p.Y > 0);
        Assert.DoesNotContain(changed, p => Math.Abs(p.X) < 10);
        Assert.All(changed, p => Assert.True(Math.Abs(p.X) <= HexLayout.Width / 2 && Math.Abs(p.Y) <= HexLayout.Height / 2));
    }

    [Fact]
    public void SCR_022_a_label_shortened_on_the_map_is_in_full_in_the_panel()
    {
        var types = SectionTypeTable.LoadShipped();
        var titles = new BrigadeTitles(types, ParameterTable.LoadShippedDemo());
        var sections = new[] { "riflemen", "medic", "field-gun" };

        var title = BrigadePanel.TitleFor(222222, titles.TitleOf(sections));

        Assert.NotEqual(ScreenText.Label(222222, BrigadeTitle.Combined), MapLabels.Fit(ScreenText.Label(222222, BrigadeTitle.Combined)));
        Assert.Equal("222222ND COMBINED", title);
    }
}
