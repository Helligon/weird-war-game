using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerChoiceTests
{
    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static BrigadeSetup Brigade(int x, int y, bool player = false) =>
        new(new[] { TestBystander.At(x, y) }, new BattleOfficerSetup("generic", At(x, y), default, player));

    // Officers 0 and 1 are the choosing side's, 2 is the enemy's.
    private static BattleSetup Setup(int officers = 2) => new(
        new SideSetup("west", Enumerable.Range(0, officers).Select(i => Brigade(-300, i * 10)), playerChooses: true),
        new SideSetup("east", new[] { Brigade(300, 0) }),
        new BattleMap(At(-300, -100), At(300, 100), BattleEdge.West, BattleEdge.East));

    private static BattleState Start(int officers = 2) => new(BattleSettings.LoadShipped(), 1, Setup(officers),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static BattleOfficer Officer(BattleState state, int id) =>
        state.Sides.SelectMany(s => s.Brigades).Select(b => b.Officer).Single(o => o.Id == id);

    private static void Rejected(BattleState state, int id)
    {
        var (before, logged) = (state.ComputeHash(), state.Log.Count);

        Assert.False(state.ApplyCommand(new ChooseOfficerCommand(id)).Accepted);

        Assert.Equal(before, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    [Fact]
    public void PCH_002_no_step_is_taken_until_an_Officer_is_chosen()
    {
        var state = Start();

        state.Advance();

        Assert.True(state.AwaitsOfficerChoice);
        Assert.Equal(0, state.Step);
        Assert.False(Officer(state, 0).IsPlayerControlled);
        Assert.False(Officer(state, 1).IsPlayerControlled);
    }

    [Fact]
    public void PCH_002_the_chosen_Officer_is_the_players_and_the_other_is_not()
    {
        var state = Start();
        var before = state.ComputeHash();

        Assert.True(state.ApplyCommand(new ChooseOfficerCommand(1)).Accepted);
        state.Advance();

        Assert.False(Officer(state, 0).IsPlayerControlled);
        Assert.True(Officer(state, 1).IsPlayerControlled);
        Assert.Equal(1, state.Step);
        Assert.NotEqual(before, state.ComputeHash());
    }

    [Theory]
    [InlineData(2)]  // the enemy's
    [InlineData(99)] // unknown
    public void PCH_002_an_enemy_or_unknown_Officer_cannot_be_chosen(int id) => Rejected(Start(), id);

    [Fact]
    public void PCH_002_a_dead_Officer_cannot_be_chosen()
    {
        var state = Start();
        Officer(state, 1).Hit(Fixed.FromInt(10000), Fixed.Zero);

        Rejected(state, 1);
    }

    [Fact]
    public void PCH_002_there_is_no_second_choice_before_or_after_the_start()
    {
        var state = Start();
        Assert.True(state.ApplyCommand(new ChooseOfficerCommand(0)).Accepted);

        Rejected(state, 1);
        state.Advance();
        Rejected(state, 1);
    }

    [Fact]
    public void PCH_002_a_side_with_one_Officer_has_nothing_to_choose()
    {
        var state = Start(officers: 1);

        Assert.False(state.AwaitsOfficerChoice);
        Assert.True(Officer(state, 0).IsPlayerControlled);
    }

    [Fact]
    public void PCH_002_no_Officer_of_a_choosing_side_may_start_controlled() => Assert.Throws<ArgumentException>(() =>
        new SideSetup("west", new[] { Brigade(0, 0, player: true), Brigade(0, 10) }, playerChooses: true));

    private static BattleState Replay(string log) => BattleLogFile.Replay(log, BattleSettings.LoadShipped(),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    [Fact]
    public void PCH_002_the_log_of_a_battle_with_a_choice_replays_to_the_same_hash()
    {
        var played = Start();
        Assert.True(played.ApplyCommand(new ChooseOfficerCommand(1)).Accepted);
        for (var i = 0; i < 60; i++) played.Advance();

        var replayed = Replay(BattleLogFile.Write(played));

        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void PCH_002_a_log_with_steps_but_no_choice_is_refused()
    {
        var log = BattleLogFile.Write(Start()).Replace("\"steps\":0", "\"steps\":5");
        Assert.Contains("\"steps\":5", log);

        Assert.Equal(BattleLogError.ReplayDiverged, Assert.Throws<BattleLogException>(() => Replay(log)).Error);
    }
}
