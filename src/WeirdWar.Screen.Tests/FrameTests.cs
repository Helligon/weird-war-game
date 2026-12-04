using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class FrameTests
{
    [Theory]
    [InlineData(1280, 720, 1f, 1280, 720, 16)]
    [InlineData(2560, 1440, 2f, 1280, 720, 32)]
    [InlineData(1920, 1080, 1.5f, 1280, 720, 24)]
    [InlineData(2880, 1864, 2.25f, 1280, 828, 32)]  // the laptop: 16 becomes 32, not 36
    [InlineData(3440, 1440, 2f, 1720, 720, 32)]     // ultrawide: more map
    [InlineData(1792, 1008, 1.4f, 1280, 720, 16)]
    public void SCR_017_art_scales_to_fit_text_takes_a_sharp_size_and_the_layout_fills_the_window(
        int w, int h, float scale, int width, int height, int text)
    {
        var size = ScreenLayout.Fit(w, h);

        Assert.Equal(scale, size.Scale);
        Assert.Equal((width, height), (size.Width, size.Height));
        Assert.Equal(text, size.TextPixels);
        Assert.Equal((width - ScreenLayout.PanelWidth, height - 2 * ScreenLayout.PanelY), (size.PanelX, size.PanelHeight));
        Assert.Equal(size.PanelX - 4, size.MapWidth);
    }

    [Fact]
    public void SCR_017_the_far_edges_of_the_layout_are_the_edges_of_the_window()
    {
        var size = ScreenLayout.Fit(2880, 1864);

        Assert.Equal(2880, size.PixelX(size.Width));
        Assert.Equal(1864, size.PixelY(size.Height));
        Assert.Equal(225, size.PixelX(100));
    }

    [Fact]
    public void SCR_017_SCR_011_a_bigger_window_gives_a_bigger_map_view_and_a_longer_log()
    {
        var s = new CampaignSession(DemoGame.Start());

        Assert.True(s.Resize(3440, 1440));
        Assert.False(s.Resize(3440, 1440));

        Assert.Equal((1400, 668), (s.Scroll.ViewWidth, s.Scroll.ViewHeight));
        s.Resize(2880, 1864);
        Assert.Equal((960, 776), (s.Scroll.ViewWidth, s.Scroll.ViewHeight));
        Assert.True(HandLayout.For(5, ScreenLayout.BarHeight, s.Size.Height).LogLines > HandLayout.For(5).LogLines);
    }

    [Theory]
    [InlineData(2880, 1864, 1)]
    [InlineData(3440, 1440, 1)]
    [InlineData(1920, 1080, 2)]
    public void SCR_017_SCR_016_clicks_in_the_grown_map_area_pick_the_hex_drawn_there(int w, int h, int zoom)
    {
        var s = new CampaignSession(DemoGame.Start());
        s.Resize(w, h);
        s.ZoomTo(zoom);
        var (cx, cy) = HexLayout.Centre(4, 6);
        s.Scroll.CentreOn((cx, cy));
        var pointerX = (cx * zoom - s.Scroll.X) * s.Size.Scale;
        var fromTop = (ScreenLayout.PanelY + cy * zoom - s.Scroll.Y) * s.Size.Scale;

        var (x, y) = s.Size.FromPointer(pointerX, h - fromTop, h);
        Assert.NotNull(s.HoverAt(x, y));
        s.PointerDown(x, y);
        s.PointerUp(x, y);

        Assert.Equal((4, 6), s.SelectedHex);
    }

    [Fact]
    public void SCR_017_SCR_009_restart_keeps_the_window_size()
    {
        var s = new CampaignSession(DemoGame.Start());
        s.Resize(3440, 1440);

        Assert.Equal(1720, s.Restart().Size.Width);
    }

    [Fact]
    public void SCR_011_the_map_is_left_of_the_side_panel_between_the_bars()
    {
        Assert.Equal(1280, ScreenLayout.PanelX + ScreenLayout.PanelWidth);
        Assert.True(ScreenLayout.MapWidth <= ScreenLayout.PanelX);
        Assert.True(ScreenLayout.BarHeight < ScreenLayout.PanelY);
        Assert.True(ScreenLayout.PanelY + ScreenLayout.PanelHeight < ScreenLayout.Height - ScreenLayout.BarHeight);
    }

    [Theory]
    [InlineData(0, "UPKEEP 0")]
    [InlineData(12, "UPKEEP -12")]
    public void SCR_010_upkeep_is_shown_as_a_cost(int totalSp, string expected)
    {
        Assert.Equal(expected, TopBarText.UpkeepFor(totalSp));
    }

    private static FactionView View(GameState state) => state.FogOfWar!.ViewFor(state, state.ActiveFaction!);

    [Fact]
    public void SCR_010_top_bar_shows_turn_sp_upkeep_and_cp_as_the_view_reports_them()
    {
        var view = View(DemoGame.Start());

        var bar = TopBarText.For(view);

        Assert.Equal("EAST'S TURN", bar.Turn);
        Assert.Equal("SP " + view.Reserve, bar.Sp);
        Assert.Equal(TopBarText.UpkeepFor(view.Upkeep.TotalSp), bar.Upkeep);
        Assert.Equal("CP " + view.Cp, bar.Cp);
    }

    [Fact]
    public void SCR_010_top_bar_follows_the_side_whose_turn_it_is()
    {
        var state = DemoGame.Start();
        Assert.True(state.ApplyCommand(new EndTurnCommand(state.ActiveFaction)).Accepted);
        var view = View(state);

        var bar = TopBarText.For(view);

        Assert.Equal("WEST'S TURN", bar.Turn);
        Assert.Equal("SP " + view.Reserve, bar.Sp);
        Assert.Equal("CP " + view.Cp, bar.Cp);
    }
}
