using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerTests
{
    // 10 steps a second: the Officer walks 1 m and sprints 2 m a step, and may fire every 10 steps. No spread.
    private const string Json =
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"officer\":\"officer-rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":100,\"officer-rifle\":100},\"P-CMD-06\":{\"rifle\":60,\"officer-rifle\":60}," +
        "\"P-CMD-07\":{\"rifle\":0,\"officer-rifle\":0},\"P-CMD-08\":0," +
        "\"P-CMD-11\":{\"rifle\":1,\"officer-rifle\":1},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":3,\"officer-rifle\":3}," +
        "\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200,\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":-1,\"casualty-health-percent\":2,\"friendly-destroyed\":-10,\"friendly-routed\":-5,\"enemy-destroyed\":5,\"officer-death\":-10,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":20,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":6}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static readonly FixedAngle East = default;
    private static readonly FixedAngle North = FixedAngle.FromDegrees(90);

    // Officer 0 is red's, at the origin; officer 1 is blue's, at blueOfficer. Both face east.
    private static BattleSetup Setup(FixedVector2? blueOfficer = null, SectionSetup[]? red = null, SectionSetup[]? blue = null,
        params CoverObject[] cover)
    {
        BrigadeSetup Brigade(SectionSetup[]? sections, FixedVector2 officer, int bystanderX) =>
            new(sections.OrBystander(bystanderX, -500), new BattleOfficerSetup("generic", officer, East, playerControlled: true));
        return new BattleSetup(
            new SideSetup("red", new[] { Brigade(red, At(0, 0), -500) }),
            new SideSetup("blue", new[] { Brigade(blue, blueOfficer ?? At(0, 400), 500) }),
            new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, cover));
    }

    private static BattleState Battle(BattleSetup? setup = null) =>
        new(BattleSettings.Parse(Json), 1, setup ?? Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static BattleOfficer Officer(BattleState state, int id) => state.Sides[id].Brigades[0].Officer;

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Steps(BattleState state, int count)
    {
        for (var i = 0; i < count; i++) state.Advance();
    }

    private static void Rejected(BattleState state, IBattleCommand command)
    {
        var before = state.ComputeHash();
        var logged = state.Log.Count;
        Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(before, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    private static void Near(FixedVector2 expected, FixedVector2 actual) =>
        Assert.InRange((actual - expected).Length.Raw, 0, 100);

    [Fact]
    public void PCH_009_move_aim_and_fire_are_commands_logged_with_their_step_and_replay()
    {
        var setup = Setup(blueOfficer: At(3, 20));
        var played = Battle(setup);
        var commands = new IBattleCommand[]
        {
            new OfficerMoveCommand(0, East, false), new OfficerStopCommand(0),
            new OfficerAimCommand(0, North), new OfficerFireCommand(0),
        };

        Steps(played, 2);
        Do(played, commands[0]);
        Steps(played, 3);
        Do(played, commands[1]);
        Do(played, commands[2]);
        Steps(played, 1);
        Do(played, commands[3]);

        Assert.Equal(new[] { 2, 5, 5, 6 }, played.Log.Select(e => e.Step));
        Assert.Equal(commands, played.Log.Select(e => e.Command));
        Near(At(3, 0), Officer(played, 0).Position);
        Assert.Equal(North, Officer(played, 0).Facing);
        Assert.Equal(Fixed.FromInt(3), Officer(played, 1).Health);

        var replayed = BattleState.Replay(played.Settings, 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules,
            played.Log, played.Step);
        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(Officer(played, 0).Position, Officer(replayed, 0).Position);
        Assert.Equal(Officer(played, 1).Health, Officer(replayed, 1).Health);
    }

    private static IBattleCommand[] Every(int id) => new IBattleCommand[]
    {
        new OfficerMoveCommand(id, East, true), new OfficerStopCommand(id),
        new OfficerAimCommand(id, North), new OfficerFireCommand(id),
    };

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void PCH_009_a_command_for_an_officer_who_does_not_exist_is_rejected_and_not_logged(int id)
    {
        var state = Battle();
        Assert.All(Every(id), c => Rejected(state, c));
    }

    [Fact]
    public void PCH_009_a_command_for_a_dead_officer_is_rejected_and_not_logged()
    {
        var state = Battle(Setup(blueOfficer: At(20, 0)));
        Do(state, new OfficerMoveCommand(1, North, false));
        Do(state, new OfficerFireCommand(0));
        Assert.False(Officer(state, 1).IsDead);
        Do(state, new OfficerStopCommand(1));
        Steps(state, 10);
        Officer(state, 1).Damage(Fixed.FromInt(3));

        Assert.True(Officer(state, 1).IsDead);
        Assert.All(Every(1), c => Rejected(state, c));
    }

    [Fact]
    public void HIE_012_shots_kill_an_officer_who_then_stops_no_more_shots_and_walks_no_further()
    {
        var state = Battle(Setup(blueOfficer: At(20, 0), blue: new[] { new SectionSetup("riflemen", 10, At(40, 0), East) })).HoldFire();
        Do(state, new OfficerFireCommand(0));
        Steps(state, 10);
        Do(state, new OfficerFireCommand(0));
        Assert.True(Officer(state, 1).IsDead);
        Assert.Equal(Fixed.Zero, Officer(state, 1).Health);

        Steps(state, 10);
        Do(state, new OfficerFireCommand(0));
        Assert.Equal(ShotHitKind.Unit, Assert.Single(state.Shots).Kind);
        Assert.Equal(At(20, 0), Officer(state, 1).Position);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HIE_012_the_officers_shot_is_resolved_by_the_same_geometry_as_a_sections(bool covered)
    {
        var cover = covered ? new[] { new CoverObject(At(8, -2), At(10, 2)) } : Array.Empty<CoverObject>();
        var target = new[] { new SectionSetup("riflemen", 2, At(20, 0), East) };
        var officer = Battle(Setup(blue: target, cover: cover));
        // A one-Unit Section at the same place as the Officer; the Officer is moved out of its way.
        var setup = Setup(red: new[] { new SectionSetup("riflemen", 2, At(0, 0), East) }, blue: target, cover: cover);
        var section = Battle(setup).HoldFire().HoldStill();
        officer.HoldFire();
        Do(section, new OfficerMoveCommand(0, North, false));
        Steps(section, 5);

        Do(officer, new OfficerFireCommand(0));
        section.Ready(0);
        Do(section, new FireCommand(0, At(20, 0)));
        var mine = Assert.Single(officer.Shots);
        var theirs = Assert.Single(section.Shots);

        Assert.Equal(covered ? ShotHitKind.Cover : ShotHitKind.Unit, mine.Kind);
        Assert.Equal((theirs.Kind, theirs.Origin, theirs.Direction, theirs.End, theirs.Damage),
            (mine.Kind, mine.Origin, mine.Direction, mine.End, mine.Damage));
        Assert.Equal(0, mine.ShooterOfficerId);
        Assert.Equal(-1, mine.ShooterSectionId);
        Assert.Equal(section.Sides[1].Brigades[0].Sections[0].Health, officer.Sides[1].Brigades[0].Sections[0].Health);
    }

    [Fact]
    public void CMD_022_the_officers_rifle_fires_no_faster_than_its_rate()
    {
        var state = Battle();
        Do(state, new OfficerFireCommand(0));
        Steps(state, 9);
        Rejected(state, new OfficerFireCommand(0));
        Steps(state, 1);
        Do(state, new OfficerFireCommand(0));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void CMD_024_an_officer_walks_or_with_sprint_on_the_move_moves_at_its_sprint_speed(bool sprint, int metres)
    {
        var state = Battle();
        Do(state, new OfficerMoveCommand(0, North, sprint));
        Steps(state, 3);
        Near(At(0, metres), Officer(state, 0).Position);
    }

    [Fact]
    public void CMD_024_a_sprinting_officer_does_not_fire_and_may_once_it_walks()
    {
        var state = Battle();
        Do(state, new OfficerMoveCommand(0, North, true));
        Rejected(state, new OfficerFireCommand(0));
        Assert.Empty(state.Shots);

        Do(state, new OfficerMoveCommand(0, North, false));
        Do(state, new OfficerFireCommand(0));
    }

    [Fact]
    public void CMD_005_an_officer_does_not_walk_off_the_map()
    {
        var state = Battle(Setup(blueOfficer: At(0, 499)));
        Do(state, new OfficerMoveCommand(1, North, true));
        Steps(state, 3);
        Assert.Equal(Fixed.FromInt(500), Officer(state, 1).Position.Y);
    }

    [Fact]
    public void DLV_014_officer_values_come_from_data_by_parameter_id_with_no_default()
    {
        var shipped = BattleSettings.LoadShipped();
        Assert.True(shipped.Weapon("officer").Range > 0);
        Assert.True(shipped.SprintSpeed("officer") > shipped.WalkSpeed("officer"));
        Assert.True(shipped.OfficerHealth > 0);
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"P-HIE-02\"", "\"other\"")));
        foreach (var value in new[] { ",\"officer\":2000", ",\"officer\":1000", ",\"officer\":\"officer-rifle\"" })
            Assert.ThrowsAny<FormatException>(() => Battle2(Json.Replace(value, "")));
    }

    private static BattleState Battle2(string json) =>
        new(BattleSettings.Parse(json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
}
