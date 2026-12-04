using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class FrameTests
{
    [Theory]
    [InlineData(1280, 720, 1f, 0, 0, 1280, 720)]
    [InlineData(2560, 1440, 2f, 0, 0, 2560, 1440)]
    [InlineData(1920, 1200, 1.5f, 0, 60, 1920, 1080)]   // 16:10: bars above and below
    [InlineData(3440, 1440, 2f, 440, 0, 2560, 1440)]    // ultrawide: bars left and right
    [InlineData(640, 480, 0.5f, 0, 60, 640, 360)]
    public void SCR_017_the_layout_is_scaled_to_fit_and_letterboxed(
        int w, int h, float scale, int x, int y, int width, int height)
    {
        var box = ScreenLayout.Fit(w, h);

        Assert.Equal(scale, box.Scale);
        Assert.Equal((x, y, width, height), (box.X, box.Y, box.Width, box.Height));
    }

    [Fact]
    public void SCR_017_a_window_point_maps_back_to_the_layout()
    {
        var box = ScreenLayout.Fit(1920, 1200);

        Assert.Equal((0f, 0f), box.ToLayout(0, 60));
        Assert.Equal((640f, 360f), box.ToLayout(960, 600));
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
