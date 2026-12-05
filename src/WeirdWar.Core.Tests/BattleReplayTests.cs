using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleReplayTests
{
    // Pinned (MUL-017): Linux CI and a Mac must both reach it. A deliberate change to the rules, the hashed text or
    // section-types.json moves it; anything else that does is a divergence.
    private const string PinnedHash = "98cb4fdfc048f47dbc0a0f8304961f1eb807b0995bd85e102f80155fa3cf32de";

    private const int EndStep = 120;

    private const ulong Seed = 20261204;

    // Test values, so tuning battle.json does not move the pinned hash. Odd speeds and spreads make the rounding work.
    private const string Json =
        "{\"stepsPerSecond\":30,\"P-CMD-01\":3,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":1700,\"heavy-infantry\":1100,\"field-gun\":700,\"officer\":1900}," +
        "\"P-CMD-10\":{\"riflemen\":700,\"heavy-infantry\":500,\"field-gun\":300,\"officer\":900}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"heavy-infantry\":\"mg\",\"field-gun\":\"gun\",\"officer\":\"pistol\"}," +
        "\"P-CMD-05\":{\"rifle\":60,\"mg\":50,\"gun\":120,\"pistol\":60}," +
        "\"P-CMD-06\":{\"rifle\":90,\"mg\":240,\"gun\":40,\"pistol\":120}," +
        "\"P-CMD-07\":{\"rifle\":17,\"mg\":43,\"gun\":11,\"pistol\":13},\"P-CMD-08\":29," +
        "\"P-CMD-11\":{\"rifle\":1,\"mg\":2,\"gun\":1,\"pistol\":1},\"P-CMD-12\":70," +
        "\"P-CMD-13\":{\"rifle\":1,\"mg\":1,\"gun\":3,\"pistol\":1},\"P-CMD-14\":170,\"P-CMD-15\":600,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200," +
        "\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":-1,\"casualty-health-percent\":2,\"friendly-destroyed\":-10,\"friendly-routed\":-5,\"enemy-destroyed\":5,\"officer-death\":-10,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":20,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":30}}";

    private static BattleSettings Settings(string json = Json) => BattleSettings.Parse(json);

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static SectionSetup Section(string type, int x, int y, int facing) =>
        new(type, SectionTypeTable.LoadShipped().Get(type).MaxUnits * SectionTypeTable.LoadShipped().Get(type).HealthPerUnit,
            At(x, y), FixedAngle.FromDegrees(facing));

    // Sections 0 to 2 and Officers 0 and 1 are red; Sections 3 to 5 and Officers 2 and 3 are blue. Officer 3 is
    // the AI's, so that the pinned hash covers it (DAI-005).
    private static BattleSetup Setup()
    {
        var map = new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East, 50, Array.Empty<DefenceArea>(),
            new CoverObject(At(-6, -8), At(-4, -2)), new CoverObject(At(5, 6), At(8, 9)),
            new CoverObject(At(22, -2), At(23, 12), CoverHeight.Low));
        return new BattleSetup(
            new SideSetup("red", new[]
            {
                new BrigadeSetup(
                    new[] { Section("riflemen", -25, -10, 0), Section("heavy-infantry", -25, 5, 0), Section("field-gun", -40, 0, 0) },
                    new BattleOfficerSetup("generic", At(-20, 14), default)),
                // A second Officer, so that red has a choice to make (PCH-002).
                new BrigadeSetup(Array.Empty<SectionSetup>(), new BattleOfficerSetup("generic", At(-30, 40), default)),
            }, playerChooses: true),
            new SideSetup("blue", new[]
            {
                new BrigadeSetup(
                    new[] { Section("riflemen", 25, -10, 180), Section("heavy-infantry", 25, 5, 180), Section("riflemen", 38, 12, 180) },
                    new BattleOfficerSetup("generic", At(20, 14), FixedAngle.FromDegrees(180), playerControlled: true), new DefenderBonus(10, 10)),
                new BrigadeSetup(Array.Empty<SectionSetup>(),
                    new BattleOfficerSetup("generic", At(15, 25), FixedAngle.FromDegrees(180))),
            }),
            map);
    }

    // Every command of the battle so far, at the step it is given (MUL-015).
    private static readonly (int Step, IBattleCommand Command)[] Script =
    {
        (0, new ChooseOfficerCommand(0)),
        (0, new PlaceSectionCommand(2, At(-65, 2))),
        (0, new FinishDeployingCommand(0)),
        (0, new FinishDeployingCommand(1)),
        (0, new MoveCommand(0, At(-11, -7), At(-3, -1))),
        (0, new MoveCommand(3, true, At(12, -3))),
        (0, new TargetCommand(1, 4)),
        (0, new TargetGroundCommand(2, At(22, 0), Fixed.FromInt(9))),
        (0, new ProtectCommand(5, 3)),
        (0, new OfficerMoveCommand(0, FixedAngle.FromDegrees(-13), true)),
        (0, new OfficerAimCommand(2, FixedAngle.FromDegrees(180))),
        (5, new OfficerFireCommand(2)),
        (10, new StopCommand(0)),
        (20, new OfficerStopCommand(0)),
        (21, new OfficerAimCommand(0, FixedAngle.FromDegrees(-11))),
        (22, new OfficerFireCommand(0)),
        (30, new MoveCommand(4, At(6, 11))),
        (40, new OfficerMoveCommand(2, FixedAngle.FromDegrees(217), false)),
        (45, new ClearWaypointsCommand(4)),
        // Not before the first step (DEP-001), and once Section 4 stands still and has reloaded (DAI-006).
        (45, new FireCommand(4, At(-25, 5))),
        (90, new FallBackCommand(1)),
        (100, new OfficerFireCommand(2)),
        // Red's other Officer, which no player has (CMD-018).
        (101, new OfficerWaypointsCommand(1, true, At(-20, 30), At(-10, 30))),
        (102, new OfficerHoldCommand(1)),
        (105, new OfficerClearWaypointsCommand(1)),
        (106, new OfficerFallBackCommand(1)),
        (107, new OfficerTargetCommand(1, 4)),
        (108, new OfficerTargetGroundCommand(1, At(0, 30), Fixed.FromInt(2))),
        (109, new OfficerProtectCommand(1, 0)),
        // The player's Officer is given to the AI and taken back (CMD-004).
        (110, new OfficerHandOverCommand(2)),
        (115, new OfficerTakeBackCommand(2)),
    };

    private static BattleState Run()
    {
        var state = new BattleState(Settings(), Seed, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        foreach (var (step, command) in Script)
        {
            while (state.Step < step) state.Advance();
            var result = state.ApplyCommand(command);
            Assert.True(result.Accepted, "step " + step + " " + command.Canonical + ": " + result.Reason);
        }
        while (state.Step < EndStep) state.Advance();
        return state;
    }

    private static BattleState Load(string log, string json = Json) =>
        BattleLogFile.Replay(log, Settings(json), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static void Refused(BattleLogError error, string log, string json = Json) =>
        Assert.Equal(error, Assert.Throws<BattleLogException>(() => Load(log, json)).Error);

    [Fact]
    public void MUL_017_the_scripted_battle_reaches_the_pinned_hash()
    {
        Assert.Equal(PinnedHash, Run().ComputeHash());
    }

    // So the pinned hash is known to depend on movement, firing, damage, Officers and targeting.
    [Fact]
    public void MUL_017_the_scripted_battle_moves_fires_damages_and_uses_every_command()
    {
        var commands = typeof(IBattleCommand).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IBattleCommand).IsAssignableFrom(t));
        Assert.Empty(commands.Except(Script.Select(s => s.Command.GetType())));

        var state = new BattleState(Settings(), Seed, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        var shots = new List<BattleShot>();
        var followed = false;
        foreach (var step in Enumerable.Range(0, EndStep))
        {
            foreach (var (_, command) in Script.Where(s => s.Step == step)) Assert.True(state.ApplyCommand(command).Accepted);
            // A command's shots are cleared by the next step.
            shots.AddRange(state.Shots.Where(s => s.ShooterOfficerId >= 0));
            state.Advance();
            shots.AddRange(state.Shots);
            followed |= state.Sections.Any(s => s.IsFollowing);
        }

        Assert.True(followed);
        foreach (var id in new[] { 1, 2 }) Assert.Contains(shots, s => s.ShooterSectionId == id); // Target and Target ground
        foreach (var id in new[] { 0, 2, 3 }) Assert.Contains(shots, s => s.ShooterOfficerId == id);
        Assert.NotEqual(At(15, 25), state.Officers.Single(o => o.Id == 3).Position);
        Assert.Contains(shots, s => s.Kind == ShotHitKind.Cover);
        Assert.Contains(shots, s => s.Kind == ShotHitKind.Unit);
        Assert.Contains(shots, s => s.Kind == ShotHitKind.Officer);
        Assert.Contains(shots, s => s.LowCoverDefence > Fixed.Zero);
        Assert.Contains(state.Sections, s => s.Health < s.MaxHealth);
        Assert.NotEqual(At(-25, -10), state.Sections.First().Position);
    }

    [Fact]
    public void MUL_015_the_written_log_alone_replays_to_the_same_hash()
    {
        var played = Run();
        var log = BattleLogFile.Write(played);

        var replayed = Load(log);

        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(EndStep, replayed.Step);
        Assert.Equal(log, BattleLogFile.Write(replayed));
    }

    [Fact]
    public void MUL_015_the_log_header_holds_the_seed_the_map_and_the_data_version()
    {
        var header = Assert.IsType<Dictionary<string, object?>>(
            WeirdWar.Core.Serialization.Json.Parse(BattleLogFile.Write(Run())));

        Assert.Equal("20261204", header["seed"]);
        Assert.IsType<Dictionary<string, object?>>(header["map"]);
        Assert.Equal(64, Assert.IsType<string>(header["dataVersion"]).Length);
    }

    [Theory]
    [InlineData("\"stepsPerSecond\":30", "\"stepsPerSecond\":31")]
    [InlineData("\"riflemen\":700", "\"riflemen\":701")]
    [InlineData("\"gun\":3", "\"gun\":4")]
    [InlineData("\"officer\":30", "\"officer\":31")]
    public void MUL_015_a_log_made_with_other_battle_values_is_refused(string value, string changed)
    {
        Refused(BattleLogError.DataMismatch, BattleLogFile.Write(Run()), Json.Replace(value, changed));
    }

    [Fact]
    public void MUL_015_a_log_whose_data_version_differs_is_refused()
    {
        var log = BattleLogFile.Write(Run());
        var header = (Dictionary<string, object?>)WeirdWar.Core.Serialization.Json.Parse(log)!;
        header["dataVersion"] = new string('0', 64);

        Refused(BattleLogError.DataMismatch, WeirdWar.Core.Serialization.Json.Write(header));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    public void MUL_015_text_that_is_not_a_battle_log_is_refused(string text)
    {
        Refused(BattleLogError.Malformed, text);
    }

    [Theory]
    [InlineData("\"stop 0\"", "\"charge 0\"")]
    [InlineData("\"stop 0\"", "\"stop 0 now\"")]
    [InlineData("\"stop 0\"", "\"stop\"")]
    public void MUL_015_a_log_with_an_unreadable_command_is_refused(string command, string changed)
    {
        Refused(BattleLogError.Malformed, BattleLogFile.Write(Run()).Replace(command, changed));
    }

    [Fact]
    public void MUL_015_a_log_whose_command_is_rejected_on_replay_is_refused()
    {
        Refused(BattleLogError.ReplayDiverged, BattleLogFile.Write(Run()).Replace("\"stop 0\"", "\"stop 99\""));
    }
}
