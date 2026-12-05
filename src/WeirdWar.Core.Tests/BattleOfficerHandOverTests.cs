using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerHandOverTests
{
    private static BattleState Fresh()
    {
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var state = Skirmish.LoadShipped(types)
            .Start(BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)).State;
        var choosing = state.Sides.First(s => s.AwaitsOfficerChoice);
        Assert.True(state.ApplyCommand(new ChooseOfficerCommand(choosing.Brigades[0].Officer.Id)).Accepted);
        return state;
    }

    private static BattleOfficer Player(BattleState state) => state.Officers.Single(o => o.IsPlayerControlled);

    private static void Do(BattleState state, IBattleCommand command) => Assert.True(state.ApplyCommand(command).Accepted);

    private static void Run(BattleState state, int steps)
    {
        for (var i = 0; i < steps; i++) state.Advance();
    }

    [Fact]
    public void CMD_004_DAI_005_a_handed_over_Officer_moves_by_itself_until_taken_back()
    {
        var state = Fresh();
        var officer = Player(state);
        var start = officer.Position;
        Run(state, 60);
        Assert.Equal(start, officer.Position);

        Do(state, new OfficerHandOverCommand(officer.Id));
        Run(state, 60);

        Assert.NotEqual(start, officer.Position);
        Assert.True(officer.IsPlayerControlled);
        Do(state, new OfficerTakeBackCommand(officer.Id));
        var back = officer.Position;
        Run(state, 60);
        Assert.Equal(back, officer.Position);
    }

    [Fact]
    public void CMD_004_the_player_gives_no_third_person_input_while_the_Officer_is_handed_over()
    {
        var state = Fresh();
        var id = Player(state).Id;
        Assert.False(state.ApplyCommand(new OfficerTakeBackCommand(id)).Accepted);
        Do(state, new OfficerHandOverCommand(id));

        Assert.False(state.ApplyCommand(new OfficerHandOverCommand(id)).Accepted);
        Assert.False(state.ApplyCommand(new OfficerFireCommand(id)).Accepted);
        Assert.False(state.ApplyCommand(new OfficerHoldCommand(id)).Accepted);
        var other = state.Officers.First(o => !o.IsPlayerControlled).Id;
        Assert.False(state.ApplyCommand(new OfficerHandOverCommand(other)).Accepted);
    }

    [Fact]
    public void CMD_004_PCH_003_control_passed_on_while_handed_over_stays_with_the_AI()
    {
        var state = Fresh();
        var first = Player(state);
        Do(state, new OfficerHandOverCommand(first.Id));

        first.Damage(first.Health);

        var next = Player(state);
        Assert.True(next.IsHandedOver);
        Assert.False(first.IsHandedOver);
        Do(state, new OfficerTakeBackCommand(next.Id));
    }

    [Fact]
    public void CMD_004_the_hand_over_is_logged_hashed_and_replayed()
    {
        var state = Fresh();
        var id = Player(state).Id;
        Run(state, 5);
        var before = state.ComputeHash();
        Do(state, new OfficerHandOverCommand(id));
        Assert.NotEqual(before, state.ComputeHash());
        Run(state, 40);
        Do(state, new OfficerTakeBackCommand(id));
        Run(state, 10);

        var parameters = ParameterTable.LoadShipped();
        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.LoadShipped(),
            SectionTypeTable.LoadShipped(), new HitRules(parameters), new BattleRules(parameters));
        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }
}
