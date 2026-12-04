using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class ZoomTests
{
    private static (int, int) At(MapScroll s) => (s.X, s.Y);

    private static MapScroll Demo() => new MapScroll(1557, 1160, 960, 668);

    private static CampaignSession Zoomed()
    {
        var s = new CampaignSession(DemoGame.Start());
        s.ZoomTo(2);
        return s;
    }

    private static void ClickHex(CampaignSession s, int column, int row)
    {
        var (cx, cy) = HexLayout.Centre(column, row);
        float x = cx * s.Scroll.Zoom - s.Scroll.X, y = ScreenLayout.PanelY + cy * s.Scroll.Zoom - s.Scroll.Y;
        s.PointerDown(x, y);
        s.PointerUp(x, y);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void SCR_016_SCR_017_the_map_has_two_whole_number_zoom_steps(int asked, int zoom)
    {
        var s = new CampaignSession(DemoGame.Start());

        s.ZoomTo(asked);

        Assert.Equal(zoom, s.Scroll.Zoom);
    }

    [Fact]
    public void SCR_016_a_zoom_step_asks_for_a_redraw_and_the_same_step_does_not()
    {
        var s = new CampaignSession(DemoGame.Start());
        var revision = s.Revision;

        s.ZoomTo(1);
        Assert.Equal(revision, s.Revision);
        s.ZoomTo(2);

        Assert.NotEqual(revision, s.Revision);
    }

    [Fact]
    public void SCR_016_zooming_keeps_the_middle_of_the_view_and_back_again()
    {
        var scroll = Demo();
        scroll.By(200, 100);    // the middle is map point 680, 434

        scroll.ZoomTo(2);
        Assert.Equal((880, 534), At(scroll));
        scroll.ZoomTo(1);

        Assert.Equal((200, 100), At(scroll));
    }

    [Fact]
    public void SCR_016_scrolling_when_zoomed_stops_at_the_zoomed_map_edges()
    {
        var scroll = Demo();
        scroll.ZoomTo(2);

        scroll.By(9000, 9000);
        Assert.Equal((2 * 1557 - 960, 2 * 1160 - 668), At(scroll));
        scroll.ZoomTo(1);

        Assert.Equal((597, 492), At(scroll));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void SCR_016_a_click_picks_the_hex_under_the_pointer_at_each_step(int zoom)
    {
        var s = new CampaignSession(DemoGame.Start());
        s.ZoomTo(zoom);
        s.Scroll.CentreOn(HexLayout.Centre(4, 6));
        s.Scroll.By(37, -53);

        ClickHex(s, 4, 6);   // east's 1st Brigade

        Assert.Equal((4, 6), s.SelectedHex);
    }

    [Fact]
    public void SCR_016_a_selection_jump_centres_the_hex_when_zoomed()
    {
        var s = Zoomed();
        s.Scroll.CentreOn(HexLayout.Centre(4, 6));
        s.Scroll.By(100, 100);

        ClickHex(s, 4, 6);

        var (cx, cy) = HexLayout.Centre(4, 6);
        Assert.Equal((2 * cx - ScreenLayout.MapWidth / 2, 2 * cy - ScreenLayout.PanelHeight / 2), At(s.Scroll));
    }

    [Fact]
    public void SCR_016_drag_and_arrow_keys_move_screen_pixels_when_zoomed()
    {
        var s = Zoomed();
        s.Scroll.CentreOn(HexLayout.Centre(8, 5));
        var (x, y) = At(s.Scroll);

        s.PointerDown(500, 400);
        s.PointerMove(450, 380);
        s.PointerUp(450, 380);
        s.Arrows(1, 0, 100f / CampaignSession.ArrowSpeed);

        Assert.Equal((x + 150, y + 20), At(s.Scroll));
    }

    [Fact]
    public void SCR_022_a_label_is_shortened_only_when_too_long_for_the_zoomed_hex()
    {
        const string name = "222222ND COMB";

        Assert.NotEqual(name, MapLabels.Fit(name));
        Assert.Equal(name, MapLabels.Fit(name, 2));
    }

    // The layout point over a hex, scrolling to it first.
    private static (float X, float Y) Over(CampaignSession s, int column, int row)
    {
        var (cx, cy) = HexLayout.Centre(column, row);
        s.Scroll.CentreOn((cx, cy));
        return (cx * s.Scroll.Zoom - s.Scroll.X, ScreenLayout.PanelY + cy * s.Scroll.Zoom - s.Scroll.Y);
    }

    [Theory]
    [InlineData("start", 1)]
    [InlineData("start", 2)]
    [InlineData("contact", 1)]
    [InlineData("spotted", 2)]
    public void SCR_022_SCR_021_hovering_any_brigade_shows_its_full_name_as_the_view_has_it(string situation, int zoom)
    {
        var s = new CampaignSession(Situations.Build(situation));
        s.ZoomTo(zoom);
        var brigades = s.Map().Brigades;
        Assert.NotEmpty(brigades);

        foreach (var brigade in brigades)
        {
            var (x, y) = Over(s, brigade.Column, brigade.Row);
            var hover = s.HoverAt(x, y);
            Assert.NotNull(hover);
            Assert.Equal(brigade.FullName, hover.Name);
            Assert.True(hover.Width >= MapLabels.WidthOf(brigade.FullName));
            Assert.InRange(hover.X, 0, ScreenLayout.MapWidth - hover.Width);
            Assert.InRange(hover.Y, ScreenLayout.PanelY, ScreenLayout.PanelY + ScreenLayout.PanelHeight - NameHover.Height);
        }
    }

    [Fact]
    public void SCR_022_hovering_spells_the_title_out()
    {
        var s = new CampaignSession(DemoGame.Start());
        var support = s.Map().Brigades.First(b => b.Name.EndsWith(" SUP"));

        var (x, y) = Over(s, support.Column, support.Row);

        Assert.Equal(support.Name.Replace(" SUP", " SUPPORT"), s.HoverAt(x, y)!.Name);
    }

    [Fact]
    public void SCR_022_the_name_goes_when_the_pointer_leaves_the_brigade_or_the_map()
    {
        var s = new CampaignSession(DemoGame.Start());
        var brigades = s.Map().Brigades;
        var empty = s.Map().Hexes.First(h => !s.Map().Occupied(h.Column, h.Row));

        var (x, y) = Over(s, empty.Column, empty.Row);

        Assert.Null(s.HoverAt(x, y));
        Over(s, brigades[0].Column, brigades[0].Row);
        Assert.Null(s.HoverAt(ScreenLayout.PanelX + 5, 300));
        Assert.Null(s.HoverAt(300, 5));
    }

    [Fact]
    public void SCR_016_a_screenshot_run_can_start_zoomed()
    {
        Assert.True(LaunchOptions.Parse(new[] { "app", "-zoom" }).Zoom);
        Assert.False(LaunchOptions.Parse(new[] { "app" }).Zoom);
    }
}
