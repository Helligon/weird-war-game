using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleEndTests
{
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static readonly int Full =
        SectionTypeTable.LoadShipped().Get("riflemen").MaxUnits * SectionTypeTable.LoadShipped().Get("riflemen").HealthPerUnit;

    private static BrigadeSetup Brigade(params FixedVector2[] positions) => new(
        positions.Select(p => new SectionSetup("riflemen", Full, p, default)).ToArray(),
        new BattleOfficerSetup("generic", At(0, 90), default, playerControlled: true), baseMorale: 50);

    private static BattleRules Rules(string id, string value) => new(ParameterTable.Parse(string.Join("\n",
        File.ReadAllLines(ParameterTable.ShippedPath("parameters.txt"))
            .Select(line => line.StartsWith(id + " ") ? id + " = " + value : line))));

    // Red: one Brigade, Sections 0 and 1. Blue: two Brigades, Section 2 and Section 3.
    private static BattleState Battle(BattleRules? rules = null) => new(BattleSettings.Parse(Json), 1,
        new BattleSetup(
            new SideSetup("red", new[] { Brigade(At(-97, 0), At(-97, 20)) }),
            new SideSetup("blue", new[] { Brigade(At(-60, 0)), Brigade(At(50, -60)) }),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East)),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, rules ?? TestHits.Rules);

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Destroy(BattleState state, int id) => Section(state, id).Damage(Section(state, id).Health);

    private static void KillOfficers(BattleState state, int side)
    {
        foreach (var brigade in state.Sides[side].Brigades) brigade.Officer.Damage(brigade.Officer.Health);
    }

    private static void Rout(BattleState state, int id)
    {
        var section = Section(state, id);
        section.ChangeMorale(-section.Morale);
        section.Shake(-1);
        Assert.True(section.IsRouting);
    }

    // Sections that cannot rout, so a test chooses exactly what goes.
    private static BattleRules NoRouting => Rules("P-MOR-02", "0");

    [Theory]
    [InlineData(0, BattleWinner.Second)]
    [InlineData(1, BattleWinner.First)]
    public void VIC_001_a_side_wins_when_every_enemy_section_is_gone(int loser, BattleWinner winner)
    {
        var state = Battle(NoRouting);
        foreach (var id in loser == 0 ? new[] { 0, 1 } : new[] { 2, 3 }) Destroy(state, id);

        state.Advance();

        Assert.Equal(winner, state.Report!.Winner);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VIC_001_a_side_with_no_section_left_loses_at_once_though_its_officer_lives(bool rout)
    {
        var state = Battle();
        Destroy(state, 0);
        if (rout) Rout(state, 1);
        else Destroy(state, 1);

        state.Advance();

        Assert.All(state.Sides[0].Brigades, b => Assert.False(b.Officer.IsDead));
        Assert.Equal(BattleWinner.Second, state.Report!.Winner);
    }

    [Fact]
    public void VIC_001_a_side_with_every_officer_dead_and_a_section_fighting_fights_on()
    {
        var state = Battle(NoRouting);
        KillOfficers(state, 0);
        Destroy(state, 0);

        state.Advance();

        Assert.Null(state.Report);
    }

    [Fact]
    public void VIC_001_VIC_007_both_last_sections_going_in_the_same_step_with_officers_alive_is_a_draw()
    {
        var state = Battle();
        Destroy(state, 0);
        Destroy(state, 2);
        Rout(state, 1);
        Rout(state, 3);

        state.Advance();

        Assert.All(state.Sides.SelectMany(s => s.Brigades), b => Assert.False(b.Officer.IsDead));
        Assert.Equal(BattleWinner.Draw, state.Report!.Winner);
    }

    [Fact]
    public void VIC_001_a_section_counts_as_routed_as_soon_as_it_starts_routing_and_then_escapes()
    {
        var state = Battle();
        KillOfficers(state, 0);
        Destroy(state, 0);

        Rout(state, 1);
        state.Advance();

        var section = Section(state, 1);
        Assert.Equal(BattleWinner.Second, state.Report!.Winner);
        Assert.True(section.HasEscaped);
        Assert.False(section.IsRouting);
        Assert.Empty(section.Waypoints);
        Assert.Equal(Fixed.FromInt((Full + 3) / 4), section.Health); // rounded up (DEC-175)
    }

    [Fact]
    public void VIC_001_a_command_that_removes_the_last_enemy_ends_the_battle_at_once()
    {
        var state = Battle(NoRouting);
        KillOfficers(state, 1);
        Destroy(state, 3);
        Section(state, 2).Damage(Section(state, 2).Health - Fixed.FromRaw(1));

        Assert.True(state.ApplyCommand(new FireCommand(0, At(-60, 0))).Accepted);

        Assert.True(Section(state, 2).IsDestroyed);
        Assert.Equal(BattleWinner.First, state.Report!.Winner);
        Assert.Equal(0, state.Step);
    }

    [Fact]
    public void VIC_004_with_units_on_both_sides_there_is_no_winner_however_long_it_runs()
    {
        var state = Battle().HoldStill();

        for (var i = 0; i < 30 * 60 * 60; i++) state.Advance();

        Assert.Null(state.Report);
        Assert.Equal(30 * 60 * 60, state.Step);
    }

    [Fact]
    public void VIC_006_after_a_win_the_battle_neither_advances_nor_takes_commands()
    {
        var state = Battle(NoRouting);
        Assert.True(state.ApplyCommand(new MoveCommand(0, At(0, 0))).Accepted);
        Destroy(state, 2);
        Destroy(state, 3);
        KillOfficers(state, 1);
        state.Advance();
        var hash = state.ComputeHash();

        state.Advance();

        foreach (var command in new IBattleCommand[]
            { new MoveCommand(0, At(1, 1)), new StopCommand(1), new OfficerFireCommand(0) })
            Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(1, state.Step);
        Assert.Single(state.Log);
        Assert.Equal(hash, state.ComputeHash());
    }

    [Fact]
    public void VIC_006_MUL_015_a_log_running_past_the_end_does_not_replay()
    {
        var parameters = NoRouting;
        var setup = new BattleSetup(new SideSetup("red", new[] { Brigade(At(0, 0)) }),
            new SideSetup("blue", Array.Empty<BrigadeSetup>()),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East));
        BattleState Replay(int endStep, params BattleLogEntry[] log) => BattleState.Replay(BattleSettings.Parse(Json), 1,
            setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, parameters, log, endStep);

        Assert.NotNull(Replay(1).Report);
        Assert.Throws<ReplayDivergenceException>(() => Replay(2));
        Assert.Throws<ReplayDivergenceException>(() => Replay(5, new BattleLogEntry(3, new StopCommand(0))));
    }

    [Fact]
    public void VIC_007_the_last_units_of_both_sides_going_at_the_same_step_is_a_draw()
    {
        var state = Battle();
        KillOfficers(state, 0);
        KillOfficers(state, 1);
        Destroy(state, 0);
        Destroy(state, 2);
        Rout(state, 1);
        Rout(state, 3);

        state.Advance();

        Assert.Equal(BattleWinner.Draw, state.Report!.Winner);
    }

    [Theory]
    [InlineData("2", 2)]
    [InlineData("7", 7)]
    public void VIC_009_P_VIC_03_each_escaped_section_costs_its_brigade_base_morale_win_or_lose(string value, int each)
    {
        var state = Battle(Rules("P-VIC-03", value));
        Rout(state, 0); // The winner's, escaping before the end.
        for (var i = 0; i < 90; i++) state.Advance();
        Assert.True(Section(state, 0).HasEscaped);
        Assert.Null(state.Report);

        KillOfficers(state, 1);
        Rout(state, 2); // The loser's, still routing at the end.
        Destroy(state, 3);
        state.Advance();

        var brigades = state.Report!.Brigades;
        Assert.Equal(BattleWinner.First, state.Report.Winner);
        Assert.Equal(new[] { each, each, 0 }, brigades.Select(b => b.BaseMoraleLost));
        Assert.Equal(new[] { 0, 1, 1 }, brigades.Select(b => b.Side));
        Assert.Equal(new[] { 0, 0, 1 }, brigades.Select(b => b.Brigade));
        Assert.Equal(new[] { new[] { 0, 1 }, new[] { 2 }, Array.Empty<int>() },
            brigades.Select(b => b.Survivors.Select(s => s.Id).ToArray()));
        Assert.Equal(new[] { true, false, false }, brigades.Select(b => b.OfficerSurvived));
    }
}
