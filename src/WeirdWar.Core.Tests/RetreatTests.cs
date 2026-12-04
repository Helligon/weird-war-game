using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class RetreatTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"scout\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":2,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private const int Defender = 1, Attacker = 2; // map setup: east is Brigade 1, west is 2

    // The defender stands on (5,3) and is attacked from (4,3). The three retreat hexes and the straight line beyond each:
    private static readonly HexCoord Home = At(5, 3), From = At(4, 3);
    private static readonly HexCoord South = At(6, 4), South2 = At(7, 4), South3 = At(8, 5);
    private static readonly HexCoord North = At(6, 3), North2 = At(7, 2);
    private static readonly HexCoord Below = At(5, 4), Below2 = At(5, 5);

    private static string Map(string terrain = "{}", string bridges = "[]", string extraLocations = "") =>
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":" + terrain + ",\"bridges\":" + bridges + ",\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}" + extraLocations + "]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private static GameState Game(ulong seed = 7, string terrain = "{}", string bridges = "[]")
    {
        var game = StartedGame.New(seed, MapImporter.Parse(Map(terrain, bridges)), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Get(game, Defender).Position = Home;
        Get(game, Attacker).Position = From;
        return game;
    }

    private static Brigade Get(GameState game, int id) => game.Brigades.Single(b => b.Id == id);

    private static void Place(GameState game, int id, string faction, HexCoord at)
        => ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, 90, at, new List<Section> { new Section("infantry", 10) }));

    private static string Hexes(string terrain, HexCoord hex)
    {
        var (c, r) = hex.ToOffset();
        return "{\"" + terrain + "\":[[" + c + "," + r + "]]}";
    }

    private static IReadOnlyList<HexCoord> Usable(GameState game) => Retreat.UsableHexes(game, Get(game, Defender), From);

    [Fact]
    public void TRN_017_the_candidates_are_the_three_adjacent_hexes_away_from_the_attack()
        => Assert.Equal(new[] { South, North, Below }, Usable(Game()));

    [Fact]
    public void TRN_017_there_are_three_candidates_whichever_side_the_attack_comes_from()
    {
        foreach (var from in Home.Neighbours())
        {
            var game = Game();
            Get(game, Attacker).Position = from;
            var expected = Home.Neighbours().Where(n => n.DistanceTo(from) > 1).ToList();

            Assert.Equal(3, expected.Count);
            Assert.Equal(expected, Retreat.UsableHexes(game, Get(game, Defender), from));
        }
    }

    [Theory]
    [InlineData("mountain")]
    [InlineData("sea")]
    [InlineData("river")]
    public void TRN_023_an_impassable_terrain_candidate_is_not_usable(string terrain)
        => Assert.Equal(new[] { South, Below }, Usable(Game(terrain: Hexes(terrain, North))));

    [Fact]
    public void TRN_017_a_river_candidate_with_a_bridge_is_passable()
    {
        var (c, r) = North.ToOffset();

        Assert.Contains(North, Usable(Game(terrain: Hexes("river", North), bridges: "[[" + c + "," + r + "]]")));
    }

    [Fact]
    public void TRN_023_a_candidate_off_the_map_is_not_usable()
    {
        var game = Game();
        Get(game, Defender).Position = At(11, 3);
        Get(game, Attacker).Position = At(10, 3);

        var usable = Retreat.UsableHexes(game, Get(game, Defender), At(10, 3));

        Assert.Equal(new[] { At(11, 4) }, usable); // the two hexes in column 12 are beyond the edge
    }

    [Fact]
    public void TRN_023_an_enemy_occupied_candidate_is_not_usable()
    {
        var game = Game();
        Place(game, 3, "west", North);

        Assert.Equal(new[] { South, Below }, Usable(game));
    }

    [Fact]
    public void TRN_021_a_retreat_passes_friendly_brigades_in_a_straight_line_to_the_first_free_hex_at_no_cost()
    {
        var game = Game();
        Place(game, 3, "east", South);
        Place(game, 4, "east", South2);

        Assert.Contains(South, Usable(game));
        Retreat.To(game, Get(game, Defender), South);

        Assert.Equal(South3, Get(game, Defender).Position);
        Assert.Equal(90, Get(game, Defender).SP);
        Assert.Equal(South, Get(game, 3).Position);
        Assert.Equal(South2, Get(game, 4).Position);
    }

    [Fact]
    public void FOW_013_a_retreating_brigade_spots_from_every_hex_along_its_path()
    {
        // The location at (6,2) is 2 hexes from the first hex entered, (6,4), and further from the end of the line, (8,5).
        // The defender's sight is 2 and the friendlies' 1, so only the retreating Brigade can see it, and only from the way.
        var game = StartedGame.New(7, MapImporter.Parse(Map(extraLocations: ",{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[6,2]}")
                .Replace("\"east\":{\"brigade\":{\"sections\":[\"infantry\"", "\"east\":{\"brigade\":{\"sections\":[\"scout\"")),
            SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        var defender = Get(game, Defender);
        defender.Position = Home;
        Assert.Equal("scout", defender.Sections[0].TypeId);
        Place(game, 3, "east", South);
        Place(game, 4, "east", South2);
        var east = game.Factions.Single(f => f.Id == "east");
        Assert.False(east.KnownLocations.ContainsKey("supply-1"));

        Retreat.To(game, defender, South);

        Assert.Equal(South3, defender.Position);
        Assert.True(At(6, 2).DistanceTo(South3) > 2);
        Assert.True(east.KnownLocations.ContainsKey("supply-1"));
    }

    [Theory]
    [InlineData("mountain")]
    [InlineData("sea")]
    [InlineData("river")]
    public void TRN_022_impassable_terrain_before_a_free_hex_makes_the_retreat_hex_unusable(string terrain)
    {
        var game = Game(terrain: Hexes(terrain, North2));
        Place(game, 3, "east", North);

        Assert.Equal(new[] { South, Below }, Usable(game));
    }

    [Fact]
    public void TRN_022_TRN_023_an_enemy_before_a_free_hex_makes_the_retreat_hex_unusable()
    {
        var game = Game();
        Place(game, 3, "east", Below);
        Place(game, 4, "west", Below2);

        Assert.Equal(new[] { South, North }, Usable(game));
    }

    [Fact]
    public void TRN_022_TRN_023_the_map_edge_before_a_free_hex_makes_the_retreat_hex_unusable()
    {
        var game = Game();
        Get(game, Defender).Position = At(5, 6);
        Get(game, Attacker).Position = At(5, 5);
        Place(game, 3, "east", At(5, 7));

        Assert.DoesNotContain(At(5, 7), Retreat.UsableHexes(game, Get(game, Defender), At(5, 5)));
    }

    [Fact]
    public void TRN_019_the_defenders_usable_pick_is_accepted_and_used()
    {
        var game = Game();

        Assert.Null(Retreat.CheckPick(game, "east", Get(game, Defender), From, Below));
        Retreat.To(game, Get(game, Defender), Below);

        Assert.Equal(Below, Get(game, Defender).Position);
    }

    [Fact]
    public void TRN_019_a_pick_by_the_other_side_is_rejected()
    {
        var game = Game();

        Assert.Contains("TRN-019", Retreat.CheckPick(game, "west", Get(game, Defender), From, Below));
    }

    [Fact]
    public void TRN_019_TRN_017_a_pick_that_is_not_usable_is_rejected()
    {
        var game = Game(terrain: Hexes("mountain", North));

        foreach (var pick in new[] { North, From, Home, At(5, 2), Below2 })
            Assert.Contains("TRN-017", Retreat.CheckPick(game, "east", Get(game, Defender), From, pick));
    }

    // Expected picks computed independently in Python: SplitMix64 from the seed, one draw for the first player (TRN-033),
    // the next draw mod 3 over (6,4), (6,3), (5,4).
    [Theory]
    [InlineData(1UL, 6, 3)]
    [InlineData(2UL, 5, 4)]
    [InlineData(3UL, 6, 4)]
    [InlineData(4UL, 6, 3)]
    [InlineData(7UL, 6, 4)]
    public void TRN_019_a_defeated_defender_retreats_to_a_hex_picked_by_the_seeded_source(ulong seed, int column, int row)
    {
        var game = Game(seed);

        Retreat.AfterDefeat(game, Get(game, Defender), From);

        Assert.Equal(At(column, row), Get(game, Defender).Position);
    }

    [Fact]
    public void TEC_008_the_same_seed_ends_the_retreat_in_the_same_place_and_state()
    {
        var first = Game(11);
        var second = Game(11);

        Retreat.AfterDefeat(first, Get(first, Defender), From);
        Retreat.AfterDefeat(second, Get(second, Defender), From);

        Assert.Equal(Get(first, Defender).Position, Get(second, Defender).Position);
        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }

    [Fact]
    public void TRN_017_a_beaten_defenders_retreat_costs_no_sp_even_with_none()
    {
        var game = Game();
        Get(game, Defender).SP = 0;

        Retreat.AfterDefeat(game, Get(game, Defender), From);

        Assert.Equal(0, Get(game, Defender).SP);
        Assert.NotEqual(Home, Get(game, Defender).Position);
    }

    [Fact]
    public void TRN_020_after_a_retreat_no_two_brigades_share_a_hex()
    {
        for (ulong seed = 0; seed < 20; seed++)
        {
            var game = Game(seed);
            Place(game, 3, "east", South);
            Place(game, 4, "east", North);
            Place(game, 5, "east", Below);

            Retreat.AfterDefeat(game, Get(game, Defender), From);

            Assert.Equal(game.Brigades.Count, game.Brigades.Select(b => b.Position).Distinct().Count());
            Assert.Contains(Get(game, Defender).Position, new[] { South2, North2, Below2 });
        }
    }

    [Fact]
    public void TRN_014_UPK_004_a_defeated_defender_with_no_usable_hex_is_destroyed_and_its_officer_wounded()
    {
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["east"] = new[] { "ada" } }, false);
        var game = StartedGame.New(7, MapImporter.Parse(Map()), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params),
            officers, new Dictionary<string, string> { ["east"] = "ada" });
        Get(game, Defender).Position = Home;
        Get(game, Attacker).Position = From;
        Place(game, 3, "west", South);
        Place(game, 4, "west", North);
        Place(game, 5, "west", Below);
        var random = game.Random.Position;

        Retreat.AfterDefeat(game, Get(game, Defender), From);

        Assert.DoesNotContain(game.Brigades, b => b.Id == Defender);
        Assert.Equal(3, game.Officers.CooldownLeft("east", "ada"));
        Assert.Equal(random, game.Random.Position); // nothing to pick from, nothing drawn
    }
}
