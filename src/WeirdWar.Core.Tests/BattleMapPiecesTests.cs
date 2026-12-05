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
    private const string Tiny = "{\"min\":[-10,-10],\"max\":[10,10],\"edges\":[\"west\",\"east\"],\"terrain\":{\"open\":["
        + "[[{\"min\":[-5,0],\"max\":[-4,1],\"height\":\"low\"}],[{\"min\":[-3,0],\"max\":[-2,1],\"height\":\"low\"}]],"
        + "[[{\"min\":[3,0],\"max\":[4,1],\"height\":\"tall\"}]]]}}";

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
    [InlineData("\"min\":[-10,-10],", "")]
    [InlineData("[[{\"min\":[3,0],\"max\":[4,1],\"height\":\"tall\"}]]", "[]")]
    public void BMP_009_bad_piece_data_is_an_error(string from, string to) =>
        Assert.Throws<FormatException>(() => BattleMapPieces.Parse(Tiny.Replace(from, to)));
}
