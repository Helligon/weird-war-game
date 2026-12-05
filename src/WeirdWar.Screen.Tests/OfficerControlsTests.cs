using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class OfficerControlsTests
{
    private const double Frame = 1.0 / 60;

    private static (SkirmishSession Session, OfficerControls Controls) Start()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        Assert.True(session.Choose(Own(session).Id));
        return (session, new OfficerControls(session, new ThirdPersonSettings()));
    }

    private static BattleOfficer Own(SkirmishSession session) => session.State.Sides[session.OwnSide].Brigades[0].Officer;

    private static IReadOnlyList<IBattleCommand> Settle(SkirmishSession session, OfficerControls controls,
        OfficerInput input) =>
        Enumerable.Range(0, 240).SelectMany(_ =>
        {
            var sent = controls.Update(input, Frame);
            session.Elapse(Frame);
            return sent;
        }).ToList();

    private static int Degrees(FixedAngle angle) => (int)Math.Round(angle.Raw * 360.0 / 4294967296.0) % 360;

    [Theory]
    [InlineData(true, false, false, false, 0)]
    [InlineData(false, true, false, false, 180)]
    [InlineData(false, false, true, false, 90)]
    [InlineData(false, false, false, true, 270)]
    [InlineData(true, false, true, false, 45)]
    [InlineData(false, true, false, true, 225)]
    public void PCH_010_held_keys_send_one_move_relative_to_the_aim_and_releasing_them_one_stop(
        bool forward, bool back, bool left, bool right, int turn)
    {
        var (session, controls) = Start();
        // Turn off east first, so the heading is seen to follow the aim.
        controls.Update(new OfficerInput { LookX = -200 }, Frame);
        Settle(session, controls, default);
        var aim = Degrees(Own(session).Facing);
        Assert.NotEqual(0, aim);
        var held = new OfficerInput { Forward = forward, Back = back, Left = left, Right = right };

        var sent = Settle(session, controls, held);

        var move = Assert.IsType<OfficerMoveCommand>(Assert.Single(sent));
        Assert.Equal((aim + turn) % 360, Degrees(move.Heading));
        Assert.False(move.Sprint);
        Assert.IsType<OfficerStopCommand>(Assert.Single(Settle(session, controls, default)));
        Assert.Null(Own(session).Heading);
    }

    [Fact]
    public void CMD_024_sprint_is_a_mode_of_the_move()
    {
        var (session, controls) = Start();
        controls.Update(new OfficerInput { Forward = true }, Frame);
        session.Elapse(0.04);

        var sprint = controls.Update(new OfficerInput { Forward = true, Sprint = true }, Frame);

        Assert.True(Assert.IsType<OfficerMoveCommand>(Assert.Single(sprint)).Sprint);
        Assert.True(Own(session).IsSprinting);
        Assert.Empty(controls.Update(new OfficerInput { Forward = true, Sprint = true }, Frame));
    }

    [Fact]
    public void PCH_010_opposite_keys_and_sprint_alone_send_nothing()
    {
        var (session, controls) = Start();

        Assert.Empty(Settle(session, controls, new OfficerInput { Forward = true, Back = true, Sprint = true }));
        Assert.Empty(Settle(session, controls, new OfficerInput { Sprint = true }));
    }

    [Fact]
    public void PCH_010_the_mouse_moved_sideways_turns_the_Officer_and_right_is_clockwise()
    {
        var (session, controls) = Start();

        var sent = controls.Update(new OfficerInput { LookX = 100 }, Frame).Concat(Settle(session, controls, default)).ToList();

        Assert.NotEmpty(sent);
        Assert.All(sent, c => Assert.IsType<OfficerAimCommand>(c));
        var expected = 360 - (int)Math.Round(100 * new ThirdPersonSettings().DegreesPerPixel);
        Assert.Equal(expected, Degrees(Own(session).Facing));
        Assert.Empty(Settle(session, controls, default));
    }

    [Fact]
    public void PCH_010_a_click_sends_one_fire_command()
    {
        var (session, controls) = Start();

        var sent = controls.Update(new OfficerInput { Click = true }, Frame);

        Assert.IsType<OfficerFireCommand>(Assert.Single(sent));
        Assert.Single(session.State.Shots);
        Assert.Empty(Settle(session, controls, default));
    }

    [Fact]
    public void PCH_012_the_shot_goes_where_the_eased_camera_points()
    {
        var (session, controls) = Start();
        controls.Update(new OfficerInput { LookX = 400 }, Frame);
        controls.Update(default, Frame);
        session.Elapse(0.04);

        controls.Update(new OfficerInput { Click = true }, Frame);

        var shot = Assert.Single(session.State.Shots);
        Assert.Equal(controls.Aim, Own(session).Facing);
        Assert.NotEqual(0u, shot.Direction.Raw);
        Assert.NotEqual(360 - (int)Math.Round(400 * new ThirdPersonSettings().DegreesPerPixel), Degrees(controls.Aim));
    }

    [Fact]
    public void PCH_010_Esc_frees_the_mouse_and_a_click_takes_it_back_without_firing()
    {
        var (session, controls) = Start();
        controls.Update(new OfficerInput { Forward = true }, Frame);
        session.Elapse(0.1);

        var freed = controls.Update(new OfficerInput { Forward = true, Free = true }, Frame);

        Assert.False(controls.Captured);
        Assert.IsType<OfficerStopCommand>(Assert.Single(freed));
        Assert.Empty(controls.Update(new OfficerInput { Forward = true, LookX = 50 }, Frame));
        Assert.Empty(controls.Update(new OfficerInput { Click = true }, Frame));
        Assert.True(controls.Captured);
        Assert.Empty(session.State.Shots);
    }

    [Fact]
    public void PCH_010_Esc_drops_a_click_still_waiting_for_the_aim()
    {
        var (session, controls) = Start();
        controls.Update(new OfficerInput { LookX = 400 }, Frame);
        Assert.Empty(controls.Update(new OfficerInput { Click = true }, Frame));

        controls.Update(new OfficerInput { Free = true }, Frame);
        var sent = Settle(session, controls, default);

        Assert.DoesNotContain(sent, c => c is OfficerFireCommand);
        Assert.Empty(session.State.Shots);
    }

    [Fact]
    public void PCH_012_a_sudden_turn_speeds_up_slows_down_and_does_not_overshoot()
    {
        var turn = new EasedTurn(0.12);
        turn.Target = 0.25;
        var steps = new List<double>();
        for (var i = 0; i < 120; i++)
        {
            var before = turn.Current;
            turn.Advance(Frame);
            steps.Add(turn.Current - before);
            Assert.True(turn.Current <= 0.25);
        }

        var fastest = steps.IndexOf(steps.Max());
        Assert.True(fastest > 0);
        Assert.True(steps[0] < steps[fastest]);
        Assert.True(steps[fastest + 10] < steps[fastest]);
        Assert.All(steps, step => Assert.True(step >= 0));
        Assert.Equal(0.25, turn.Current);
    }

    [Fact]
    public void PCH_012_the_turn_does_not_depend_on_the_frame_rate()
    {
        var slow = new EasedTurn(0.12) { Target = 0.25 };
        var fast = new EasedTurn(0.12) { Target = 0.25 };

        for (var i = 0; i < 6; i++) slow.Advance(1.0 / 30);
        for (var i = 0; i < 48; i++) fast.Advance(1.0 / 240);

        Assert.Equal(slow.Current, fast.Current, 9);
        Assert.InRange(slow.Current, 0.01, 0.249);
    }

    [Fact]
    public void PCH_012_a_target_pulled_back_during_a_turn_is_not_overshot()
    {
        var turn = new EasedTurn(0.12) { Target = 0.5 };
        for (var i = 0; i < 6; i++) turn.Advance(Frame);
        var target = turn.Current + 0.001;
        turn.Target = target;

        for (var i = 0; i < 120; i++)
        {
            turn.Advance(Frame);
            Assert.True(turn.Current <= target);
        }
        Assert.Equal(target, turn.Current);
    }

    [Fact]
    public void PCH_001_the_camera_sits_behind_and_above_the_players_Officer()
    {
        var (session, controls) = Start();
        var officer = Own(session);
        var settings = new ThirdPersonSettings();

        var camera = controls.Camera!.Value;

        Assert.Same(officer, controls.Officer);
        Assert.Equal(SkirmishSession.Metres(officer.Position.X) - settings.Distance, camera.X, 3);
        Assert.Equal(SkirmishSession.Metres(officer.Position.Y), camera.Y, 3);
        Assert.Equal(settings.Height, camera.Height);
        Assert.True(camera.LookX > SkirmishSession.Metres(officer.Position.X));
    }

    [Fact]
    public void PCH_004_input_changes_only_the_players_Officer()
    {
        var (session, controls) = Start();
        var untouched = SkirmishSession.Load(SkirmishSession.Start);
        Assert.True(untouched.Choose(Own(untouched).Id));

        var sent = Settle(session, controls, new OfficerInput { Forward = true, LookX = 3, Click = true });
        session.Elapse(1);
        // As long as the settling took, in the same slices.
        for (var i = 0; i < 240; i++) untouched.Elapse(Frame);
        untouched.Elapse(1);

        Assert.All(sent, c => Assert.Equal(Own(session).Id, Assert.IsAssignableFrom<OfficerCommand>(c).OfficerId));
        // Apart from the Officer's, the log holds only what the AI did anyway.
        Assert.Equal(untouched.State.Log.Select(e => e.Command.Canonical),
            session.State.Log.Where(e => e.Command is not OfficerCommand).Select(e => e.Command.Canonical));
        Assert.NotEqual(Own(untouched).Position, Own(session).Position);
        var theirs = untouched.State.Sides.SelectMany(s => s.Brigades).SelectMany(b => b.Sections).SelectMany(s => s.UnitPositions);
        var ours = session.State.Sides.SelectMany(s => s.Brigades).SelectMany(b => b.Sections).SelectMany(s => s.UnitPositions);
        Assert.Equal(theirs, ours);
    }

    [Fact]
    public void PCH_001_when_control_passes_the_camera_and_input_follow_the_new_Officer()
    {
        // The player's first Officer stands among the enemy; the second waits at home, facing north.
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "skirmish.json"))
            .Replace("\"at\": [-58, -20]", "\"at\": [52, 0]")
            .Replace("\"at\": [-58, 14], \"facing\": 0", "\"at\": [-58, 14], \"facing\": 90");
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var session = new SkirmishSession(Skirmish.Parse(json, types).Start(
            BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)), 0);
        Assert.True(session.Choose(Own(session).Id));
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        var old = controls.Officer!;
        var next = session.State.Sides[0].Brigades[1].Officer;
        for (var i = 0; i < 600 && !old.IsDead; i++) session.Elapse(1);
        Assert.True(old.IsDead);

        var sent = controls.Update(new OfficerInput { Forward = true }, Frame);

        Assert.Same(next, controls.Officer);
        Assert.Equal(next.Id, Assert.IsType<OfficerMoveCommand>(Assert.Single(sent)).OfficerId);
        Assert.Equal(90, Degrees(controls.Aim));
        Assert.Equal(SkirmishSession.Metres(next.Position.X), controls.Camera!.Value.X, 3);
    }

    [Fact]
    public void PCH_010_turning_and_walking_send_at_most_one_aim_and_one_move_a_step()
    {
        var (session, controls) = Start();
        var sent = new List<(int Step, Type Type)>();
        for (var i = 0; i < 120; i++)
        {
            // Several frames to a step.
            foreach (var command in controls.Update(new OfficerInput { Forward = true, LookX = 5 }, 1.0 / 240))
                sent.Add((session.State.Step, command.GetType()));
            session.Elapse(1.0 / 240);
        }

        Assert.Contains(sent, c => c.Type == typeof(OfficerAimCommand));
        Assert.Contains(sent, c => c.Type == typeof(OfficerMoveCommand));
        Assert.Equal(sent.Distinct().Count(), sent.Count);
    }

    [Fact]
    public void PCH_012_a_click_after_the_aim_was_sent_fires_in_the_next_step_along_the_new_aim()
    {
        var (session, controls) = Start();
        controls.Update(new OfficerInput { LookX = 400 }, Frame);

        Assert.Empty(controls.Update(new OfficerInput { Click = true }, Frame));
        session.Elapse(0.04);
        var sent = controls.Update(default, Frame);

        Assert.IsType<OfficerAimCommand>(sent[0]);
        Assert.IsType<OfficerFireCommand>(sent[1]);
        Assert.Equal(controls.Aim, Own(session).Facing);
    }

    [Fact]
    public void PCH_002_both_Officers_are_offered_and_no_step_is_taken_until_one_is_chosen()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        var controls = new OfficerControls(session, new ThirdPersonSettings());

        Assert.Equal(new[] { ("Officer 1", "Riflemen 1, Riflemen 2, Medic 1"), ("Officer 2", "Shotgunners 1, Heavy Infantry 1") },
            session.Choices.Select(c => (c.Name, c.Sections)));
        Assert.Empty(controls.Update(new OfficerInput { Forward = true, Click = true, LookX = 40, Free = true }, Frame));
        session.Elapse(5);

        Assert.Equal(0, session.State.Step);
        Assert.Empty(session.State.Log);
        Assert.Null(controls.Officer);
        Assert.Null(controls.Camera);
        Assert.True(controls.Captured);
    }

    [Fact]
    public void PCH_002_the_camera_follows_the_chosen_Officer()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        var second = session.State.Sides[session.OwnSide].Brigades[1].Officer;

        Assert.True(session.Choose(session.Choices[1].OfficerId));
        controls.Update(default, Frame);

        Assert.Empty(session.Choices);
        Assert.Same(second, controls.Officer);
        Assert.False(Own(session).IsPlayerControlled);
        Assert.Equal(SkirmishSession.Metres(second.Position.Y), controls.Camera!.Value.Y, 3);
        session.Elapse(1);
        Assert.Equal(30, session.State.Step);
    }

    [Fact]
    public void PCH_001_the_overview_can_still_be_asked_for_at_launch()
    {
        Assert.True(LaunchOptions.Parse(new[] { "-skirmish", "-overview" }).Overview);
        Assert.False(LaunchOptions.Parse(new[] { "-skirmish" }).Overview);
    }
}
