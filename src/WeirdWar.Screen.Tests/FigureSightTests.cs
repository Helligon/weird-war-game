using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class FigureSightTests
{
    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // A 200 m square with one block of cover between x = -5 and 5, y = -10 and 10.
    private static BattleMap Map(CoverHeight height) =>
        new(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East, new CoverObject(At(-5, -10), At(5, 10), height));

    // The camera west of the block, the enemy east of it, on the same line.
    private static readonly (float, float)? Camera = (-30f, 0f);

    [Fact]
    public void PCH_015_tall_cover_between_the_camera_and_an_enemy_hides_it()
    {
        Assert.False(FigureSight.Shown(Map(CoverHeight.Tall), Camera, 30, 0, own: false));
        // Not vacuous: the same enemy off to the side of the block is shown.
        Assert.True(FigureSight.Shown(Map(CoverHeight.Tall), Camera, 30, 60, own: false));
    }

    [Fact]
    public void PCH_015_low_cover_between_them_does_not_hide_it()
    {
        Assert.True(FigureSight.Shown(Map(CoverHeight.Low), Camera, 30, 0, own: false));
    }

    [Fact]
    public void PCH_015_an_own_side_figure_behind_tall_cover_is_shown()
    {
        Assert.True(FigureSight.Shown(Map(CoverHeight.Tall), Camera, 30, 0, own: true));
    }

    [Fact]
    public void PCH_015_with_no_third_person_camera_the_tactical_view_and_overview_show_every_figure()
    {
        Assert.True(FigureSight.Shown(Map(CoverHeight.Tall), null, 30, 0, own: false));
    }

    [Fact]
    public void PCH_015_cover_behind_the_enemy_or_behind_the_camera_hides_nothing()
    {
        // The enemy stands west of the block, between it and the camera's far side: the line never reaches the block.
        Assert.True(FigureSight.Shown(Map(CoverHeight.Tall), (-60f, 0f), -30, 0, own: false));
        // The block is behind the camera.
        Assert.True(FigureSight.Shown(Map(CoverHeight.Tall), (30f, 0f), 60, 0, own: false));
    }

    [Fact]
    public void PCH_015_the_camera_moving_so_the_line_clears_shows_the_enemy_again()
    {
        var map = Map(CoverHeight.Tall);
        Assert.False(FigureSight.Shown(map, (-30f, 0f), 30, 0, own: false));
        Assert.False(FigureSight.Shown(map, (-30f, 8f), 30, 0, own: false));
        Assert.True(FigureSight.Shown(map, (-30f, 40f), 30, 0, own: false));
        Assert.False(FigureSight.Shown(map, (-30f, 0f), 30, 0, own: false));
    }

    [Fact]
    public void PCH_015_the_shipped_skirmish_hides_an_enemy_behind_tall_cover_and_not_behind_a_clear_line()
    {
        var map = SkirmishSession.Load(SkirmishSession.Start).State.Map;
        // The second Officer's camera, 8 m behind it, looks east along the tall block at x -44, y 10 to 16.
        var camera = (-66f, 14f);
        Assert.False(FigureSight.Shown(map, camera, 54, 20, own: false));
        Assert.True(FigureSight.Shown(map, camera, 54, -28, own: false));
    }

    [Fact]
    public void PCH_015_hiding_is_only_drawing_the_battle_state_hash_does_not_change()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        var before = session.State.ComputeHash();
        foreach (var f in session.Figures) FigureSight.Shown(session.State.Map, (-66f, 14f), f.X, f.Y, f.Own);
        Assert.Equal(before, session.State.ComputeHash());
    }

    [Fact]
    public void PCH_015_a_camera_against_a_tall_wall_still_sees_enemies_beyond_it()
    {
        var map = Map(CoverHeight.Tall);
        Assert.True(FigureSight.Shown(map, (-5f, 0f), 30, 0, own: false));
        Assert.False(FigureSight.Shown(map, (-6f, 0f), 30, 0, own: false));
    }

    [Fact]
    public void PCH_015_an_enemy_on_the_edge_of_tall_cover_is_shown()
    {
        var map = Map(CoverHeight.Tall);
        Assert.True(FigureSight.Shown(map, Camera, -5, 0, own: false));
        Assert.False(FigureSight.Shown(map, Camera, -4, 0, own: false));
    }
}
