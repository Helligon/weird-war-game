using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerAiTests
{
    // 10 steps a second: an Officer walks 1 m a step. Its rifle fires every 10 steps with no spread;
    // the AI waits twice that, so 20 steps.
    private static readonly string Json = "{" + TestWeapons.Json("riflemen") +
        "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}";

    private static string With(string value, string changed)
    {
        Assert.Contains(value, Json);
        return Json.Replace(value, changed);
    }

    private static readonly string NoStray = With("\"P-CMD-07\":{\"gun\":10}", "\"P-CMD-07\":{\"gun\":0}")
        .Replace("\"P-CMD-08\":10", "\"P-CMD-08\":0");

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static SectionSetup Riflemen(int x, int y) => new("riflemen", 10, At(x, y), default);

    // Officer 0 is red's, uncontrolled unless asked; Officer 1 is blue's, far off and the player's, so it stays out of the way.
    private static BattleSetup Setup(SectionSetup[]? red = null, SectionSetup[]? blue = null, bool player = false) => new(
        new SideSetup("red", new[] { new BrigadeSetup(red ?? Array.Empty<SectionSetup>(),
            new BattleOfficerSetup("generic", At(0, 0), default, player)) }),
        new SideSetup("blue", new[] { new BrigadeSetup(blue ?? Array.Empty<SectionSetup>(),
            new BattleOfficerSetup("generic", At(400, 400), default, true)) }),
        new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East));

    // Sections neither move nor fire, to look at the Officer alone.
    private static BattleState Battle(BattleSetup setup, string? json = null) =>
        new BattleState(BattleSettings.Parse(json ?? Json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules)
            .HoldFire().HoldStill();

    private static BattleOfficer Officer(BattleState state, int side = 0) => state.Sides[side].Brigades[0].Officer;

    private static List<(int Step, BattleShot Shot)> Run(BattleState state, int steps)
    {
        var shots = new List<(int, BattleShot)>();
        for (var i = 0; i < steps; i++)
        {
            state.Advance();
            shots.AddRange(state.Shots.Where(s => s.ShooterOfficerId == 0).Select(s => (state.Step, s)));
        }
        return shots;
    }

    private static void Near(FixedVector2 expected, FixedVector2 actual) =>
        Assert.InRange((actual - expected).Length.Raw, 0, 200);

    [Fact]
    public void DAI_005_an_uncontrolled_officer_keeps_P_DAI_02_in_front_of_the_nearest_friendly_section()
    {
        var state = Battle(Setup(red: new[] { Riflemen(0, 60), Riflemen(30, 0) }, blue: new[] { Riflemen(300, 0) }));

        Run(state, 1);
        Near(At(1, 0), Officer(state).Position);
        Run(state, 50);

        Near(At(36, 0), Officer(state).Position);
    }

    [Fact]
    public void DAI_005_with_the_nearest_friendly_section_gone_it_goes_to_the_next()
    {
        var state = Battle(Setup(red: new[] { Riflemen(10, 0), Riflemen(0, 30) }, blue: new[] { Riflemen(0, 300) }), NoStray).HoldFire();
        var sections = state.Sides[0].Brigades[0].Sections;

        sections[0].Damage(sections[0].Health);
        Run(state, 50);
        Near(At(0, 36), Officer(state).Position);

        // "With none it stays" cannot happen in a running battle: a side with no Section has lost (VIC-001).
        Assert.Null(state.Report);
    }

    [Fact]
    public void DAI_005_with_no_enemy_left_an_uncontrolled_officer_moves_to_the_nearest_cover()
    {
        var setup = Setup();
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East,
            new CoverObject(At(10, -1), At(12, 1)));
        var state = Battle(new BattleSetup(setup.Sides[0], setup.Sides[1], map));
        // The battle takes no step once the last enemy is gone (VIC-001), so ask for the Protect steps directly.
        for (var i = 0; i < 30; i++)
            Officer(state).Follow(At(-20, 0), Fixed.FromInt(6), Array.Empty<FixedVector2>(), Fixed.FromInt(3));

        Assert.Equal(At(7, 0), Officer(state).Position); // P-CMD-04 from it
    }

    [Fact]
    public void DAI_005_an_uncontrolled_officer_faces_and_fires_at_the_nearest_enemy_in_reach()
    {
        var state = Battle(Setup(new[] { Riflemen(-6, 0) }, new[] { Riflemen(0, 40), Riflemen(-30, 0) }), NoStray);

        var shot = Assert.Single(Run(state, 1)).Shot;

        Assert.Same(state.Sides[1].Brigades[0].Sections[1], shot.Section);
        Assert.Equal(FixedAngle.FromDegrees(180), Officer(state).Facing);
    }

    [Fact]
    public void DAI_005_an_uncontrolled_officer_does_not_fire_at_enemies_out_of_reach()
    {
        var state = Battle(Setup(new[] { Riflemen(-6, 0) }, new[] { Riflemen(60, 0) }));

        Assert.Empty(Run(state, 40));
        Assert.Null(state.Report);
    }

    [Fact]
    public void DAI_005_a_dead_uncontrolled_officer_neither_walks_nor_fires()
    {
        var state = Battle(Setup(red: new[] { Riflemen(0, 30) }, blue: new[] { Riflemen(20, 0) }));
        Officer(state).Damage(Officer(state).Health);

        Assert.Empty(Run(state, 10));
        Assert.Equal(At(0, 0), Officer(state).Position);
    }

    [Fact]
    public void DAI_005_the_ai_does_not_move_or_fire_the_players_officer()
    {
        var state = Battle(Setup(red: new[] { Riflemen(0, 30) }, blue: new[] { Riflemen(20, 0) }, player: true));

        Assert.True(Officer(state).IsPlayerControlled);
        Assert.Empty(Run(state, 40));
        Assert.Equal(At(0, 0), Officer(state).Position);
        Assert.Equal(default, Officer(state).Facing);
    }

    [Fact]
    public void DAI_005_third_person_commands_for_an_uncontrolled_officer_are_rejected_and_not_logged()
    {
        var state = Battle(Setup());
        var before = state.ComputeHash();

        foreach (var command in new IBattleCommand[]
        {
            new OfficerMoveCommand(0, default, false), new OfficerStopCommand(0),
            new OfficerAimCommand(0, FixedAngle.FromDegrees(90)), new OfficerFireCommand(0),
        })
            Assert.False(state.ApplyCommand(command).Accepted);

        Assert.Empty(state.Log);
        Assert.Equal(before, state.ComputeHash());
    }

    // The player fires at every chance; the AI Officer stands in the same place facing the same enemy.
    [Theory]
    [InlineData("\"P-DAI-03\":2", 20)]
    [InlineData("\"P-DAI-03\":1", 20)]
    [InlineData("\"P-DAI-03\":3", 30)]
    public void DAI_007_PCH_014_the_ai_officer_fires_less_often_than_the_player_can(string interval, int steps)
    {
        var json = With("\"P-DAI-03\":2", interval);
        // Nothing but the Officers fire.
        var blue = new[] { Riflemen(40, 0) };
        // VIC-001: red needs a Section, placed so that the Officer is already where it protects it from.
        var red = new[] { Riflemen(-6, 0) };
        var ai = Battle(Setup(red, blue), json);
        var player = Battle(Setup(red, blue, player: true), json);

        var aiSteps = Run(ai, 61).Select(s => s.Step).ToList();
        var playerShots = Enumerable.Range(0, 61).Count(_ =>
        {
            var fired = player.ApplyCommand(new OfficerFireCommand(0)).Accepted;
            player.Advance();
            return fired;
        });

        Assert.Equal(Enumerable.Range(0, aiSteps.Count).Select(i => 1 + i * steps), aiSteps);
        Assert.True(playerShots > aiSteps.Count);
    }

    [Fact]
    public void DAI_007_PCH_014_the_ai_officers_shots_stray_wider_than_the_players()
    {
        var json = NoStray.Replace("\"P-DAI-05\":30", "\"P-DAI-05\":100");
        var blue = new[] { new SectionSetup("riflemen", 2, At(40, 0), default) };
        var red = new[] { Riflemen(-6, 0) };
        var ai = Battle(Setup(red, blue), json);
        var player = Battle(Setup(red, blue, player: true), json);

        // Aimed at where the one Unit stands, whether or not it is still there to be hit.
        var shot = Assert.Single(Run(ai, 1)).Shot;
        Assert.True(player.ApplyCommand(new OfficerFireCommand(0)).Accepted);

        Assert.Equal(default, Assert.Single(player.Shots).Direction);
        Assert.NotEqual(default, shot.Direction);
        var stray = Math.Abs((long)unchecked((int)shot.Direction.Raw));
        Assert.InRange(stray, 1, FixedAngle.FromDegrees(10).Raw);
    }

    [Fact]
    public void CMD_023_an_ai_officer_walking_to_its_section_has_the_moving_spread_too()
    {
        // No spread but the moving spread: P-DAI-05 is the smallest it may be, a tenth of a degree.
        var json = NoStray.Replace("\"P-DAI-05\":30", "\"P-DAI-05\":1").Replace("\"P-CMD-08\":0", "\"P-CMD-08\":200");
        var state = Battle(Setup(red: new[] { Riflemen(0, -100) }, blue: new[] { Riflemen(40, 0) }), json);

        var shot = Assert.Single(Run(state, 1)).Shot;

        var toTarget = state.Sides[1].Brigades[0].Sections[0].Position - Officer(state).Position;
        var off = Math.Abs((long)unchecked((int)(shot.Direction.Raw - FixedAngle.Atan2(toTarget.Y, toTarget.X).Raw)));
        Assert.True(off > FixedAngle.FromDegrees(1).Raw);
    }

    [Theory]
    [InlineData("\"P-DAI-02\":6,", "")]
    [InlineData("\"P-DAI-03\":2,", "")]
    [InlineData("\"P-DAI-05\":30,", "")]
    [InlineData("\"P-DAI-06\":200,", "")]
    [InlineData("\"P-DAI-05\":30,", "\"P-DAI-05\":0,")]
    [InlineData("\"P-DAI-06\":200,", "\"P-DAI-06\":100,")]
    public void DLV_014_DAI_007_ai_officer_values_have_no_default_and_must_make_it_weaker(string value, string wrong)
    {
        Assert.Throws<FormatException>(() => BattleSettings.Parse(With(value, wrong)));
    }

    [Fact]
    public void DLV_014_the_shipped_data_holds_the_ai_officer_values()
    {
        var shipped = BattleSettings.LoadShipped();

        Assert.Equal(Fixed.FromInt(6), shipped.OfficerProtectDistance);
        Assert.Equal(2, shipped.OfficerAiFiringSeconds);
        Assert.True(shipped.OfficerAiSpread > 0);
        Assert.True(shipped.OfficerAiIntervalPercent > 100);
    }

    // No commands and no steps: only the value or the setup differs.
    [Theory]
    [InlineData("\"P-DAI-02\":6", "\"P-DAI-02\":7")]
    [InlineData("\"P-DAI-03\":2", "\"P-DAI-03\":3")]
    [InlineData("\"P-DAI-05\":30", "\"P-DAI-05\":31")]
    [InlineData("\"P-DAI-06\":200", "\"P-DAI-06\":201")]
    public void MUL_017_the_ai_officer_values_are_in_the_hash_and_the_data_version(string value, string changed)
    {
        var one = Battle(Setup());
        var other = Battle(Setup(), With(value, changed));

        Assert.NotEqual(one.ComputeHash(), other.ComputeHash());
        var refused = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(BattleLogFile.Write(one),
            BattleSettings.Parse(With(value, changed)), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));
        Assert.Equal(BattleLogError.DataMismatch, refused.Error);
    }

    [Fact]
    public void MUL_017_who_the_player_controls_is_in_the_hash()
    {
        Assert.NotEqual(Battle(Setup()).ComputeHash(), Battle(Setup(player: true)).ComputeHash());
    }

    [Fact]
    public void MUL_015_a_battle_with_an_uncontrolled_officer_replays_from_its_log()
    {
        // The far Sections keep the battle running for all the steps (VIC-001).
        var setup = Setup(red: new[] { Riflemen(0, 30), Riflemen(-500, 500) }, blue: new[] { Riflemen(40, 20), Riflemen(500, -500) });
        var played = new BattleState(BattleSettings.Parse(Json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        Assert.NotEmpty(Run(played, 60));
        Assert.Null(played.Report);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(played), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
        Assert.False(Officer(replayed).IsPlayerControlled);
        Assert.True(Officer(replayed, 1).IsPlayerControlled);
    }
}
