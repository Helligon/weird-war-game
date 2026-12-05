using System;
using System.IO;
using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class BattleMapPiecesTests
{
    private static BattleMapPieces Shipped => BattleMapPieces.LoadShipped();

    private static string[] Blocks(BattleMap map) => map.Cover
        .Select(c => $"{c.Min.X.Raw},{c.Min.Y.Raw},{c.Max.X.Raw},{c.Max.Y.Raw},{c.Height}").ToArray();

    // One strip of two pieces, told apart by where their block starts, and a second strip of one.
    private const string Tiny = "{\"patterns\":{\"column-spacing\":1,\"scattered-gap\":1,\"bunched-spacing\":1,\"split-gap\":10},\"P-CMD-02\":12,\"P-DEP-01\":{\"match\":70,\"other\":10},\"P-DEP-06\":20,\"min\":[-10,-10],\"max\":[10,10],\"edges\":[\"west\",\"east\"],\"terrain\":{\"open\":["
        + "[[{\"min\":[-5,0],\"max\":[-4,1],\"height\":\"low\"}],[{\"min\":[-3,0],\"max\":[-2,1],\"height\":\"low\"}]],"
        + "[[{\"min\":[3,0],\"max\":[4,1],\"height\":\"tall\"}]]]},"
        + "\"defences\":{\"pieces\":{\"trench\":{\"cover\":[{\"min\":[6,0],\"max\":[7,1],\"height\":\"low\"}],\"areas\":[{\"min\":[7,0],\"max\":[8,1]}]}},"
        + "\"locations\":{\"hq\":[\"trench\"],\"supply\":[\"trench\"],\"command\":[\"trench\"],\"major\":[\"trench\"],\"fob\":[\"trench\"]},"
        + "\"trenched\":[\"trench\"]}}";

    private static string[] Areas(BattleMap map) => map.Defences
        .Select(d => $"{d.Min.X.Raw},{d.Min.Y.Raw},{d.Max.X.Raw},{d.Max.Y.Raw}").ToArray();

    // What a location or trenches add to the same terrain and seed.
    private static (string[] Cover, string[] Areas) Added(LocationType? location, bool trenched = false)
    {
        var plain = Shipped.Generate(TerrainType.Open, 7);
        var map = Shipped.Generate(TerrainType.Open, 7, location, trenched);
        Assert.Equal(Blocks(plain), Blocks(map).Take(plain.Cover.Count));
        return (Blocks(map).Skip(plain.Cover.Count).ToArray(), Areas(map));
    }

    [Fact]
    public void BMP_001_open_ground_and_a_bridged_river_give_matching_maps()
    {
        var campaign = MapImporter.Parse(File.ReadAllText(ParameterTable.ShippedPath("demo-map.json")), ParameterTable.LoadShipped());
        var bridge = campaign.Bridges[0];
        Assert.Equal(TerrainType.River, campaign.TerrainAt(bridge));

        for (ulong seed = 0; seed < 50; seed++)
        {
            var river = Shipped.Generate(campaign.TerrainAt(bridge), seed);
            var open = Shipped.Generate(TerrainType.Open, seed);

            // River banks: low cover on both sides of the middle line. Open ground has none there.
            Func<CoverObject, bool> westBank = c => c.Height == CoverHeight.Low && c.Min.X == Fixed.FromInt(-8);
            Func<CoverObject, bool> eastBank = c => c.Height == CoverHeight.Low && c.Max.X == Fixed.FromInt(8);
            Assert.Contains(river.Cover, c => westBank(c));
            Assert.Contains(river.Cover, c => eastBank(c));
            Assert.DoesNotContain(open.Cover, c => westBank(c) || eastBank(c));
        }
    }

    [Theory]
    [InlineData(TerrainType.Mountain)]
    [InlineData(TerrainType.Sea)]
    public void BMP_009_terrain_without_pieces_is_an_error(TerrainType terrain) =>
        Assert.Throws<ArgumentException>(() => Shipped.Generate(terrain, 1));

    [Fact]
    public void BMP_009_a_map_takes_one_hand_made_piece_from_each_strip_of_its_terrain()
    {
        var pieces = BattleMapPieces.Parse(Tiny);
        var seen = Enumerable.Range(0, 50).Select(seed => pieces.Generate(TerrainType.Open, (ulong)seed)).Select(map =>
        {
            Assert.Equal(2, map.Cover.Count);
            Assert.Equal(Fixed.FromInt(3), map.Cover[1].Min.X);
            return map.Cover[0].Min.X.Raw;
        }).Distinct().OrderBy(x => x);

        Assert.Equal(new[] { Fixed.FromInt(-5).Raw, Fixed.FromInt(-3).Raw }, seen);
    }

    [Theory]
    [InlineData(TerrainType.Open)]
    [InlineData(TerrainType.River)]
    public void BMP_009_the_same_seed_gives_the_same_map(TerrainType terrain)
    {
        for (ulong seed = 0; seed < 50; seed++)
            Assert.Equal(Blocks(Shipped.Generate(terrain, seed)), Blocks(Shipped.Generate(terrain, seed)));
        Assert.True(Enumerable.Range(0, 50).Select(s => string.Join(";", Blocks(Shipped.Generate(terrain, (ulong)s))))
            .Distinct().Count() > 1);
    }

    [Theory]
    [InlineData(TerrainType.Open)]
    [InlineData(TerrainType.River)]
    public void BMP_010_infantry_cross_any_map_in_60_to_90_seconds(TerrainType terrain)
    {
        var settings = BattleSettings.LoadShipped();
        var infantry = new[] { "riflemen", "shotgunners", "snipers", "sappers", "heavy-infantry", "medic", "officer" };
        for (ulong seed = 0; seed < 50; seed++)
        {
            var map = Shipped.Generate(terrain, seed);
            var across = (map.Max.X - map.Min.X).Raw / (double)Fixed.One.Raw;
            Assert.All(infantry, type => Assert.InRange(across * 100 / settings.WalkSpeed(type), 60, 90));
        }
    }

    [Fact]
    public void BMP_004_each_side_has_its_own_edge()
    {
        var map = Shipped.Generate(TerrainType.Open, 1);

        Assert.Equal(new[] { BattleEdge.West, BattleEdge.East }, map.SideEdges);
    }

    [Theory]
    [InlineData("\"edges\":[\"west\",\"east\"]", "\"edges\":[\"west\",\"west\"]")]
    [InlineData("\"edges\":[\"west\",\"east\"]", "\"edges\":[\"west\",\"north\"]")]
    [InlineData("\"min\":[-10,-10],", "")]
    [InlineData("\"P-DEP-06\":20,", "")]
    [InlineData("\"P-DEP-06\":20", "\"P-DEP-06\":51")]
    [InlineData("[[{\"min\":[3,0],\"max\":[4,1],\"height\":\"tall\"}]]", "[]")]
    // A block off the map, an inside-out block and area, an area off the map, inside-out bounds, bounds past the range
    // limit, a location without defences and an unknown piece name.
    [InlineData("\"min\":[-3,0],\"max\":[-2,1]", "\"min\":[-3,0],\"max\":[11,1]")]
    [InlineData("\"min\":[-3,0],\"max\":[-2,1]", "\"min\":[-3,0],\"max\":[-3,1]")]
    [InlineData("\"min\":[7,0],\"max\":[8,1]", "\"min\":[7,0],\"max\":[7,1]")]
    [InlineData("\"min\":[7,0],\"max\":[8,1]", "\"min\":[7,0],\"max\":[11,1]")]
    [InlineData("\"max\":[10,10]", "\"max\":[-10,10]")]
    [InlineData("\"max\":[10,10]", "\"max\":[20000,10]")]
    [InlineData("\"fob\":[\"trench\"]", "\"x\":[]")]
    [InlineData("\"trenched\":[\"trench\"]", "\"trenched\":[\"moat\"]")]
    public void BMP_009_bad_piece_data_is_an_error(string from, string to)
    {
        Assert.Contains(from, Tiny);
        Assert.Throws<FormatException>(() => BattleMapPieces.Parse(Tiny.Replace(from, to)));
    }

    [Fact]
    public void MUL_015_the_map_draws_do_not_share_the_battle_seeds_stream()
    {
        var pieces = BattleMapPieces.Parse(Tiny);

        Assert.Contains(Enumerable.Range(0, 50), seed =>
            pieces.Generate(TerrainType.Open, (ulong)seed).Cover[0].Min.X
            != Fixed.FromInt(new SeededRandom((ulong)seed).NextInt(2) == 0 ? -5 : -3));
    }

    [Theory]
    [InlineData(LocationType.Supply)]
    [InlineData(LocationType.Command)]
    [InlineData(LocationType.Major)]
    public void BMP_002_MAP_002_a_battle_on_an_ST_gives_cover_that_plain_ground_does_not(LocationType type) =>
        Assert.NotEmpty(Added(type).Cover);

    [Theory]
    [InlineData(LocationType.Hq)]
    [InlineData(LocationType.Fob)]
    [InlineData(LocationType.Supply)]
    [InlineData(LocationType.Command)]
    [InlineData(LocationType.Major)]
    public void BMP_008_each_locations_cover_is_on_the_defenders_side(LocationType type)
    {
        var plain = Shipped.Generate(TerrainType.Open, 7);
        var map = Shipped.Generate(TerrainType.Open, 7, type);

        // The defender is the second side, on the east edge.
        Assert.Equal(BattleEdge.East, map.SideEdges[1]);
        Assert.All(map.Cover.Skip(plain.Cover.Count), c => Assert.True(c.Min.X > Fixed.Zero));
        Assert.All(map.Defences, d => Assert.True(d.Min.X > Fixed.Zero));
    }

    [Fact]
    public void MAP_005_an_HQ_and_an_FOB_are_fortified_and_the_HQ_most()
    {
        var hq = Added(LocationType.Hq);
        var fob = Added(LocationType.Fob);

        Assert.NotEmpty(fob.Cover);
        Assert.NotEmpty(fob.Areas);
        Assert.Subset(hq.Cover.ToHashSet(), fob.Cover.ToHashSet());
        Assert.Subset(hq.Areas.ToHashSet(), fob.Areas.ToHashSet());
        foreach (var type in new[] { LocationType.Fob, LocationType.Supply, LocationType.Command, LocationType.Major })
            Assert.True(hq.Cover.Length > Added(type).Cover.Length);
    }

    [Fact]
    public void BMP_009_a_trenched_hex_uses_the_trench_line_piece()
    {
        var trench = Added(null, trenched: true);
        var fob = Added(LocationType.Fob);

        // An FOB is the trench line alone, so one built on a trenched hex does not get it twice.
        Assert.NotEmpty(trench.Areas);
        Assert.Equal(fob.Cover, trench.Cover);
        Assert.Equal(fob.Areas, trench.Areas);
        Assert.Equal(fob.Cover, Added(LocationType.Fob, trenched: true).Cover);
        Assert.Subset(Added(LocationType.Supply, trenched: true).Cover.ToHashSet(), trench.Cover.ToHashSet());
    }

    [Theory]
    [InlineData(LocationType.Hq)]
    [InlineData(LocationType.Fob)]
    [InlineData(LocationType.Supply)]
    [InlineData(LocationType.Command)]
    [InlineData(LocationType.Major)]
    public void BMP_007_the_location_itself_is_not_on_the_battlefield(LocationType type)
    {
        var map = Shipped.Generate(TerrainType.Open, 7, type);

        // The location is beyond the defender's edge: the map keeps the size BMP-010 sets, and nothing reaches that edge.
        var (min, max) = (new FixedVector2(Fixed.FromInt(-54), Fixed.FromInt(-40)),
            new FixedVector2(Fixed.FromInt(54), Fixed.FromInt(40)));
        Assert.Equal((min, max), (map.Min, map.Max));
        Assert.All(map.Cover, c => Assert.True(c.Max.X < map.Max.X));
        Assert.All(map.Defences, d => Assert.True(d.Max.X < map.Max.X));
    }
}
