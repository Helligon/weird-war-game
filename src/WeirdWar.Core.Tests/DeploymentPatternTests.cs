using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class DeploymentPatternTests
{
    // The most Sections a side may have (P-CMD-02), all in one Brigade, and its Officer.
    private const int Largest = 13;

    private static readonly BattleMapPieces Pieces = BattleMapPieces.LoadShipped();

    private static BattleMap Map(BattleEdge attacker = BattleEdge.West) =>
        Pieces.Generate(TerrainType.Open, 7, attackerEdge: attacker);

    private static bool AlongY(BattleMap map, int side) =>
        map.SideEdges[side] is BattleEdge.West or BattleEdge.East;

    // Each place as (along the side's own edge, away from it), in metres.
    private static (double Along, double Depth)[] Places(BattleMap map, int side, DeploymentPattern pattern,
        int count = Largest, ulong seed = 3) =>
        Pieces.PatternPlaces(map, side, pattern, count, seed).Select(p =>
        {
            double x = p.X.Raw / 65536.0, y = p.Y.Raw / 65536.0;
            return AlongY(map, side) ? (y, x) : (x, y);
        }).ToArray();

    private static double Gap((double Along, double Depth) a, (double Along, double Depth) b) =>
        Math.Sqrt(Math.Pow(a.Along - b.Along, 2) + Math.Pow(a.Depth - b.Depth, 2));

    public static IEnumerable<object[]> Sides() =>
        from edge in Enum.GetValues<BattleEdge>()
        from side in new[] { 0, 1 }
        select new object[] { edge, side };

    [Theory]
    [MemberData(nameof(Sides))]
    public void DEP_002_Caught_on_the_march_is_a_column_along_the_sides_own_edge(BattleEdge edge, int side)
    {
        var places = Places(Map(edge), side, DeploymentPattern.CaughtOnTheMarch);

        // Single file, evenly strung out, so its front and rear are its two open ends.
        Assert.Single(places.Select(p => p.Depth).Distinct());
        var steps = places.Zip(places.Skip(1), (a, b) => b.Along - a.Along).ToArray();
        Assert.All(steps, step => Assert.Equal(5, step, 3));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void DEP_002_Scattered_is_random_and_isolated(BattleEdge edge, int side)
    {
        var map = Map(edge);
        for (ulong seed = 0; seed < 50; seed++)
        {
            var places = Places(map, side, DeploymentPattern.Scattered, seed: seed);

            for (var i = 0; i < places.Length; i++)
                for (var j = i + 1; j < places.Length; j++)
                    Assert.True(Gap(places[i], places[j]) >= 2.99);
            Assert.True(places.Select(p => p.Depth).Distinct().Count() > 6);
        }
        Assert.NotEqual(Places(map, side, DeploymentPattern.Scattered, seed: 1),
            Places(map, side, DeploymentPattern.Scattered, seed: 2));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void DEP_002_Bunched_is_one_tight_cluster(BattleEdge edge, int side)
    {
        var places = Places(Map(edge), side, DeploymentPattern.Bunched);

        Assert.Equal(Largest, places.Distinct().Count());
        // 13 places 3 m apart in a square of 4 by 4.
        Assert.All(places, a => Assert.All(places, b => Assert.True(Gap(a, b) <= 9 * Math.Sqrt(2) + 0.01)));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void DEP_002_Split_is_two_halves_with_a_gap_along_the_edge(BattleEdge edge, int side)
    {
        var places = Places(Map(edge), side, DeploymentPattern.Split);
        var first = places.Take(7).ToArray();
        var second = places.Skip(7).ToArray();

        Assert.Equal(Largest, places.Distinct().Count());
        Assert.Equal(30, second.Min(p => p.Along) - first.Max(p => p.Along), 3);
        Assert.All(new[] { first, second }, half => Assert.True(half.Max(p => p.Along) - half.Min(p => p.Along) <= 6.01));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void DEP_002_every_start_of_the_largest_Brigade_passes_the_zone_check(BattleEdge edge, int side)
    {
        var map = Map(edge);
        var health = SectionTypeTable.LoadShipped().Get("riflemen").Health;
        SideSetup Side(int s, IReadOnlyList<FixedVector2> places) => new(s == 0 ? "first" : "second", new[]
        {
            new BrigadeSetup(places.Skip(1).Select(at => new SectionSetup("riflemen", health, at, default)).ToArray(),
                new BattleOfficerSetup("generic", places[0], default), supply: SupplyState.Overextended),
        });

        foreach (var pattern in Enum.GetValues<DeploymentPattern>())
            for (ulong seed = 0; seed < 50; seed++)
            {
                var sides = new[] { 0, 1 }.Select(s => Side(s, s == side
                    ? Pieces.PatternPlaces(map, s, pattern, Largest, seed)
                    : map.DefaultDeployment(s, Largest))).ToArray();

                var setup = new BattleSetup(sides[0], sides[1], map);

                Assert.Equal(Largest - 1, setup.Sides[side].Brigades[0].Sections.Count);
            }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DEP_002_each_pattern_places_a_small_Brigade(int count)
    {
        var map = Map();
        var zone = map.DeploymentZone(0)!;

        foreach (var pattern in Enum.GetValues<DeploymentPattern>())
        {
            var places = Pieces.PatternPlaces(map, 0, pattern, count, 3);

            Assert.Equal(count, places.Distinct().Count());
            Assert.All(places, p => Assert.True(p.X >= zone.Min.X && p.X <= zone.Max.X
                && p.Y >= zone.Min.Y && p.Y <= zone.Max.Y));
        }
    }

    [Fact]
    public void DEP_002_the_same_seed_scatters_the_same_way() =>
        Assert.Equal(Pieces.PatternPlaces(Map(), 0, DeploymentPattern.Scattered, Largest, 11),
            BattleMapPieces.LoadShipped().PatternPlaces(Map(), 0, DeploymentPattern.Scattered, Largest, 11));

    private static string Shipped => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "battle-pieces.json"));

    private static string Changed(string from, string to)
    {
        Assert.Contains(from, Shipped);
        return Shipped.Replace(from, to);
    }

    // The largest that fits 13 places in the shipped zones, then one metre more. East and west: 80 m along the edge and 21.6 m
    // deep. North and south (DEP-007): 108 m along the edge and 16 m deep, so a cluster is shallower.
    [Theory]
    [InlineData("\"column-spacing\": 5", "\"column-spacing\": 6", "\"column-spacing\": 7")]
    [InlineData("\"scattered-gap\": 3", "\"scattered-gap\": 6", "\"scattered-gap\": 7")]
    [InlineData("\"bunched-spacing\": 3", "\"bunched-spacing\": 5", "\"bunched-spacing\": 6")]
    [InlineData("\"split-gap\": 30", "\"split-gap\": 68", "\"split-gap\": 69")]
    public void DEP_002_a_pattern_too_large_for_the_zone_is_an_error_at_load(string from, string fits, string over)
    {
        var pieces = BattleMapPieces.Parse(Changed(from, fits));
        foreach (var edge in Enum.GetValues<BattleEdge>())
        {
            var map = pieces.Generate(TerrainType.Open, 7, attackerEdge: edge);
            var zone = map.DeploymentZone(0)!;
            foreach (var pattern in Enum.GetValues<DeploymentPattern>())
                for (var count = 1; count <= Largest; count++)
                    Assert.All(pieces.PatternPlaces(map, 0, pattern, count, 3), p => Assert.True(p.X >= zone.Min.X
                        && p.X <= zone.Max.X && p.Y >= zone.Min.Y && p.Y <= zone.Max.Y));
        }

        Assert.Throws<FormatException>(() => BattleMapPieces.Parse(Changed(from, over)));
    }

    [Theory]
    [InlineData("\"column-spacing\": 5, ", "")]
    [InlineData("\"scattered-gap\": 3, ", "")]
    [InlineData("\"bunched-spacing\": 3, ", "")]
    [InlineData(", \"split-gap\": 30", "")]
    [InlineData("\"split-gap\": 30", "\"split-gap\": 0")]
    [InlineData("\"P-CMD-02\": 12,", "")]
    [InlineData("\"P-DEP-01\": { \"match\": 70, \"other\": 10 },", "")]
    [InlineData("\"match\": 70, ", "")]
    [InlineData("\"match\": 70", "\"match\": 71")]
    public void DLV_014_a_missing_or_bad_pattern_value_is_an_error_at_load(string from, string to) =>
        Assert.Throws<FormatException>(() => BattleMapPieces.Parse(Changed(from, to)));

    [Fact]
    public void DEP_002_the_zone_is_checked_for_the_most_Sections_a_side_may_have() =>
        Assert.Contains("\"P-CMD-02\": " + (Largest - 1) + ",",
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "skirmish.json")));

    private static Dictionary<DeploymentPattern, int> Drawn(TerrainType terrain, bool trenched) =>
        Enumerable.Range(0, 4000).GroupBy(seed => Pieces.ChoosePattern(terrain, trenched, 0, (ulong)seed))
            .ToDictionary(g => g.Key, g => g.Count());

    // P-DEP-01: 70% for the match and 10% for each other, over 4000 seeds.
    private static void AssertWeighted(DeploymentPattern match, Dictionary<DeploymentPattern, int> drawn) =>
        Assert.All(Enum.GetValues<DeploymentPattern>(), pattern =>
            Assert.InRange(drawn[pattern], pattern == match ? 2650 : 320, pattern == match ? 2950 : 480));

    [Theory]
    [InlineData(TerrainType.Open, false, DeploymentPattern.Scattered)]
    [InlineData(TerrainType.River, false, DeploymentPattern.Split)]
    [InlineData(TerrainType.Open, true, DeploymentPattern.Bunched)]
    [InlineData(TerrainType.River, true, DeploymentPattern.Bunched)]
    public void BMP_003_the_pattern_matching_the_terrain_has_the_main_weight(
        TerrainType terrain, bool trenched, DeploymentPattern match) => AssertWeighted(match, Drawn(terrain, trenched));

    [Fact]
    public void DEP_003_the_weights_come_from_the_data()
    {
        var pieces = BattleMapPieces.Parse(Changed("\"match\": 70, \"other\": 10", "\"match\": 100, \"other\": 0"));

        Assert.All(Enumerable.Range(0, 100), seed =>
            Assert.Equal(DeploymentPattern.Split, pieces.ChoosePattern(TerrainType.River, false, 1, (ulong)seed)));
    }

    [Fact]
    public void DEP_003_the_same_seed_gives_the_same_pattern()
    {
        var other = BattleMapPieces.LoadShipped();

        Assert.All(Enumerable.Range(0, 100), seed => Assert.Equal(
            Pieces.ChoosePattern(TerrainType.Open, false, 0, (ulong)seed),
            other.ChoosePattern(TerrainType.Open, false, 0, (ulong)seed)));
        // Each side draws its own.
        Assert.Contains(Enumerable.Range(0, 100), seed => Pieces.ChoosePattern(TerrainType.Open, false, 0, (ulong)seed)
            != Pieces.ChoosePattern(TerrainType.Open, false, 1, (ulong)seed));
    }

    [Fact]
    public void DEP_002_a_placement_command_for_an_Overextended_Brigade_is_rejected()
    {
        var map = Map();
        var health = SectionTypeTable.LoadShipped().Get("riflemen").Health;
        SideSetup Side(int s)
        {
            var places = Pieces.PatternPlaces(map, s, DeploymentPattern.Bunched, 2, 3);
            return new SideSetup(s == 0 ? "first" : "second", new[]
            {
                new BrigadeSetup(new[] { new SectionSetup("riflemen", health, places[1], default) },
                    new BattleOfficerSetup("generic", places[0], default), supply: SupplyState.Overextended),
            });
        }
        var state = new BattleState(BattleSettings.LoadShipped(), 1, new BattleSetup(Side(0), Side(1), map),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        var before = state.ComputeHash();

        var result = state.ApplyCommand(new PlaceSectionCommand(0, map.DefaultDeployment(0, 1)[0]));

        Assert.False(result.Accepted);
        Assert.Equal("An Overextended Brigade does not choose where it deploys.", result.Reason);
        Assert.Equal(before, state.ComputeHash());
        Assert.Empty(state.Log);
    }
}
