using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class BattleReinforcementTests
{
    private static readonly BattleSettings Settings = BattleSettings.LoadShipped();
    private static readonly SectionTypeTable Types = SectionTypeTable.LoadShipped();

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));
    private static readonly FixedAngle East = FixedAngle.FromDegrees(0);

    private static BattleMap Map() => new(At(0, 0), At(400, 400), BattleEdge.West, BattleEdge.East);

    private static BrigadeSetup Brigade(int x, int y, SupplyState supply = SupplyState.Supplied) => new(
        new[] { new SectionSetup("riflemen", 10, At(x, y), East) },
        new BattleOfficerSetup("generic", At(x, y + 2), East), supply: supply);

    // The two sides stand too far apart to fire on each other.
    private static BattleSetup Setup(SupplyState? first = null, SupplyState? second = null, bool playerChooses = false) => new(
        new SideSetup("west", new[] { Brigade(10, 10) }, playerChooses, first is SupplyState a ? Brigade(0, 200, a) : null),
        new SideSetup("east", new[] { Brigade(390, 390) }, false, second is SupplyState b ? Brigade(400, 200, b) : null), Map());

    private static BattleState Start(BattleSetup setup) => new(Settings, 5, setup, Types, TestHits.Shipped, TestHits.Rules);

    private static void Run(BattleState state, int seconds)
    {
        for (var i = 0; i < seconds * Settings.StepsPerSecond; i++) state.Advance();
    }

    private static void Kill(BattleSection section) => section.Damage(section.Health);

    [Fact]
    public void DEP_004_a_reinforcement_is_absent_at_the_start_and_joins_partway_through()
    {
        var state = Start(Setup(second: SupplyState.Supplied));

        Assert.Single(state.Sides[1].Brigades);
        // It cannot be ordered before it is there.
        Assert.False(state.ApplyCommand(new StopCommand(2)).Accepted);
        Run(state, Settings.ReinforcementSeconds(SupplyState.Supplied));

        Assert.Equal(2, state.Sides[1].Brigades.Count);
        Assert.Equal(2, state.Sides[1].Brigades[1].Sections[0].Id);
        Assert.True(state.ApplyCommand(new StopCommand(2)).Accepted);
    }

    [Theory]
    [InlineData(SupplyState.WellSupplied, "P-DEP-05", 60)]
    [InlineData(SupplyState.Supplied, "P-DEP-05", 60)]
    [InlineData(SupplyState.Overextended, "P-DEP-03", 120)]
    public void DEP_006_a_reinforcement_arrives_on_the_edge_after_the_timer_for_its_supply_state(SupplyState supply, string id, int seconds)
    {
        var state = Start(Setup(second: supply));

        Assert.Equal(seconds, Settings.ReinforcementSeconds(supply));
        Assert.Contains("\"" + id + "\": " + seconds, File.ReadAllText(ParameterTable.ShippedPath("battle.json")));
        for (var i = 1; i < seconds * Settings.StepsPerSecond; i++) state.Advance();
        Assert.Single(state.Sides[1].Brigades);
        state.Advance();

        var late = state.Sides[1].Brigades[1];
        Assert.Equal(supply, late.Supply);
        // Its default behaviour walks it one step on the step it arrives.
        Assert.True(Fixed.FromInt(400) - late.Sections[0].Position.X < Fixed.One);
    }

    [Fact]
    public void DEP_006_a_reinforcement_placed_off_the_edge_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new BattleSetup(
            new SideSetup("west", new[] { Brigade(10, 10) }, false, Brigade(20, 200)),
            new SideSetup("east", new[] { Brigade(390, 390) }), Map()));
    }

    [Theory]
    [InlineData("\"P-DEP-05\": 60", "\"P-DEP-05x\": 60")]
    [InlineData("\"P-DEP-03\": 120", "\"P-DEP-03x\": 120")]
    [InlineData("\"P-DEP-03\": 120", "\"P-DEP-03\": 60")]
    public void DEP_006_DLV_014_a_missing_timer_or_a_shorter_Overextended_one_is_an_error(string from, string to)
    {
        var json = File.ReadAllText(ParameterTable.ShippedPath("battle.json"));
        Assert.Contains(from, json);

        Assert.Throws<FormatException>(() => BattleSettings.Parse(json.Replace(from, to)));
    }

    [Fact]
    public void DEP_005_a_side_with_two_Brigades_cannot_be_reinforced()
    {
        var setup = new BattleSetup(
            new SideSetup("west", new[] { Brigade(10, 10), Brigade(10, 30) }, false, Brigade(0, 200)),
            new SideSetup("east", new[] { Brigade(390, 390) }), Map());

        Assert.Throws<ArgumentException>(() => Start(setup));
    }

    [Fact]
    public void VIC_001_a_side_with_a_reinforcement_still_to_arrive_has_not_lost()
    {
        var state = Start(Setup(second: SupplyState.Supplied));

        Kill(state.Sides[1].Brigades[0].Sections[0]);
        state.Advance();
        Assert.Null(state.Report);

        Run(state, Settings.ReinforcementSeconds(SupplyState.Supplied));
        Assert.Null(state.Report);
        Kill(state.Sides[1].Brigades[1].Sections[0]);
        state.Advance();

        Assert.Equal(BattleWinner.First, state.Report!.Winner);
    }

    [Fact]
    public void VIC_001_a_routing_side_with_a_reinforcement_to_come_has_not_lost()
    {
        var state = Start(Setup(second: SupplyState.Supplied));

        state.Sides[1].Brigades[0].Sections[0].Rout();
        state.Advance();

        Assert.Null(state.Report);
    }

    [Fact]
    public void VIC_001_the_other_side_loses_though_the_reinforced_side_has_nothing_on_the_map()
    {
        var state = Start(Setup(second: SupplyState.Supplied));

        Kill(state.Sides[0].Brigades[0].Sections[0]);
        Kill(state.Sides[1].Brigades[0].Sections[0]);
        state.Advance();

        Assert.Equal(BattleWinner.Second, state.Report!.Winner);
    }

    [Fact]
    public void PCH_002_PCH_003_the_reinforcements_Officer_adds_no_choice_and_takes_over_if_none_is_left()
    {
        var state = Start(Setup(first: SupplyState.Supplied, playerChooses: true));
        var own = state.Sides[0].Brigades[0].Officer;
        Assert.False(state.AwaitsOfficerChoice);
        Assert.True(own.IsPlayerControlled);

        own.Damage(own.Health);
        Run(state, Settings.ReinforcementSeconds(SupplyState.Supplied));

        Assert.True(state.Sides[0].Brigades[1].Officer.IsPlayerControlled);
    }

    [Fact]
    public void PCH_002_DAI_005_the_reinforcements_Officer_arrives_uncontrolled_while_the_players_lives()
    {
        var state = Start(Setup(first: SupplyState.Supplied, playerChooses: true));

        Run(state, Settings.ReinforcementSeconds(SupplyState.Supplied));

        Assert.False(state.Sides[0].Brigades[1].Officer.IsPlayerControlled);
        Assert.True(state.Sides[0].Brigades[0].Officer.IsPlayerControlled);
    }

    [Fact]
    public void MUL_017_a_pending_reinforcement_is_in_the_state_hash_data_version_and_log()
    {
        var without = Start(Setup());
        var with = Start(Setup(second: SupplyState.Supplied));
        Assert.NotEqual(without.ComputeHash(), with.ComputeHash());
        Assert.NotEqual(with.ComputeHash(), Start(Setup(second: SupplyState.Overextended)).ComputeHash());

        var json = File.ReadAllText(ParameterTable.ShippedPath("battle.json"));
        var other = BattleSettings.Parse(json.Replace("\"P-DEP-05\": 60", "\"P-DEP-05\": 61"));
        Assert.NotEqual(with.DataVersion, new BattleState(other, 5, Setup(), Types, TestHits.Shipped, TestHits.Rules).DataVersion);

        Run(with, Settings.ReinforcementSeconds(SupplyState.Supplied) + 2);
        Assert.True(with.ApplyCommand(new StopCommand(2)).Accepted);
        var text = BattleLogFile.Write(with);
        var replayed = BattleLogFile.Replay(text, Settings, Types, TestHits.Shipped, TestHits.Rules);

        Assert.Equal(with.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(text, BattleLogFile.Write(replayed));
        Assert.DoesNotContain("reinforcement", BattleLogFile.Write(without));
    }
}
