using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleControlTransferTests
{
    private static readonly string Json = "{" + TestWeapons.Json("riflemen") +
        "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static BrigadeSetup Brigade(int x, int y, bool player = false, params SectionSetup[] sections) =>
        // High morale, so that the Officers' deaths do not rout the Section (MOR-019).
        new(sections, new BattleOfficerSetup("generic", At(x, y), default, player), baseMorale: 100);

    // Red has Officers 0 to 2, the player on Officer 1, and one Section; blue has the AI's Officer 3, far off.
    private static BattleSetup Setup() => new(
        new SideSetup("red", new[]
        {
            Brigade(0, 0, false, new SectionSetup("riflemen", 10, At(0, 60), default)),
            Brigade(20, 0, true),
            Brigade(40, 0),
        }),
        new SideSetup("blue", new[] { Brigade(400, 400, false, TestBystander.At(-500, -500)) }),
        new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East));

    private static BattleState Battle() =>
        new BattleState(BattleSettings.Parse(Json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules)
            .HoldFire().HoldStill();

    private static BattleOfficer Officer(BattleState state, int id) => state.Officers.Single(o => o.Id == id);

    private static void Kill(BattleState state, int id) => Officer(state, id).Damage(Officer(state, id).Health);

    private static int[] Controlled(BattleState state) =>
        state.Officers.Where(o => o.IsPlayerControlled).Select(o => o.Id).ToArray();

    [Fact]
    public void PCH_003_when_the_controlled_officer_dies_control_moves_to_the_first_living_one_on_that_side()
    {
        var state = Battle();

        Kill(state, 1);
        Assert.Equal(new[] { 0 }, Controlled(state));
        Kill(state, 0);
        Assert.Equal(new[] { 2 }, Controlled(state));
    }

    [Fact]
    public void PCH_003_a_dead_officer_is_passed_over()
    {
        var state = Battle();

        Kill(state, 0);
        Assert.Equal(new[] { 1 }, Controlled(state));
        Kill(state, 1);
        Assert.Equal(new[] { 2 }, Controlled(state));
    }

    [Fact]
    public void PCH_003_the_ai_stops_running_the_officer_the_player_takes_over()
    {
        var state = Battle();
        state.Advance();
        var walked = Officer(state, 0).Position;
        Assert.NotEqual(At(0, 0), walked);

        Kill(state, 1);
        state.Advance();

        Assert.Equal(walked, Officer(state, 0).Position);
        Assert.True(state.ApplyCommand(new OfficerMoveCommand(0, default, false)).Accepted);
        Assert.False(state.ApplyCommand(new OfficerStopCommand(1)).Accepted);
    }

    [Fact]
    public void PCH_006_with_no_officer_left_none_is_controlled_and_third_person_commands_are_rejected()
    {
        var state = Battle();

        Kill(state, 0);
        Kill(state, 2);
        Kill(state, 1);

        // The enemy's Officer is not taken over.
        Assert.Empty(Controlled(state));
        foreach (var id in new[] { 0, 1, 2, 3 })
            foreach (var command in new IBattleCommand[]
            {
                new OfficerMoveCommand(id, default, false), new OfficerStopCommand(id),
                new OfficerAimCommand(id, default), new OfficerFireCommand(id),
            })
                Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Empty(state.Log);
    }

    [Fact]
    public void PCH_006_section_orders_still_work_with_no_officer_left()
    {
        var state = Battle();
        foreach (var id in new[] { 0, 1, 2 }) Kill(state, id);

        Assert.True(state.ApplyCommand(new MoveCommand(0, At(10, 60))).Accepted);
        state.Advance();

        Assert.NotEqual(At(0, 60), state.Sides[0].Brigades[0].Sections[0].Position);
    }

    [Fact]
    public void MUL_017_a_transfer_changes_the_hash_and_not_the_logged_setup()
    {
        var state = Battle();
        var log = BattleLogFile.Write(state);
        var before = state.ComputeHash();

        Kill(state, 1);

        Assert.NotEqual(before, state.ComputeHash());
        Assert.Equal(log, BattleLogFile.Write(state));
    }
}
