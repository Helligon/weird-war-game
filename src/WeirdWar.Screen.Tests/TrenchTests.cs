using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class TrenchTests
{
    private static List<(int, int)> Trenched(MapModel map) =>
        map.Hexes.Where(h => h.Trenches).Select(h => (h.Column, h.Row)).ToList();

    [Fact]
    public void SCR_026_a_side_that_sees_trenches_has_them_on_its_map()
    {
        var state = Situations.Build("dug-in");

        Assert.Equal("west", state.ActiveFaction);
        Assert.Equal(new[] { (15, 5) }, Trenched(MapModel.For(state)));
    }

    [Fact]
    public void SCR_026_trenches_stay_on_the_hex_once_the_Brigade_has_left()
    {
        var map = MapModel.For(Situations.Build("dug-in-left"));

        Assert.False(map.Occupied(15, 5));
        Assert.Equal(new[] { (15, 5) }, Trenched(map));
    }

    [Fact]
    public void SCR_026_a_side_that_has_never_seen_trenches_has_none_on_its_map()
    {
        var state = Situations.Build("dug-in");

        Assert.Empty(Trenched(MapModel.For(state, viewer: "east")));
    }

    [Fact]
    public void SCR_026_the_revealed_map_shows_every_trench()
    {
        var state = Situations.Build("dug-in");
        Assert.True(state.ApplyCommand(new EndTurnCommand("west")).Accepted);

        Assert.Equal(new[] { (15, 5) }, Trenched(MapModel.For(state, reveal: true)));
    }

    private static PixelImage Paint(bool trenches, bool fogged) => MapPainter.Paint(new MapModel(1, 1,
        new[] { new MapHex(0, 0, TerrainType.Open, false, fogged, trenches) },
        Array.Empty<MapFlag>(), new[] { new MapBrigade(0, 0, "east", "1ST INF", false, false) }));

    // Fogged is a remembered trench (CRD-028): it is drawn as clearly as a seen one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SCR_026_trenches_are_drawn_across_a_Brigades_legs_and_clear_of_its_label(bool fogged)
    {
        var with = Paint(true, fogged);
        var without = Paint(false, fogged);
        var (cx, cy) = HexLayout.Centre(0, 0);
        var changed = Enumerable.Range(0, with.Width * with.Height)
            .Where(i => with.Pixels[i] != without.Pixels[i])
            .Select(i => (X: i % with.Width - cx, Y: i / with.Width - cy)).ToList();

        Assert.Contains(changed, p => p.X < -26);
        Assert.Contains(changed, p => p.X > 26);
        Assert.All(changed, p => Assert.True(p.Y < MapPainter.BrigadeLabelTop));
        Assert.Contains(MapPainter.TrenchCut, with.Pixels);
        Assert.Contains(MapPainter.TrenchBags, with.Pixels);
        Assert.DoesNotContain(MapPainter.TrenchCut, without.Pixels);
    }
}
