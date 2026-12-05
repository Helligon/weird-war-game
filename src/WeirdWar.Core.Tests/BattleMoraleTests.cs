using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleMoraleTests
{
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    private static BattleSettings Settings(string? json = null) => BattleSettings.Parse(json ?? Json);

    private static BrigadeSetup Brigade(int? baseMorale, SupplyState supply = SupplyState.Supplied) => new(
        new[] { new SectionSetup("riflemen", 10, default, default), new SectionSetup("riflemen", 10, default, default) },
        new BattleOfficerSetup("generic", default, default, playerControlled: true), baseMorale: baseMorale, supply: supply);

    private static BattleSetup Setup(BrigadeSetup red, BrigadeSetup? blue = null) =>
        new(new SideSetup("red", new[] { red }), new SideSetup("blue", new[] { blue ?? Brigade(null) }),
            new BattleMap(new(Fixed.FromInt(-100), Fixed.FromInt(-100)), new(Fixed.FromInt(100), Fixed.FromInt(100)), BattleEdge.West, BattleEdge.East));

    private static BattleState Battle(BattleSetup setup, string? json = null, BattleRules? rules = null) =>
        new(Settings(json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, rules ?? TestHits.Rules);

    private static IEnumerable<int> Morale(BattleState state, int side) =>
        state.Sides[side].Brigades[0].Sections.Select(s => s.Morale);

    [Fact]
    public void MOR_004_every_section_starts_at_its_own_brigades_base_morale()
    {
        var state = Battle(Setup(Brigade(63), Brigade(37)));

        Assert.Equal(new[] { 63, 63 }, Morale(state, 0));
        Assert.Equal(new[] { 37, 37 }, Morale(state, 1));
    }

    [Fact]
    public void MOR_003_each_section_has_its_own_morale()
    {
        var state = Battle(Setup(Brigade(60)));

        state.Sides[0].Brigades[0].Sections[0].ChangeMorale(-5);

        Assert.Equal(new[] { 55, 60 }, Morale(state, 0));
    }

    [Fact]
    public void MOR_002_P_MOR_01_a_brigade_given_no_base_uses_the_default()
    {
        var parameters = ParameterTable.Parse(File.ReadAllText(ParameterTable.ShippedPath("parameters.txt"))
            .Replace("P-MOR-01 = 50", "P-MOR-01 = 41"));

        var state = Battle(Setup(Brigade(null)), rules: new BattleRules(parameters));

        Assert.Equal(new[] { 41, 41 }, Morale(state, 0));
    }

    [Theory]
    [InlineData(50, SupplyState.WellSupplied, 60)]
    [InlineData(95, SupplyState.WellSupplied, 100)]
    [InlineData(50, SupplyState.Overextended, 40)]
    [InlineData(4, SupplyState.Overextended, 0)]
    [InlineData(50, SupplyState.Supplied, 50)]
    public void MOR_019_supply_state_changes_the_starting_morale(int baseMorale, SupplyState supply, int expected)
    {
        Assert.Equal(new[] { expected, expected }, Morale(Battle(Setup(Brigade(baseMorale, supply))), 0));
    }

    [Theory]
    [InlineData(1000, 100)]
    [InlineData(int.MaxValue, 100)]
    [InlineData(-1000, 0)]
    [InlineData(int.MinValue, 0)]
    public void MOR_001_MOR_016_morale_stays_between_0_and_100_after_any_change(int change, int expected)
    {
        var section = Battle(Setup(Brigade(50))).Sides[0].Brigades[0].Sections[0];

        section.ChangeMorale(change);

        Assert.Equal(expected, section.Morale);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void MOR_001_a_base_morale_outside_0_to_100_is_refused(int baseMorale)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Brigade(baseMorale));
    }

    [Fact]
    public void P_MOR_05_the_supply_values_come_from_the_battle_data()
    {
        var shipped = File.ReadAllText(ParameterTable.ShippedPath("battle.json"));
        Assert.Contains("\"P-MOR-05\": { \"well-supplied\": 10, \"overextended\": -10, \"casualty\": -1, \"casualty-health-percent\": 2, \"friendly-destroyed\": -10, \"friendly-routed\": -5, \"enemy-destroyed\": 5, \"officer-death\": -10, \"nearby\": 20, \"cover-recovery-factor\": 2 }", shipped);
        Assert.Contains("\"P-MOR-06\": 1", shipped);
        Assert.Contains("\"P-MOR-09\": 5", shipped);
        Assert.Contains("\"P-MOR-10\": 3", shipped);
        Assert.Contains("\"P-PCH-01\": 20", shipped);
        var json = Json.Replace("\"well-supplied\":10", "\"well-supplied\":7").Replace("\"overextended\":-10", "\"overextended\":-3");

        var state = Battle(Setup(Brigade(50, SupplyState.WellSupplied), Brigade(50, SupplyState.Overextended)), json);

        Assert.Equal(new[] { 57, 57 }, Morale(state, 0));
        Assert.Equal(new[] { 47, 47 }, Morale(state, 1));
        Assert.Throws<FormatException>(() => Settings(Json.Replace("\"P-MOR-05\"", "\"other\"")));
        Assert.Throws<FormatException>(() => Settings(Json.Replace("\"well-supplied\":10", "\"well-supplied\":-1")));
        Assert.Throws<FormatException>(() => Settings(Json.Replace("\"overextended\":-10", "\"overextended\":1")));
    }

    [Fact]
    public void MUL_017_the_hash_covers_each_sections_morale()
    {
        var state = Battle(Setup(Brigade(50)));
        var before = state.ComputeHash();

        state.Sides[0].Brigades[0].Sections[1].ChangeMorale(-1);

        Assert.NotEqual(before, state.ComputeHash());
    }

    [Theory]
    [InlineData(null, SupplyState.Supplied)]
    [InlineData(72, SupplyState.WellSupplied)]
    [InlineData(0, SupplyState.Overextended)]
    public void MUL_015_the_log_keeps_the_base_morale_and_supply_state(int? baseMorale, SupplyState supply)
    {
        var played = Battle(Setup(Brigade(baseMorale, supply)));

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(played), Settings(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(Morale(played, 0), Morale(replayed, 0));
        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void MUL_015_a_log_made_with_other_morale_values_is_refused()
    {
        var log = BattleLogFile.Write(Battle(Setup(Brigade(50))));
        var otherDefault = new BattleRules(ParameterTable.Parse(File.ReadAllText(ParameterTable.ShippedPath("parameters.txt"))
            .Replace("P-MOR-01 = 50", "P-MOR-01 = 41")));
        void Refused(string json, BattleRules rules) => Assert.Equal(BattleLogError.DataMismatch, Assert.Throws<BattleLogException>(() =>
            BattleLogFile.Replay(log, Settings(json), SectionTypeTable.LoadShipped(), TestHits.Shipped, rules)).Error);

        Refused(Json, otherDefault);
        Refused(Json.Replace("\"well-supplied\":10", "\"well-supplied\":11"), TestHits.Rules);
        Refused(Json.Replace("\"overextended\":-10", "\"overextended\":-11"), TestHits.Rules);
    }
}
