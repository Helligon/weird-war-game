using WeirdWar.Core.Battle;

namespace WeirdWar.Core.Tests;

public class CoverSightTests
{
    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static BattleMap Map(CoverHeight height) =>
        new(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East, new CoverObject(At(-5, -10), At(5, 10), height));

    [Fact]
    public void PCH_015_tall_cover_on_the_line_is_found_and_low_cover_is_not_HIE_017()
    {
        Assert.True(CoverSight.TallCoverBetween(Map(CoverHeight.Tall), At(-30, 0), At(30, 0)));
        Assert.True(CoverSight.TallCoverBetween(Map(CoverHeight.Tall), At(30, 0), At(-30, 0)));
        Assert.False(CoverSight.TallCoverBetween(Map(CoverHeight.Low), At(-30, 0), At(30, 0)));
    }

    [Fact]
    public void PCH_015_cover_off_the_line_or_beyond_its_end_is_not_between()
    {
        var map = Map(CoverHeight.Tall);
        Assert.False(CoverSight.TallCoverBetween(map, At(-30, 40), At(30, 40)));
        Assert.False(CoverSight.TallCoverBetween(map, At(-60, 0), At(-20, 0)));
        Assert.False(CoverSight.TallCoverBetween(map, At(20, 0), At(60, 0)));
    }

    [Fact]
    public void PCH_015_a_diagonal_line_through_a_corner_is_blocked_like_a_shot()
    {
        var map = Map(CoverHeight.Tall);
        Assert.True(CoverSight.TallCoverBetween(map, At(-15, -20), At(15, 20)));
        Assert.False(CoverSight.TallCoverBetween(map, At(-15, -40), At(15, -20)));
    }

    [Fact]
    public void PCH_015_a_block_the_viewer_stands_in_or_against_does_not_hide_everything()
    {
        var map = Map(CoverHeight.Tall);
        // Inside the block and on its west face, looking east at an enemy beyond it: not hidden by that block.
        Assert.False(CoverSight.TallCoverBetween(map, At(0, 0), At(30, 0)));
        Assert.False(CoverSight.TallCoverBetween(map, At(-5, 0), At(30, 0)));
        // Counterpart: from outside the same line is hidden.
        Assert.True(CoverSight.TallCoverBetween(map, At(-6, 0), At(30, 0)));
    }

    [Fact]
    public void PCH_015_an_enemy_exactly_on_a_blocks_edge_is_shown_but_one_inside_it_is_hidden()
    {
        var map = Map(CoverHeight.Tall);
        Assert.False(CoverSight.TallCoverBetween(map, At(-30, 0), At(-5, 0)));
        Assert.True(CoverSight.TallCoverBetween(map, At(-30, 0), At(-4, 0)));
    }
}
