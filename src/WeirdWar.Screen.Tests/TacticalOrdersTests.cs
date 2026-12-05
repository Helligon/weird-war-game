using WeirdWar.Core.Battle;

namespace WeirdWar.Screen.Tests;

public class TacticalOrdersTests
{
    private const double Frame = 1.0 / 60;
    private const float Aspect = 16f / 9f;

    private static (SkirmishSession Session, OfficerControls Controls, TacticalView View, BattleSection Section) Selected()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        Assert.True(session.Choose(session.Choices[0].OfficerId));
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        var view = new TacticalView(session, controls, new TacticalSettings());
        view.Update(new OfficerInput { SwitchView = true }, Frame, Aspect);
        view.Update(default, 1, Aspect);
        var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
        Assert.True(view.Select(section.Id));
        return (session, controls, view, section);
    }

    // A left click on a point of the ground, in metres, seen from straight above with east up.
    private static OfficerInput Ground(OfficerControls controls, TacticalView view, double x, double y,
        bool sprint = false)
    {
        var pose = view.Camera(Aspect)!.Value;
        var half = pose.Height * Math.Tan(controls.Settings.FieldOfView * Math.PI / 360);
        return new OfficerInput
        {
            Click = true,
            Sprint = sprint,
            PointerX = 0.5 - (y - pose.Y) / (2 * half * Aspect),
            PointerY = 0.5 + (x - pose.X) / (2 * half),
        };
    }

    private static IReadOnlyList<IBattleCommand> Press(TacticalView view, OfficerInput input) =>
        view.Update(input, Frame, Aspect);

    private static IEnumerable<IBattleCommand> Logged(SkirmishSession session) =>
        session.State.Log.Select(e => e.Command);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMD_005_a_click_on_the_ground_applies_a_Move_with_that_waypoint_and_draws_it(bool sprint)
    {
        var (session, controls, view, section) = Selected();
        Assert.Empty(view.Route);
        Assert.Equal("No orders", view.OrderText);

        Press(view, Ground(controls, view, -20, 5, sprint));

        var move = Assert.IsType<MoveCommand>(Logged(session).Last());
        Assert.Equal((section.Id, sprint), (move.SectionId, move.Sprint));
        var waypoint = Assert.Single(section.Waypoints);
        Assert.Equal(-20, SkirmishSession.Metres(waypoint.X), 2);
        Assert.Equal(5, SkirmishSession.Metres(waypoint.Y), 2);
        Assert.Equal(2, view.Route.Count);
        Assert.Equal(SkirmishSession.Metres(section.Position.X), view.Route[0].X);
        Assert.Equal(-20, view.Route[1].X, 2);
        Assert.Equal("Moving: 1 of 2 waypoints", view.OrderText);
        Assert.Equal(section.Id, view.SelectedSectionId);
        Assert.Null(view.Refusal);
    }

    [Fact]
    public void CMD_020_a_waypoint_over_the_most_is_refused_with_the_reason_shown()
    {
        var (session, controls, view, section) = Selected();
        Press(view, Ground(controls, view, -20, 5));
        Press(view, Ground(controls, view, -10, 5));
        var logged = session.State.Log.Count;

        Press(view, Ground(controls, view, 0, 10));

        Assert.Equal("A Section can have at most 2 waypoints.", view.Refusal);
        Assert.Equal(logged, session.State.Log.Count);
        Assert.Equal(2, section.Waypoints.Count);
        Assert.Equal(3, view.Route.Count);

        view.Give(TacticalOrder.Stop);
        Assert.Null(view.Refusal);
    }

    [Fact]
    public void CMD_005_a_click_off_the_battlefield_is_refused_with_the_reason_shown()
    {
        var (_, controls, view, section) = Selected();

        Press(view, Ground(controls, view, 0, 55));

        Assert.Equal("That is off the battlefield.", view.Refusal);
        Assert.Empty(section.Waypoints);
        Press(view, new OfficerInput { Deselect = true });
        Assert.Null(view.Refusal);
    }

    [Theory]
    [InlineData(TacticalOrder.Stop, typeof(StopCommand), false)]
    [InlineData(TacticalOrder.ClearWaypoints, typeof(ClearWaypointsCommand), false)]
    [InlineData(TacticalOrder.FallBack, typeof(FallBackCommand), false)]
    [InlineData(TacticalOrder.Stop, typeof(StopCommand), true)]
    [InlineData(TacticalOrder.ClearWaypoints, typeof(ClearWaypointsCommand), true)]
    [InlineData(TacticalOrder.FallBack, typeof(FallBackCommand), true)]
    public void CMD_006_CMD_007_CMD_011_each_button_and_key_puts_its_command_in_the_battle_log(
        TacticalOrder order, Type command, bool key)
    {
        var (session, _, view, section) = Selected();

        if (key)
            Press(view, new OfficerInput
            {
                StopOrder = order == TacticalOrder.Stop,
                ClearOrder = order == TacticalOrder.ClearWaypoints,
                FallBackOrder = order == TacticalOrder.FallBack,
            });
        else view.Give(order);

        var logged = Logged(session).Last();
        Assert.IsType(command, logged);
        Assert.Equal(section.Id, ((SectionCommand)logged).SectionId);
    }

    [Fact]
    public void CMD_006_CMD_007_the_current_order_is_said_in_words()
    {
        var (_, controls, view, _) = Selected();
        Press(view, Ground(controls, view, -20, 5));

        view.Give(TacticalOrder.Stop);
        Assert.Equal("Moving: 1 of 2 waypoints, then hold", view.OrderText);
        view.Give(TacticalOrder.ClearWaypoints);
        Assert.Equal("Holding", view.OrderText);
        Assert.Empty(view.Route);
    }

    // A left click on a Section's first Unit.
    private static OfficerInput On(OfficerControls controls, TacticalView view, BattleSection target)
    {
        var pose = view.Camera(Aspect)!.Value;
        var half = (pose.Height - BattleView.UnitHeight / 2) * Math.Tan(controls.Settings.FieldOfView * Math.PI / 360);
        var unit = target.UnitPositions[0];
        return new OfficerInput
        {
            Click = true,
            PointerX = 0.5 - (SkirmishSession.Metres(unit.Y) - pose.Y) / (2 * half * Aspect),
            PointerY = 0.5 + (SkirmishSession.Metres(unit.X) - pose.X) / (2 * half),
        };
    }

    private static BattleSection Enemy(SkirmishSession session) =>
        session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0];

    private static BattleSection Ally(SkirmishSession session) =>
        session.State.Sides[session.OwnSide].Brigades[0].Sections[1];

    private static (float, float) At(BattleSection section) =>
        (SkirmishSession.Metres(section.Position.X), SkirmishSession.Metres(section.Position.Y));

    [Fact]
    public void CMD_026_CMD_008_a_click_on_an_enemy_Unit_targets_its_Section_and_keeps_the_selection()
    {
        var (session, controls, view, section) = Selected();
        Assert.Null(view.TargetLine);

        var sent = Press(view, On(controls, view, Enemy(session)));

        var target = Assert.IsType<TargetCommand>(Assert.Single(sent));
        Assert.Equal((section.Id, Enemy(session).Id), (target.SectionId, target.TargetSectionId));
        Assert.Same(target, Logged(session).Last());
        Assert.Equal(section.Id, view.SelectedSectionId);
        Assert.Empty(section.Waypoints);
        Assert.Equal("Targeting", view.OrderText);
        Assert.Null(view.Refusal);
    }

    [Fact]
    public void CMD_026_a_line_runs_from_the_selected_Section_to_its_target_and_follows_both()
    {
        var (session, controls, view, section) = Selected();
        var enemy = Enemy(session);
        Press(view, On(controls, view, enemy));
        Assert.Equal((At(section), At(enemy)), view.TargetLine);

        var before = view.TargetLine!.Value;
        Assert.True(session.State.ApplyCommand(new MoveCommand(section.Id,
            new FixedVector2(Fixed.FromInt(-20), Fixed.FromInt(5)))).Accepted);
        Assert.True(session.State.ApplyCommand(new MoveCommand(enemy.Id,
            new FixedVector2(Fixed.FromInt(20), Fixed.FromInt(5)))).Accepted);
        session.Runner.Paused = false;
        session.Elapse(1);

        var after = view.TargetLine!.Value;
        Assert.NotEqual(before.From, after.From);
        Assert.NotEqual(before.To, after.To);
        Assert.Equal((At(section), At(enemy)), after);
    }

    [Fact]
    public void CMD_026_there_is_no_line_without_a_selection_or_a_target_or_once_the_target_is_destroyed()
    {
        var (session, controls, view, section) = Selected();
        var enemy = Enemy(session);
        Press(view, On(controls, view, enemy));

        view.Give(TacticalOrder.FallBack);
        Assert.Null(view.TargetLine);
        Press(view, On(controls, view, enemy));
        Press(view, new OfficerInput { Deselect = true });
        Assert.Null(view.TargetLine);

        Assert.True(view.Select(section.Id));
        Assert.NotNull(view.TargetLine);
        Destroy(enemy);
        Assert.True(enemy.IsDestroyed);
        Assert.Null(view.TargetLine);
    }

    // The core gives no public way to destroy a Section, so its health is set directly.
    private static void Destroy(BattleSection section) =>
        typeof(BattleSection).GetProperty(nameof(BattleSection.Health))!.SetValue(section, Fixed.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMD_026_CMD_009_Target_ground_then_a_click_applies_the_command_with_the_radius_from_data(bool key)
    {
        var (session, controls, view, section) = Selected();
        if (key) Assert.Empty(Press(view, new OfficerInput { TargetGroundOrder = true }));
        else Assert.Empty(view.Give(TacticalOrder.TargetGround));
        Assert.Equal(TacticalOrder.TargetGround, view.Awaiting);

        var sent = Press(view, Ground(controls, view, -20, 5));

        var order = Assert.IsType<TargetGroundCommand>(Assert.Single(sent));
        Assert.Equal(section.Id, order.SectionId);
        Assert.Equal(-20, SkirmishSession.Metres(order.Area.Centre.X), 2);
        Assert.Equal(5, SkirmishSession.Metres(order.Area.Centre.Y), 2);
        Assert.Equal(10, BattleSettings.LoadShippedGroundAreaRadius());
        Assert.Equal(Fixed.FromInt(10), order.Area.Radius);
        Assert.NotNull(section.GroundTarget);
        Assert.Empty(section.Waypoints);
        Assert.Null(view.Awaiting);
        Assert.Null(view.TargetLine);
        Assert.Equal("Targeting ground", view.OrderText);
    }

    [Fact]
    public void CMD_026_CMD_009_a_refused_Target_ground_shows_the_reason()
    {
        var (_, controls, view, section) = Selected();
        view.Give(TacticalOrder.TargetGround);

        Press(view, Ground(controls, view, 0, 55));

        Assert.Equal("That is off the battlefield.", view.Refusal);
        Assert.Null(section.GroundTarget);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMD_026_CMD_010_Protect_then_a_click_on_an_ally_applies_the_command(bool key)
    {
        var (session, controls, view, section) = Selected();
        if (key) Assert.Empty(Press(view, new OfficerInput { ProtectOrder = true }));
        else Assert.Empty(view.Give(TacticalOrder.Protect));

        // Empty ground names no Section: it goes on waiting.
        Assert.Empty(Press(view, Ground(controls, view, -30, 0)));
        Assert.Equal(TacticalOrder.Protect, view.Awaiting);
        var sent = Press(view, On(controls, view, Ally(session)));

        var order = Assert.IsType<ProtectCommand>(Assert.Single(sent));
        Assert.Equal((section.Id, Ally(session).Id), (order.SectionId, order.AllySectionId));
        Assert.Same(Ally(session), section.Protected);
        Assert.Equal(section.Id, view.SelectedSectionId);
        Assert.Null(view.Awaiting);
        Assert.Equal("Protecting", view.OrderText);
    }

    [Theory]
    [InlineData(false, "Only an allied Section can be protected.")]
    [InlineData(true, "A Section cannot protect itself.")]
    public void CMD_026_CMD_010_a_refused_Protect_shows_the_reason(bool itself, string reason)
    {
        var (session, controls, view, section) = Selected();
        var logged = session.State.Log.Count;
        view.Give(TacticalOrder.Protect);

        Press(view, On(controls, view, itself ? section : Enemy(session)));

        Assert.Equal(reason, view.Refusal);
        Assert.Equal(logged, session.State.Log.Count);
        Assert.Equal(section.Id, view.SelectedSectionId);
    }

    [Fact]
    public void CMD_026_a_right_click_or_another_order_drops_a_waiting_order()
    {
        var (_, controls, view, section) = Selected();
        view.Give(TacticalOrder.Protect);
        view.Give(TacticalOrder.Stop);
        Assert.Null(view.Awaiting);

        view.Give(TacticalOrder.TargetGround);
        Press(view, new OfficerInput { Deselect = true });
        Assert.Null(view.Awaiting);
        view.Give(TacticalOrder.TargetGround);
        Assert.Null(view.Awaiting);
        Assert.True(view.Select(section.Id));
        Assert.IsType<MoveCommand>(Assert.Single(Press(view, Ground(controls, view, -20, 5))));
    }

    [Fact]
    public void CMD_011_after_Fall_back_the_order_says_so_until_it_is_there_or_given_more()
    {
        var (session, controls, view, section) = Selected();
        view.Give(TacticalOrder.FallBack);
        Assert.Equal("Falling back", view.OrderText);

        Press(view, Ground(controls, view, -20, 5));
        Assert.Equal("Moving: 2 of 2 waypoints, then hold", view.OrderText);

        view.Give(TacticalOrder.ClearWaypoints);
        Press(view, Ground(controls, view, -20, 5));
        Assert.Equal("Moving: 1 of 2 waypoints", view.OrderText);
    }

    [Fact]
    public void CMD_013_PCH_008_CMD_015_only_orders_and_no_abilities_or_formations_are_offered_each_to_the_one_selected_Section()
    {
        Assert.Equal(new[] { "Stop", "ClearWaypoints", "FallBack", "TargetGround", "Protect" },
            Enum.GetNames<TacticalOrder>());
        var (session, controls, view, section) = Selected();
        var before = session.State.Log.Count;
        var everything = Ground(controls, view, -20, 5);
        everything.StopOrder = everything.ClearOrder = everything.FallBackOrder = true;
        everything.TargetGroundOrder = everything.ProtectOrder = true;
        everything.Forward = everything.Back = everything.Left = everything.Right = true;
        everything.Free = true;

        var sent = Press(view, everything);

        Assert.Equal(new[] { typeof(MoveCommand), typeof(StopCommand), typeof(ClearWaypointsCommand), typeof(FallBackCommand) },
            sent.Select(c => c.GetType()));
        Assert.All(sent, c => Assert.Equal(section.Id, Assert.IsAssignableFrom<SectionCommand>(c).SectionId));
        Assert.Equal(before + 4, session.State.Log.Count);
        // G and P send nothing until their click; the last one pressed waits for it.
        Assert.Equal(TacticalOrder.Protect, view.Awaiting);
    }

    [Fact]
    public void CMD_016_with_no_Section_selected_nothing_is_ordered()
    {
        var (session, controls, view, _) = Selected();
        Press(view, new OfficerInput { Deselect = true });
        var logged = session.State.Log.Count;
        var click = Ground(controls, view, -20, 5);
        click.StopOrder = click.ClearOrder = click.FallBackOrder = true;

        Assert.Empty(Press(view, click));
        Assert.Empty(view.Give(TacticalOrder.FallBack));
        Assert.Equal(logged, session.State.Log.Count);
        Assert.Null(view.OrderText);
    }
}
