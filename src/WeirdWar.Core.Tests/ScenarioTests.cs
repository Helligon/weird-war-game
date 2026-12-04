using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>DM1-414: a scenario's starting Brigades, placed by logged setup commands (DEM-007, DEM-005, DLV-013, CMP-014).</summary>
public class ScenarioTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{\"mountain\":[[6,0]],\"river\":[[7,0],[7,2]]},\"bridges\":[[7,2]]," +
        "\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}}}";

    private const string ScenarioJson =
        "{\"version\":1,\"brigades\":[" +
        "{\"faction\":\"west\",\"at\":[1,1],\"sections\":[\"field-gun\",\"field-gun\",\"riflemen\"]}," +
        "{\"faction\":\"east\",\"at\":[12,1],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}," +
        "{\"faction\":\"west\",\"at\":[2,1],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\",\"riflemen\",\"riflemen\"]}," +
        "{\"faction\":\"east\",\"at\":[7,2],\"sections\":[\"field-gun\"]}]}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static HexMap Map() => MapImporter.Parse(MapJson);
    private static SectionTypeTable Types() => SectionTypeTable.LoadShipped();

    private static GameState Start(ulong seed = 7)
        => Scenario.Parse(ScenarioJson).Start(seed, Map(), Types(), ParameterTable.LoadShippedDemo(), cards: CardTable.LoadShipped());

    /// <summary>A scenario game still in setup, with one west Brigade placed at column 1.</summary>
    private static GameState InScenarioSetup()
    {
        var g = GameState.NewScenario(7, Map(), Types(), ParameterTable.LoadShippedDemo());
        Assert.True(g.ApplyCommand(Place("west", At(1))).Accepted);
        return g;
    }

    private static PlaceBrigadeCommand Place(string faction, HexCoord hex, params string[] sections)
        => new(faction, hex, sections.Length == 0 ? new[] { "riflemen" } : sections);

