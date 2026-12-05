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

    [Fact]
    public void CMD_013_PCH_008_CMD_015_only_movement_orders_are_offered_each_to_the_one_selected_Section()
    {
        Assert.Equal(new[] { "Stop", "ClearWaypoints", "FallBack" }, Enum.GetNames<TacticalOrder>());
        var (session, controls, view, section) = Selected();
        var before = session.State.Log.Count;
        var everything = Ground(controls, view, -20, 5);
        everything.StopOrder = everything.ClearOrder = everything.FallBackOrder = true;
        everything.Forward = everything.Back = everything.Left = everything.Right = true;
        everything.Free = true;

        var sent = Press(view, everything);

        Assert.Equal(new[] { typeof(MoveCommand), typeof(StopCommand), typeof(ClearWaypointsCommand), typeof(FallBackCommand) },
            sent.Select(c => c.GetType()));
        Assert.All(sent, c => Assert.Equal(section.Id, Assert.IsAssignableFrom<SectionCommand>(c).SectionId));
        Assert.Equal(before + 4, session.State.Log.Count);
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
