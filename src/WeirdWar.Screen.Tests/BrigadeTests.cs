using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class BrigadeTests
{
    private static FactionView View(GameState state) => state.FogOfWar!.ViewFor(state, state.ActiveFaction!);

    private static MapBrigade At(MapModel map, int column, int row) =>
        Assert.Single(map.Brigades, b => (b.Column, b.Row) == (column, row));

    [Theory]
    [InlineData(1, "1ST INF")]
    [InlineData(2, "2ND INF")]
    [InlineData(3, "3RD INF")]
    [InlineData(4, "4TH INF")]
    [InlineData(11, "11TH INF")]
    [InlineData(12, "12TH INF")]
    [InlineData(13, "13TH INF")]
    [InlineData(21, "21ST INF")]
    [InlineData(112, "112TH INF")]
    public void SCR_020_an_own_label_is_an_ordinal(int number, string label)
    {
        Assert.Equal(label, ScreenText.Label(number, BrigadeTitle.Infantry));
    }

    [Theory]
    [InlineData(BrigadeTitle.Infantry, "INF")]
    [InlineData(BrigadeTitle.Artillery, "ART")]
    [InlineData(BrigadeTitle.Heavy, "HVY")]
    [InlineData(BrigadeTitle.Combined, "COMB")]
    [InlineData(BrigadeTitle.Support, "SUP")]
    [InlineData(BrigadeTitle.Strange, "STR")]
    public void SCR_020_every_title_has_its_short_form(BrigadeTitle title, string code)
    {
        Assert.Equal("1ST " + code, ScreenText.Label(1, title));
    }

    [Fact]
    public void SCR_020_each_own_brigade_is_on_the_map_with_its_number_and_title()
    {
        var state = DemoGame.Start();

        var map = MapModel.For(state);

        foreach (var own in View(state).OwnBrigades)
        {
            var (c, r) = own.Position.ToOffset();
            var title = state.BrigadeTitles!.TitleOf(own.Sections.Select(s => s.TypeId).ToList());
            var shown = At(map, c, r);
            Assert.Equal(ScreenText.Label(own.Number, title), shown.Label);
            Assert.Equal("east", shown.Faction);
            Assert.False(shown.EnemyMark);
            Assert.False(shown.Remembered);
        }
        Assert.Equal(View(state).OwnBrigades.Count, map.Brigades.Count);
    }

    [Fact]
    public void SCR_020_the_other_brigades_keep_their_numbers_when_one_is_lost()
    {
        var map = MapModel.For(Situations.Build("brigade-lost"));

        Assert.Equal(new[] { "1ST", "3RD", "4TH" },
            map.Brigades.Select(b => b.Label.Split(' ')[0]).OrderBy(n => n));
    }

    [Fact]
    public void SCR_021_a_spotted_enemy_shows_only_its_faction_name_and_number()
    {
        var state = Situations.Build("spotted");
        var enemy = Assert.Single(View(state).EnemyBrigades);
        Assert.False(enemy.IsEnemy);

        var shown = At(MapModel.For(state), 5, 5);

        // FOW-012: no title, no ordinal and no identified mark.
        Assert.Equal("WEST 1", shown.Name);
        Assert.Equal("WEST 1", shown.Label);
        Assert.Equal("west", shown.Faction);
        Assert.False(shown.EnemyMark);
        Assert.False(shown.Remembered);
    }

    [Fact]
    public void SCR_021_an_identified_enemy_shows_its_normal_name_marked_as_an_enemy()
    {
        var shown = At(MapModel.For(Situations.Build("contact")), 10, 4);

        Assert.Equal("3RD HVY", shown.Label);
        Assert.Equal("west", shown.Faction);
        Assert.True(shown.EnemyMark);
        Assert.False(shown.Remembered);
    }

    [Fact]
    public void SCR_021_an_enemy_at_its_last_known_hex_is_shown_there_as_remembered()
    {
        var map = MapModel.For(Situations.Build("contact"));

        var shown = At(map, 8, 2);

        Assert.True(shown.Remembered);
        Assert.True(shown.EnemyMark);
        Assert.Equal("1ST INF", shown.Label);
        Assert.True(map.At(8, 2).Fogged);
    }

    private static void Apply(GameState state, ICommand command) => Assert.Null(state.ApplyCommand(command).Reason);

    [Fact]
    public void SCR_021_FOW_020_an_enemy_with_no_known_hex_is_not_drawn()
    {
        // West's Brigade, spotted by east's HQ, walks out of sight, so east sees its last hex empty (DEC-132).
        var state = Situations.Build("spotted");
        Apply(state, new EndTurnCommand("east"));
        // West has drawn past the hand limit by this turn (CRD-020).
        Apply(state, new DiscardCommand("west", state.FogOfWar!.ViewFor(state, "west").Hand[0].Id));
        Apply(state, new MoveBrigadeCommand("west", 5,
            new[] { (5, 6), (6, 6), (7, 6), (8, 7), (9, 7) }.Select(p => HexCoord.FromOffset(p.Item1, p.Item2))));
        Apply(state, new EndTurnCommand("west"));
        var gone = Assert.Single(View(state).EnemyBrigades);
        Assert.Null(gone.Position);

        var map = MapModel.For(state);

        Assert.DoesNotContain(map.Brigades, b => b.Faction == "west");
    }

    [Fact]
    public void SCR_021_FOW_020_a_remembered_never_identified_enemy_shows_its_faction_name_and_number_only()
    {
        var state = DemoGame.Start();
        Apply(state, new PlayCardCommand("east", "recon", "15,5"));
        Apply(state, new EndTurnCommand("east"));
        Apply(state, new EndTurnCommand("west"));

        var map = MapModel.For(state);

        Assert.True(map.At(15, 5).Fogged);
        var shown = At(map, 15, 5);
        Assert.Equal("WEST 1", shown.Label);
        Assert.True(shown.Remembered);
        Assert.False(shown.EnemyMark);
    }

    [Fact]
    public void SCR_022_label_text_is_the_side_panels_size()
    {
        Assert.Equal(ScreenLayout.PanelTextSize, MapLabels.TextSize);
    }

    // Silkscreen is drawn on a grid of 8 pixels to the em: other sizes make its pixels uneven.
    [Fact]
    public void SCR_017_every_text_size_is_one_the_font_is_sharp_at()
    {
        Assert.All(new[] { ScreenLayout.PanelTextSize, MapLabels.TextSize, HandLayout.LogTextSize },
            size => Assert.Equal(0, size % 8));
    }

    [Fact]
    public void SCR_022_widths_are_those_of_silkscreen()
    {
        // Advances in the font, in thousandths: 1=625, S=750, T=625, space=500, I=375, N=875, F=625.
        Assert.Equal((625 + 750 + 625 + 500 + 375 + 875 + 625) * 16 / 1000f, MapLabels.WidthOf("1ST INF"));
    }

    [Theory]
    [InlineData("1ST COMB")]
    [InlineData("12TH HVY")]
    [InlineData("WEST 12")]
    public void SCR_022_a_label_that_fits_the_hex_is_left_alone(string label)
    {
        Assert.Equal(label, MapLabels.Fit(label));
    }

    [Theory]
    [InlineData("MESOPOTAMIA 12", " 12")]
    [InlineData("112TH COMBINED", "112TH ")]
    [InlineData("THE NORTHERN LEAGUE 3", " 3")]
    [InlineData("WWWWWWWWWWWWWWWWWWWW", ".")]
    public void SCR_022_a_long_label_is_shortened_to_the_hex_width_and_keeps_its_number(string label, string kept)
    {
        var shortened = MapLabels.Fit(label);

        Assert.NotEqual(label, shortened);
        Assert.Contains(kept, shortened);
        Assert.Contains(".", shortened);
        Assert.True(MapLabels.WidthOf(shortened) <= MapLabels.MaxWidth);
        Assert.True(MapLabels.MaxWidth < HexLayout.Width);
    }

    [Fact]
    public void SCR_022_the_model_keeps_the_full_name_beside_the_shortened_label()
    {
        var brigade = new MapBrigade(0, 0, "west", "MESOPOTAMIA 12", false, false);

        Assert.Equal("MESOPOTAMIA 12", brigade.Name);
        Assert.Equal(MapLabels.Fit(brigade.Name), brigade.Label);
    }

    [Fact]
    public void SCR_014_reveal_shows_the_whole_map_with_no_fog_and_off_returns_the_sides_view()
    {
        var state = Situations.Build("contact");
        var own = MapModel.For(state);

        var revealed = MapModel.For(state, reveal: true);

        Assert.DoesNotContain(revealed.Hexes, h => h.Fogged);
        Assert.Equal(state.Locations.Count, revealed.Flags.Count);
        Assert.Equal(state.Brigades.Count, revealed.Brigades.Count);
        Assert.All(revealed.Brigades, b => Assert.False(b.Remembered || b.EnemyMark));
        Assert.Contains(revealed.Brigades, b => (b.Faction, b.Label) == ("west", "4TH COMB"));
        var again = MapModel.For(state, reveal: false);
        Assert.Equal(own.Hexes.Select(h => h.Fogged), again.Hexes.Select(h => h.Fogged));
        Assert.Equal(own.Brigades.Select(b => (b.Column, b.Row, b.Label)), again.Brigades.Select(b => (b.Column, b.Row, b.Label)));
    }

    [Fact]
    public void SCR_014_reveal_can_be_asked_for_at_launch()
    {
        Assert.True(LaunchOptions.Parse(new[] { "app", "-reveal" }).Reveal);
        Assert.False(LaunchOptions.Parse(new[] { "app" }).Reveal);
    }

    private static PixelImage Paint(MapBrigade brigade) => MapPainter.Paint(new MapModel(1, 1,
        new[] { new MapHex(0, 0, TerrainType.Open, false, false) }, Array.Empty<MapFlag>(), new[] { brigade }));

    private static MapBrigade Brigade(string faction = "east", bool mark = false, bool remembered = false) =>
        new MapBrigade(0, 0, faction, "1ST INF", mark, remembered);

    [Fact]
    public void SCR_019_every_brigade_is_the_same_figure_in_its_factions_colour()
    {
        var east = Paint(Brigade("east"));
        var west = Paint(Brigade("west"));
        var other = Paint(new MapBrigade(0, 0, "east", "2ND ART", false, false));

        Assert.Equal(east.Pixels, other.Pixels);
        Assert.Contains(MapPainter.EastFigure, east.Pixels);
        Assert.DoesNotContain(MapPainter.WestFigure, east.Pixels);
        Assert.Equal(east.Pixels.Select(p => p == MapPainter.EastFigure), west.Pixels.Select(p => p == MapPainter.WestFigure));
    }

    [Fact]
    public void SCR_021_the_enemy_mark_is_drawn()
    {
        Assert.NotEqual(Paint(Brigade("west")).Pixels, Paint(Brigade("west", mark: true)).Pixels);
    }

    [Fact]
    public void SCR_021_a_remembered_enemy_is_faded_with_an_eye_over_it()
    {
        var clear = Paint(Brigade("west"));
        var faded = Paint(Brigade("west", remembered: true));

        Assert.DoesNotContain(MapPainter.WestFigure, faded.Pixels);
        Assert.DoesNotContain(MapPainter.EyeWhite, clear.Pixels);
        Assert.Contains(MapPainter.EyeWhite, faded.Pixels);
    }
}