    private static void AssertRejected(GameState g, ICommand command)
    {
        var hash = g.ComputeHash();
        var count = g.Log.Entries.Count;
        Assert.False(g.ApplyCommand(command).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(count, g.Log.Entries.Count);
    }

    [Fact]
    public void DEM_007_each_side_has_exactly_the_scenarios_Brigades_at_their_hexes()
    {
        var g = Start();

        Assert.False(g.InSetup);
        Assert.Equal(1, g.TurnNumber);
        Assert.Equal(TurnPhase.Actions, g.Phase);
        string Describe(Brigade b) => b.Faction + " " + b.Number + " " + b.Position + " " + string.Join(",", b.Sections.Select(s => s.TypeId));
        Assert.Equal(new[]
        {
            "west 1 " + At(1) + " field-gun,field-gun,riflemen",
            "east 1 " + At(12) + " riflemen,riflemen,riflemen",
            "west 2 " + At(2) + " riflemen,riflemen,riflemen,riflemen,riflemen",
            "east 2 " + At(7, 2) + " field-gun",
        }, g.Brigades.Select(Describe));
    }

    [Fact]
    public void DEM_007_placed_Brigades_have_full_health_starting_SP_and_Generic_Officers()
    {
        var g = GameState.NewScenario(7, Map(), Types(), ParameterTable.LoadShippedDemo());
        Assert.True(g.ApplyCommand(Place("west", At(1), "field-gun", "riflemen")).Accepted);

        var b = Assert.Single(g.Brigades);
        Assert.Equal(ParameterTable.LoadShippedDemo().GetInt("P-BRG-09"), b.SP);
        Assert.Equal(Officer.Generic, b.OfficerId);
        Assert.All(b.Sections, s => Assert.Equal(Types().Get(s.TypeId).Health, s.Health));
    }

    [Fact]
    public void DEM_007_every_starting_Brigade_comes_from_a_logged_setup_command()
    {
        var g = Start();

        var placed = g.Log.Entries.Select(e => e.Command).OfType<PlaceBrigadeCommand>().ToList();
        Assert.Equal(g.Brigades.Select(b => (b.Faction, b.Position)), placed.Select(c => (c.Issuer, c.Hex)));
        Assert.All(g.Log.Entries, e => Assert.IsAssignableFrom<ISetupCommand>(e.Command));
    }

    [Fact]
    public void DEM_007_turn_1_begins_and_memory_is_up_to_date()
    {
        var g = Start();

        Assert.NotEmpty(g.Factions.Single(f => f.Id == g.ActiveFaction).Hand);
        Assert.Contains("hq-west", g.Factions.Single(f => f.Id == "west").KnownLocations.Keys);
    }

    [Theory]
    [InlineData(6, 0)]  // mountain (TRN-024)
    [InlineData(7, 0)]  // river without a bridge (TRN-024)
    [InlineData(14, 0)] // off the map
    [InlineData(1, 1)]  // occupied (TRN-020)
    public void DEM_007_placement_on_an_impassable_or_occupied_hex_is_rejected(int column, int row)
        => AssertRejected(InScenarioSetup(), Place("west", At(column, row)));

    [Theory]
    [InlineData("tanks-of-mars")]
    [InlineData("riflemen,riflemen,riflemen,riflemen,riflemen,riflemen")] // BRG-021, P-BRG-01 max 5
    [InlineData("")]
    public void DEM_007_placement_with_bad_Sections_is_rejected(string sections)
        => AssertRejected(InScenarioSetup(), new PlaceBrigadeCommand("west", At(3), sections.Split(',', StringSplitOptions.RemoveEmptyEntries)));

    [Fact]
    public void DEM_007_placement_for_an_unknown_or_finished_Faction_is_rejected()
    {
        var g = InScenarioSetup();
        AssertRejected(g, Place("north", At(3)));
        AssertRejected(g, new EndPlacementCommand("east")); // no Brigade placed
        Assert.True(g.ApplyCommand(new EndPlacementCommand("west")).Accepted);
        AssertRejected(g, Place("west", At(3)));
    }

    [Fact]
    public void DEM_007_placement_after_setup_is_rejected()
    {
        var g = Start();
        AssertRejected(g, Place(g.ActiveFaction!, At(4)));
        AssertRejected(g, new EndPlacementCommand(g.ActiveFaction));
    }

    [Fact]
    public void DEM_007_placement_replaces_rolling_a_starting_Brigade()
    {
        var g = InScenarioSetup();
        AssertRejected(g, new RollBrigadeCommand("east", "hq-east", 3));
        AssertRejected(g, new PickOfficerCommand("east", Officer.Generic));
    }

    [Fact]
    public void DEM_007_a_normal_game_sets_up_as_before_and_refuses_placement()
    {
        var g = new GameState(7, Map(), Types(), ParameterTable.LoadShipped());
        AssertRejected(g, Place("west", At(1)));
        AssertRejected(g, new EndPlacementCommand("west"));
        foreach (var f in new[] { "west", "east" })
        {
            Assert.True(g.ApplyCommand(new PickOfficerCommand(f, Officer.Generic)).Accepted);
            Assert.True(g.ApplyCommand(new RollBrigadeCommand(f, "hq-" + f, 3)).Accepted);
            Assert.True(g.ApplyCommand(new ConfirmBrigadeCommand(f)).Accepted);
        }
        Assert.False(g.InSetup);
    }

    [Fact]
    public void DEM_005_a_scenario_that_cannot_be_placed_throws()
    {
        var oneSide = Scenario.Parse("{\"version\":1,\"brigades\":[{\"faction\":\"west\",\"at\":[1,1],\"sections\":[\"riflemen\"]}]}");
        Assert.Throws<ScenarioException>(() => oneSide.Start(7, Map(), Types(), ParameterTable.LoadShippedDemo()));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{\"version\":2,\"brigades\":[]}")]
    [InlineData("{\"version\":1}")]
    [InlineData("{\"version\":1,\"brigades\":[{\"faction\":\"west\",\"at\":[1],\"sections\":[]}]}")]
    [InlineData("{\"version\":1,\"brigades\":[{\"faction\":\"west\",\"at\":[1,1],\"sections\":[1]}]}")]
    [InlineData("{\"version\":1,\"brigades\":[],\"extra\":1}")]
    public void DEM_007_malformed_scenario_data_is_refused(string json)
        => Assert.Throws<ScenarioException>(() => Scenario.Parse(json));

    [Fact]
    public void DEM_005_the_same_scenario_and_seed_give_the_same_hash()
        => Assert.Equal(Start().ComputeHash(), Start().ComputeHash());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DEM_004_TEC_008_CMP_014_a_saved_demo_game_loads_with_the_demo_values(bool midSetup)
    {
        var g = midSetup ? InScenarioSetup() : Start();
        if (!midSetup) Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        var cards = midSetup ? null : CardTable.LoadShipped();
        var registry = CommandRegistry.CreateDefault();
        var save = registry.WriteSave(g, "demo.json");

        var loaded = registry.LoadSave(save, Map(), Types(), ParameterTable.LoadShippedDemo(), cards);

        Assert.Equal(g.ComputeHash(), loaded.ComputeHash());
        Assert.Equal(save, registry.WriteSave(loaded, "demo.json"));
        var error = Assert.Throws<SaveLoadException>(() => registry.LoadSave(save, Map(), Types(), ParameterTable.LoadShipped(), cards));
        Assert.Equal(SaveLoadError.DataMismatch, error.Error);
    }

    [Fact]
    public void CMP_014_only_a_scenario_save_says_it_is_one()
    {
        var registry = CommandRegistry.CreateDefault();
        var normal = new GameState(7, Map(), Types(), ParameterTable.LoadShipped());
        var save = (Dictionary<string, object?>)Json.Parse(registry.WriteSave(normal, "m"))!;
        Assert.False(save.ContainsKey("scenario"));

        var scenario = (Dictionary<string, object?>)Json.Parse(registry.WriteSave(Start(), "m"))!;
        Assert.Equal(true, scenario["scenario"]);
    }
}
