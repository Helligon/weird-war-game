using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class ScrollTests
{
    private static (int, int) At(MapScroll s) => (s.X, s.Y);

    // The demo map picture is 1557x1160 in a 960x668 view, so the furthest scroll is 597, 492.
    private static MapScroll Demo() => new MapScroll(1557, 1160, 960, 668);

    [Fact]
    public void SCR_016_the_demo_map_is_bigger_than_the_map_area()
    {
        var map = DemoGame.Start().Map!;
        var (width, height) = HexLayout.MapSize(map.Width, map.Height);

        Assert.True(width > ScreenLayout.MapWidth && height > ScreenLayout.PanelHeight);
    }

    [Theory]
    [InlineData(-50, -50, 0, 0)]
    [InlineData(100, 200, 100, 200)]
    [InlineData(9000, 9000, 597, 492)]
    public void SCR_016_scrolling_stops_at_the_map_edges(int dx, int dy, int x, int y)
    {
        var scroll = Demo();

        scroll.By(dx, dy);

        Assert.Equal((x, y), At(scroll));
    }

    [Fact]
    public void SCR_016_a_map_smaller_than_the_view_does_not_scroll()
    {
        var scroll = new MapScroll(500, 300, 960, 668);

        scroll.By(40, 40);
        scroll.CentreOn((400, 200));

        Assert.Equal((0, 0), At(scroll));
    }

    [Theory]
    [InlineData(700, 600, 220, 266)]
    [InlineData(10, 10, 0, 0)]
    [InlineData(1550, 1150, 597, 492)]
    public void SCR_016_a_jump_centres_the_point_as_far_as_the_edges_allow(int px, int py, int x, int y)
    {
        var scroll = Demo();

        scroll.CentreOn((px, py));

        Assert.Equal((x, y), At(scroll));
    }

    [Fact]
    public void SCR_016_a_game_starts_at_the_side_to_move()
    {
        // East's HQ is at offset 2,6: centre 216, 602.
        Assert.Equal((0, 268), At(new CampaignSession(DemoGame.Start()).Scroll));
    }

    [Fact]
    public void SCR_016_the_view_jumps_to_the_side_the_turn_passes_to()
    {
        var s = new CampaignSession(DemoGame.Start());
        Assert.False(s.Sync());

        Assert.True(s.State.ApplyCommand(new EndTurnCommand("east")).Accepted);

        Assert.True(s.Sync());
        // West's HQ is at offset 17,5: centre 1341, 558.
        Assert.Equal((597, 224), At(s.Scroll));
        Assert.Null(s.Panel);
    }

    [Fact]
    public void SCR_016_the_view_jumps_to_the_selected_brigade()
    {
        var s = new CampaignSession(DemoGame.Start());
        s.Scroll.By(0, -9000);
        var (cx, cy) = HexLayout.Centre(4, 6);   // east's 1st Brigade
        var expected = Demo();
        expected.CentreOn((cx, cy));

        s.PointerDown(cx, ScreenLayout.PanelY + cy);
        s.PointerUp(cx, ScreenLayout.PanelY + cy);

        Assert.Equal((4, 6), s.SelectedHex);
        Assert.Equal(At(expected), At(s.Scroll));
    }

    [Fact]
    public void SCR_016_a_click_picks_through_the_scroll_offset()
    {
        var s = new CampaignSession(DemoGame.Start());
        s.Scroll.By(37, -113);
        var (cx, cy) = HexLayout.Centre(3, 7);
        float x = cx - s.Scroll.X, y = ScreenLayout.PanelY + cy - s.Scroll.Y;

        s.PointerDown(x, y);
        s.PointerUp(x, y);

        Assert.Equal((3, 7), s.SelectedHex);
    }

    // A pointer comes in window pixels counted from the bottom; the frame is letterboxed in the window.
    [Theory]
    [InlineData(1280, 720, 0, 720, 0, 0)]
    [InlineData(1280, 720, 0, 0, 0, 720)]
    [InlineData(2560, 1440, 200, 1240, 100, 100)]
    [InlineData(1280, 800, 100, 660, 100, 100)]    // 40px bars above and below
    [InlineData(1600, 720, 260, 620, 100, 100)]    // 160px bars left and right
    [InlineData(1920, 1200, 420, 860, 100, 100)]   // scale 1, bars all round
    [InlineData(2880, 1864, 360, 1452, 100, 100)]  // scale 2, bars all round
    public void SCR_017_SCR_016_a_pointer_maps_to_the_layout_with_y_turned_over(int width, int height, int px, int py, int x, int y)
    {
        var (lx, ly) = ScreenLayout.Fit(width, height).FromPointer(px, py, height);

        Assert.Equal(x, lx, 3);
        Assert.Equal(y, ly, 3);
    }

    [Theory]
    [InlineData(1920, 1200)]
    [InlineData(2880, 1864)]
    public void SCR_017_SCR_003_a_click_high_in_a_letterboxed_window_selects_the_brigade_drawn_there(int width, int height)
    {
        var s = new CampaignSession(DemoGame.Start());
        var (cx, cy) = HexLayout.Centre(2, 5);
        var box = ScreenLayout.Fit(width, height);
        var windowX = box.X + (cx - s.Scroll.X) * box.Scale;
        var fromTop = box.Y + (ScreenLayout.PanelY + cy - s.Scroll.Y) * box.Scale;

        var (x, y) = box.FromPointer(windowX, height - fromTop, height);
        s.PointerDown(x, y);
        s.PointerUp(x, y);

        Assert.Equal((2, 5), s.SelectedHex);
    }

    [Fact]
    public void SCR_016_dragging_scrolls_the_map_the_way_it_is_pulled()
    {
        var s = new CampaignSession(DemoGame.Start());

        s.PointerDown(500, 400);
        s.PointerMove(480, 420);
        s.PointerMove(450, 450);
        s.PointerUp(450, 450);

        Assert.Equal((50, 218), At(s.Scroll));
    }

    [Fact]
    public void SCR_016_a_drag_does_not_count_as_a_click()
    {
        var s = new CampaignSession(DemoGame.Start());
        var (cx, cy) = HexLayout.Centre(4, 6);
        float x = cx, y = ScreenLayout.PanelY + cy - s.Scroll.Y;

        s.PointerDown(x, y);
        s.PointerMove(x - 30, y);
        s.PointerMove(x, y);        // back where it started
        Assert.False(s.PointerUp(x, y));

        Assert.Null(s.SelectedHex);
    }

    [Fact]
    public void SCR_016_a_shaky_click_is_still_a_click_and_scrolls_nothing_by_itself()
    {
        var s = new CampaignSession(DemoGame.Start());
        var (cx, cy) = HexLayout.Centre(4, 6);
        float x = cx, y = ScreenLayout.PanelY + cy - s.Scroll.Y;
        var before = At(s.Scroll);

        s.PointerDown(x, y);
        s.PointerMove(x + 2, y + 1);
        Assert.Equal(before, At(s.Scroll));
        Assert.True(s.PointerUp(x + 2, y + 1));

        Assert.Equal((4, 6), s.SelectedHex);
    }

    [Fact]
    public void SCR_016_a_drag_that_starts_off_the_map_scrolls_nothing()
    {
        var s = new CampaignSession(DemoGame.Start());
        var before = At(s.Scroll);

        s.PointerDown(1200, 300);
        s.PointerMove(500, 100);
        s.PointerUp(500, 100);

        Assert.Equal(before, At(s.Scroll));
    }

    [Fact]
    public void SCR_016_moving_without_a_press_scrolls_nothing()
    {
        var s = new CampaignSession(DemoGame.Start());
        var before = At(s.Scroll);

        s.PointerMove(500, 100);

        Assert.Equal(before, At(s.Scroll));
    }

    [Fact]
    public void SCR_003_a_screenshot_run_can_be_told_which_hex_to_click()
    {
        Assert.Equal(new[] { (3, 7) }, LaunchOptions.Parse(new[] { "app", "-click", "3,7" }).Clicks);
        Assert.Equal(new[] { (4, 6), (6, 5) }, LaunchOptions.Parse(new[] { "app", "-click", "4,6", "-click", "6,5" }).Clicks);
        Assert.Empty(LaunchOptions.Parse(new[] { "app" }).Clicks);
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "app", "-click", "3" }));
    }

    [Theory]
    [InlineData(1, 0, 100, 268)]
    [InlineData(0, -1, 0, 168)]   // up
    [InlineData(0, 1, 0, 368)]    // down
    [InlineData(-1, 0, 0, 268)]
    public void SCR_016_the_arrow_keys_scroll(int dx, int dy, int x, int y)
    {
        var s = new CampaignSession(DemoGame.Start());

        for (var i = 0; i < 100; i++) s.Arrows(dx, dy, 1f / CampaignSession.ArrowSpeed);

        Assert.Equal((x, y), At(s.Scroll));
    }
}
