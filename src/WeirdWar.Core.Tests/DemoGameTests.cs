using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>DM1-415: the demo's own map and fixed start (DEM-001, DEM-002, DEM-003, DEM-005), and a game won on it (DEM-004).</summary>
public class DemoGameTests
{
    private static HexCoord At(int column, int row) => HexCoord.FromOffset(column, row);
    private static IEnumerable<HexCoord> AllHexes(HexMap map)
        => from c in Enumerable.Range(0, map.Width) from r in Enumerable.Range(0, map.Height) select At(c, r);
    private static HexCoord Hq(GameState g, string faction) => g.Map!.Locations.Single(l => l.Type == LocationType.Hq && l.Faction == faction).Position;
    private static TerrainType Terrain(HexMap map, HexCoord h) => map.TerrainAt(h.ToOffset().Column, h.ToOffset().Row);

    /// <summary>The map turned half way round, which swaps the two sides.</summary>
    private static HexCoord Turned(HexMap map, HexCoord hex)
    {
        var (c, r) = hex.ToOffset();
        return At(map.Width - 1 - c, map.Height - 1 - r);
    }

    /// <summary>Hexes walked from one hex to every other it can reach.</summary>
    private static Dictionary<HexCoord, int> Walk(HexMap map, HexCoord from, bool bridges = true)
    {
        var seen = new Dictionary<HexCoord, int> { [from] = 0 };
        var queue = new Queue<HexCoord>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var h = queue.Dequeue();
            foreach (var n in h.Neighbours())
                if (map.Contains(n) && !seen.ContainsKey(n) && (Terrain(map, n) == TerrainType.Open || (bridges && map.Bridges.Contains(n))))
                {
                    seen[n] = seen[h] + 1;
                    queue.Enqueue(n);
                }
        }
        return seen;
    }

    [Fact]
    public void DEM_001_the_map_is_big_enough_with_a_river_bridge_mountains_and_Strategic_Territories()
    {
        var map = DemoGame.Start().Map!;
        Assert.True(map.Width >= 20 && map.Height >= 12); // P-DEM-02 (decided)
        var terrain = AllHexes(map).Select(h => Terrain(map, h)).ToList();
        Assert.Contains(TerrainType.River, terrain);
        Assert.Contains(TerrainType.Mountain, terrain);
        Assert.NotEmpty(map.Bridges);
        foreach (var type in new[] { LocationType.Supply, LocationType.Command, LocationType.Major })
            Assert.Contains(map.Locations, l => l.Type == type);
    }

    [Fact]
    public void DEM_001_the_river_divides_the_two_sides_and_only_bridges_cross_it()
    {
        var g = DemoGame.Start();
        var map = g.Map!;
        Assert.DoesNotContain(Hq(g, "west"), Walk(map, Hq(g, "east"), bridges: false).Keys);
        var reached = Walk(map, Hq(g, "east"));
        Assert.All(map.Locations, l => Assert.Contains(l.Position, reached.Keys));
    }

    [Fact]
    public void DEM_002_the_two_sides_are_balanced()
    {
        var g = DemoGame.Start();
        var map = g.Map!;
        foreach (var h in AllHexes(map))
        {
            Assert.Equal(Terrain(map, h), Terrain(map, Turned(map, h)));
            Assert.Equal(map.Bridges.Contains(h), map.Bridges.Contains(Turned(map, h)));
        }
        Assert.All(map.Locations, l => Assert.Contains(map.Locations, o => o.Type == l.Type && o.Position == Turned(map, l.Position)));
        string[] Side(string f, bool turned) => g.Brigades.Where(b => b.Faction == f)
            .Select(b => b.Number + " " + (turned ? Turned(map, b.Position) : b.Position) + " " + string.Join(",", b.Sections.Select(s => s.TypeId)))
            .ToArray();
        Assert.Equal(Side("east", false), Side("west", true));
    }

    [Fact]
    public void DEM_002_each_side_has_several_Brigades_of_different_titles_and_3_to_5_Sections()
    {
        var g = DemoGame.Start();
        var titles = new BrigadeTitles(SectionTypeTable.LoadShipped(), ParameterTable.LoadShippedDemo());
        foreach (var f in g.Map!.Factions)
        {
            var brigades = g.Brigades.Where(b => b.Faction == f).ToList();
            Assert.All(brigades, b => Assert.InRange(b.Sections.Count, 3, 5)); // BRG-021
            Assert.Equal(
                new[] { BrigadeTitle.Infantry, BrigadeTitle.Support, BrigadeTitle.Heavy, BrigadeTitle.Combined },
                brigades.Select(b => titles.TitleOf(b)));
        }
    }

    [Fact]
    public void DEM_002_the_HQs_are_far_apart_and_the_sides_start_close_enough_to_meet_within_a_few_turns()
    {
        var g = DemoGame.Start();
        // Further than any HQ or field gun can fire (P-BOM-06 is 4, P-BOM-01 is 5).
        Assert.True(Hq(g, "east").DistanceTo(Hq(g, "west")) >= 15);
        // The nearest pair is no more than one starting move apart (about 20 hexes on P-BRG-09 SP), but not on top of each other.
        var nearest = g.Brigades.Where(b => b.Faction == "east").Min(b =>
        {
            var walk = Walk(g.Map!, b.Position);
            return g.Brigades.Where(o => o.Faction == "west").Min(o => walk[o.Position]);
        });
        Assert.InRange(nearest, 8, 20);
    }

    [Fact]
    public void DEM_003_each_side_starts_with_one_gun_Brigade_of_exactly_one_field_gun_Section()
    {
        var g = DemoGame.Start();
        foreach (var f in g.Map!.Factions)
        {
            var gunBrigade = Assert.Single(g.Brigades, b => b.Faction == f && b.Sections.Any(s => s.TypeId == "field-gun"));
            Assert.Single(gunBrigade.Sections, s => s.TypeId == "field-gun");
        }
    }

    [Fact]
    public void DEM_005_the_demo_starts_set_up_and_is_the_same_every_time()
    {
        var g = DemoGame.Start();
        Assert.False(g.InSetup);
        Assert.Equal(1, g.TurnNumber);
        Assert.Equal("east", g.ActiveFaction); // the side on the left moves first, as in the approved mockup
        Assert.All(g.Factions, f => Assert.NotEmpty(f.Hand));
        Assert.All(g.Log.Entries, e => Assert.IsAssignableFrom<ISetupCommand>(e.Command)); // DLV-013
        Assert.Equal(g.ComputeHash(), DemoGame.Start().ComputeHash());
    }

    [Fact]
    public void DEM_005_no_Brigade_starts_far_from_its_own_HQ()
    {
        var g = DemoGame.Start();
        // Within the HQ's territory (P-FOW-03, P-MAP-02), so nobody pays upkeep before moving.
        foreach (var f in g.Map!.Factions)
            Assert.All(g.Brigades.Where(b => b.Faction == f), b => Assert.InRange(b.Position.DistanceTo(Hq(g, f)), 1, 2));
    }

    [Fact]
    public void DEM_009_each_side_starts_its_first_turn_with_P_DEM_05_SP_in_reserve()
    {
        var g = DemoGame.Start();
        int Reserve(string f) => g.Factions.Single(x => x.Id == f).Reserve;
        void EndTurn()
        {
            var side = g.ActiveFaction!;
            while (g.Factions.Single(x => x.Id == side).Hand.Count > g.HandLimit)
                Assert.True(g.ApplyCommand(new DiscardCommand(side, g.Factions.Single(x => x.Id == side).Hand[0])).Accepted);
            Assert.True(g.ApplyCommand(new EndTurnCommand(side)).Accepted);
        }
        Assert.Equal(30, Reserve("east"));
        EndTurn();
        Assert.Equal(30, Reserve("west"));
        EndTurn();
        // Only the first turn: from the second, income is added as usual (RES-002).
        Assert.Equal(30 + g.IncomeRules!.Calculate(g, "east").Sp, Reserve("east"));
    }

    [Fact]
    public void DEM_009_the_games_own_values_leave_the_starting_reserve_unchanged()
    {
        var parameters = ParameterTable.LoadShipped();
        var map = DemoGame.Start().Map!;
        var g = Scenario.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-scenario.json")))
            .Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), parameters);
        var first = g.Factions.Single(f => f.Id == g.ActiveFaction);
        Assert.Equal(parameters.GetInt("P-RES-05") + g.IncomeRules!.Calculate(g, first.Id).Sp, first.Reserve);
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void DEM_003_DEM_004_a_game_on_the_demo_is_won_by_marching_guns_into_range_and_shelling_the_HQ_with_a_spotter(string side)
    {
        var g = DemoGame.Start();
        void Apply(ICommand command)
        {
            var result = g.ApplyCommand(command);
            Assert.True(result.Accepted, result.Reason);
        }
        var enemy = g.Map!.Factions.Single(f => f != side);
        // Paths are written for east; west takes the same ones turned half way round.
        HexCoord[] Path(params (int C, int R)[] hexes)
            => hexes.Select(h => side == "east" ? At(h.C, h.R) : Turned(g.Map!, At(h.C, h.R))).ToArray();
        var target = Hq(g, enemy);
        if (g.ActiveFaction != side) Apply(new EndTurnCommand(g.ActiveFaction));
        var spotter = g.Brigades.Single(b => b.Faction == side && b.Number == 1);
        var guns = g.Brigades.Single(b => b.Faction == side && b.Number == 2);

        void Discard(string faction)
        {
            var hand = g.Factions.Single(f => f.Id == faction).Hand;
            while (hand.Count > g.HandLimit) Apply(new DiscardCommand(faction, hand[0])); // CRD-020
        }
        void NextTurn()
        {
            Apply(new EndTurnCommand(side));
            Discard(enemy);
            Apply(new EndTurnCommand(enemy));
            Discard(side);
        }

        // DEM-008: 10 hexes each, so each march takes two turns.
        Apply(new MoveBrigadeCommand(side, guns.Id, Path((3, 4), (4, 4), (5, 3), (6, 3), (7, 2), (8, 3))));
        Apply(new MoveBrigadeCommand(side, spotter.Id, Path((5, 5), (6, 5), (7, 4), (8, 4), (9, 3), (10, 3))));
        NextTurn();
        Apply(new MoveBrigadeCommand(side, guns.Id, Path((9, 3), (10, 3), (11, 3), (12, 4))));
        // BOM-007: in range, but the guns cannot see the HQ themselves.
        var unseen = g.ApplyCommand(new BombardCommand(side, null, target, guns.Id));
        Assert.False(unseen.Accepted);
        Assert.Contains("BOM-007", unseen.Reason);
        Apply(new MoveBrigadeCommand(side, spotter.Id, Path((11, 3), (12, 4), (13, 4), (14, 5))));
        // Three shots, one a turn (BOM-023), so no win before turn 5 without a Card.
        for (var shot = 1; shot <= 3; shot++)
        {
            if (shot > 1) NextTurn();
            Assert.False(g.IsGameOver);
            Apply(new BombardCommand(side, null, target, guns.Id));
            if (shot < 3) Assert.False(g.ApplyCommand(new BombardCommand(side, null, target, guns.Id)).Accepted);
        }

        Assert.True(g.IsGameOver);
        Assert.True(g.TurnNumber >= 5, "Won on turn " + g.TurnNumber);
        Assert.Equal(side, g.Winner);
    }

    [Theory]
    [InlineData("{\"faction\":\"east\",\"at\":[3,5],\"sections\":[\"riflemen\"]},{\"faction\":\"west\",\"at\":[3,5],\"sections\":[\"riflemen\"]}", "is occupied")] // one hex twice
    [InlineData("{\"faction\":\"east\",\"at\":[3,5],\"sections\":[\"tanks-of-mars\"]}", "no Section type")] // unknown type
    [InlineData("{\"faction\":\"east\",\"at\":[20,5],\"sections\":[\"riflemen\"]}", "off the map")] // off the map
    [InlineData("{\"faction\":\"east\",\"at\":[-1,5],\"sections\":[\"riflemen\"]}", "off the map")] // off the map
    public void DEM_007_Scenario_Start_refuses_a_duplicate_hex_an_unknown_type_and_off_map_data(string brigades, string reason)
    {
        var map = DemoGame.Start().Map!;
        // Both sides place a good Brigade, so ending placement cannot be what fails.
        const string good = "{\"faction\":\"east\",\"at\":[3,6],\"sections\":[\"riflemen\"]},{\"faction\":\"west\",\"at\":[16,6],\"sections\":[\"riflemen\"]},";
        var error = Assert.Throws<ScenarioException>(() => Scenario.Parse("{\"version\":1,\"brigades\":[" + good + brigades + "]}")
            .Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), ParameterTable.LoadShippedDemo()));
        Assert.Contains(reason, error.Message);
    }
}
