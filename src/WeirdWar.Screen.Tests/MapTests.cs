using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class MapTests
{
    private static MapModel East() => MapModel.For(DemoGame.Start());

    private static MapModel West() => MapModel.For(Situations.Build("second-turn"));

    private static FactionView View(GameState state) => state.FogOfWar!.ViewFor(state, state.ActiveFaction!);

    [Theory]
    [InlineData(0, 0, 66, 74)]
    [InlineData(1, 0, 141, 118)]   // odd columns sit 44 lower (odd-q)
    [InlineData(2, 0, 216, 74)]
    [InlineData(3, 2, 291, 294)]
    public void SCR_018_hex_centres_are_where_the_mockup_has_them(int column, int row, int x, int y)
    {
        Assert.Equal((x, y), HexLayout.Centre(column, row));
    }

    [Fact]
    public void SCR_018_every_demo_hex_is_picked_from_its_own_points()
    {
        var map = East();

        Assert.True(map.Columns >= 20 && map.Rows >= 12);
        foreach (var hex in map.Hexes)
        {
            var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
            foreach (var (dx, dy) in new[] { (0, 0), (45, 0), (-45, 0), (0, 40), (0, -40), (22, 38), (-22, -38) })
                Assert.Equal((hex.Column, hex.Row), HexLayout.Pick(x + dx, y + dy, map.Columns, map.Rows));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 32)]        // outside the slanted corner of hex 0,0
    [InlineData(5000, 100)]
    [InlineData(-10, 74)]
    public void SCR_018_a_point_off_every_hex_picks_nothing(int x, int y)
    {
        Assert.Null(HexLayout.Pick(x, y, 20, 12));
    }

    [Theory]
    [InlineData(LocationType.Hq, "HQ")]
    [InlineData(LocationType.Fob, "FOB")]
    [InlineData(LocationType.Supply, "SUPPLY")]
    [InlineData(LocationType.Command, "CMD")]
    [InlineData(LocationType.Major, "MAJOR")]
    public void SCR_018_flags_have_short_names(LocationType type, string name)
    {
        Assert.Equal(name, MapModel.ShortName(type));
    }

    [Fact]
    public void SCR_001_terrain_and_bridges_are_what_the_view_reports()
    {
        var view = View(DemoGame.Start());

        var map = East();

        Assert.Equal(view.Terrain.Count, map.Hexes.Count);
        foreach (var hex in view.Terrain)
        {
            var (c, r) = hex.Position.ToOffset();
            Assert.Equal(hex.Terrain, map.At(c, r).Terrain);
        }
        Assert.Equal(view.Bridges.Select(b => b.Position.ToOffset()).OrderBy(p => p),
            map.Hexes.Where(h => h.Bridge).Select(h => (h.Column, h.Row)).OrderBy(p => p));
    }

    [Fact]
    public void SCR_015_exactly_the_hexes_the_side_cannot_see_are_fogged()
    {
        var state = DemoGame.Start();
        var visible = state.FogOfWar!.VisibleHexes(state, state.ActiveFaction!).ToHashSet();

        var map = East();

        Assert.Contains(map.Hexes, h => h.Fogged);
        Assert.Contains(map.Hexes, h => !h.Fogged);
        foreach (var hex in map.Hexes)
            Assert.Equal(!visible.Contains(HexCoord.FromOffset(hex.Column, hex.Row)), hex.Fogged);
    }

    [Fact]
    public void SCR_014_the_map_is_that_of_the_side_whose_turn_it_is()
    {
        // The HQs of the demo map: east at 2,6 and west at 17,5.
        Assert.False(East().At(2, 6).Fogged);
        Assert.True(East().At(17, 5).Fogged);
        Assert.False(West().At(17, 5).Fogged);
        Assert.True(West().At(2, 6).Fogged);
    }

    [Fact]
    public void SCR_018_there_is_one_flag_for_each_location_in_the_view_in_its_owners_name()
    {
        var view = View(DemoGame.Start());

        var map = East();

        Assert.NotEmpty(map.Flags);
        Assert.Equal(view.Locations.Select(l => (l.Id, MapModel.ShortName(l.Type), l.Owner)),
            map.Flags.Select(f => (f.Id, f.Name, f.Owner)));
    }

    [Fact]
    public void SCR_014_a_location_absent_from_the_view_gets_no_flag()
    {
        var state = DemoGame.Start();
        var known = View(state).Locations.Select(l => l.Id).ToHashSet();
        var unknown = state.Locations.Where(l => !known.Contains(l.Id)).ToList();

        var map = East();

        Assert.NotEmpty(unknown);
        foreach (var location in unknown)
            Assert.DoesNotContain(map.Flags, f => f.Id == location.Id || (f.Column, f.Row) == location.Position.ToOffset());
    }

    private static MapHex Hex(TerrainType terrain, bool bridge = false, bool fogged = false) =>
        new MapHex(0, 0, terrain, bridge, fogged);

    private static PixelImage Paint(MapHex hex, params MapFlag[] flags) =>
        MapPainter.Paint(new MapModel(1, 1, new[] { hex }, flags, Array.Empty<MapBrigade>()));

    /// <summary>A square from the middle of the one hex, wholly inside it.</summary>
    private static int[] HexPixels(MapHex hex)
    {
        var image = Paint(hex);
        var (cx, cy) = HexLayout.Centre(0, 0);
        return Enumerable.Range(-30, 60)
            .SelectMany(dy => Enumerable.Range(-30, 60).Select(dx => image.At(cx + dx, cy + dy))).ToArray();
    }

    [Fact]
    public void SCR_018_the_map_is_drawn_in_2_pixel_blocks()
    {
        var image = Paint(Hex(TerrainType.Mountain));
        var (cx, cy) = HexLayout.Centre(0, 0);

        for (var y = cy - 44; y < cy + 44; y += 2)
            for (var x = cx - 50; x < cx + 50; x += 2)
            {
                Assert.Equal(image.At(x, y), image.At(x + 1, y));
                Assert.Equal(image.At(x, y), image.At(x, y + 1));
            }
    }

    [Fact]
    public void SCR_018_hexes_are_flat_topped()
    {
        var image = Paint(Hex(TerrainType.Open));
        var (cx, cy) = HexLayout.Centre(0, 0);
        var fill = image.At(cx, cy - 20);

        // A flat edge along the top, and a point at each side.
        Assert.Equal(fill, image.At(cx - 22, cy - 42));
        Assert.Equal(fill, image.At(cx + 21, cy - 42));
        Assert.NotEqual(fill, image.At(cx - 30, cy - 42));
        Assert.NotEqual(MapPainter.Background, image.At(cx - 46, cy));
        Assert.Equal(MapPainter.Background, image.At(cx - 46, cy - 30));
    }

    [Fact]
    public void SCR_018_mountain_sea_river_and_bridge_all_look_different()
    {
        var looks = new[]
        {
            HexPixels(Hex(TerrainType.Open)), HexPixels(Hex(TerrainType.Mountain)), HexPixels(Hex(TerrainType.Sea)),
            HexPixels(Hex(TerrainType.River)), HexPixels(Hex(TerrainType.River, bridge: true)),
        };

        Assert.Equal(5, looks.Select(l => string.Join(",", l)).Distinct().Count());
        // Symbols, not just a flat fill: the snow cap and the waves.
        Assert.Contains(MapPainter.Snow, looks[1]);
        Assert.Contains(MapPainter.Wave, looks[2]);
        Assert.Contains(MapPainter.Wave, looks[3]);
        Assert.Contains(MapPainter.BridgeDeck, looks[4]);
        Assert.DoesNotContain(MapPainter.BridgeDeck, looks[3]);
    }

    [Theory]
    [InlineData(TerrainType.Open)]
    [InlineData(TerrainType.Mountain)]
    [InlineData(TerrainType.River)]
    public void SCR_015_fog_darkens_and_dithers_and_terrain_still_shows(TerrainType terrain)
    {
        var clear = HexPixels(Hex(terrain));
        var fogged = HexPixels(Hex(terrain, fogged: true));

        Assert.True(fogged.Sum(Brightness) < 0.7 * clear.Sum(Brightness));
        // Every other block is the same fog colour, as a checkerboard.
        Assert.InRange(fogged.Count(p => p == MapPainter.FogDark), fogged.Length * 45 / 100, fogged.Length * 55 / 100);
        var other = terrain == TerrainType.Open ? TerrainType.Mountain : TerrainType.Open;
        Assert.NotEqual(HexPixels(Hex(other, fogged: true)), fogged);
    }

    private static int Brightness(int rgb) => (rgb >> 16) + ((rgb >> 8) & 255) + (rgb & 255);

    [Theory]
    [InlineData("east", MapPainter.East)]
    [InlineData("west", MapPainter.West)]
    [InlineData(null, MapPainter.Gold)]
    public void SCR_018_a_flag_is_in_its_owners_colour_and_gold_when_neutral(string? owner, int colour)
    {
        Assert.Equal(colour, MapPainter.FlagColour(owner));

        var image = Paint(Hex(TerrainType.Open, fogged: true), new MapFlag("x", 0, 0, "HQ", owner));
        var (cx, cy) = HexLayout.Centre(0, 0);

        // The pennant is at full strength even on a fogged hex.
        Assert.Equal(colour, image.At(cx + 6, cy - 22));
    }
}
