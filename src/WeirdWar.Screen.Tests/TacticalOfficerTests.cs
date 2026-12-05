using WeirdWar.Core.Battle;

namespace WeirdWar.Screen.Tests;

public class TacticalOfficerTests
{
    private const double Frame = 1.0 / 60;
    private const float Aspect = 16f / 9f;

    private static (SkirmishSession Session, OfficerControls Controls, TacticalView View, BattleOfficer Officer) Open()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        Assert.True(session.Choose(session.Choices[0].OfficerId));
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        var view = new TacticalView(session, controls, new TacticalSettings());
        view.Update(new OfficerInput { SwitchView = true }, Frame, Aspect);
        view.Update(default, 1, Aspect);
        var officer = session.State.Sides[session.OwnSide].Brigades.Select(b => b.Officer)
            .Single(o => !o.IsPlayerControlled);
        return (session, controls, view, officer);
    }

    // A left click on a point at this height, in metres, seen from straight above with east up.
    private static OfficerInput At(OfficerControls controls, TacticalView view, double x, double y,
        double height = 0, bool sprint = false)
    {
        var pose = view.Camera(Aspect)!.Value;
        var half = (pose.Height - height) * Math.Tan(controls.Settings.FieldOfView * Math.PI / 360);
        return new OfficerInput
        {
            Click = true,
            Sprint = sprint,
            PointerX = 0.5 - (y - pose.Y) / (2 * half * Aspect),
            PointerY = 0.5 + (x - pose.X) / (2 * half),
        };
    }

    private static OfficerInput On(OfficerControls controls, TacticalView view, FixedVector2 at, float height) =>
        At(controls, view, SkirmishSession.Metres(at.X), SkirmishSession.Metres(at.Y), height / 2);

    private static IReadOnlyList<IBattleCommand> Press(TacticalView view, OfficerInput input) =>
        view.Update(input, Frame, Aspect);

    [Fact]
    public void CMD_018_a_click_on_an_uncontrolled_friendly_Officer_selects_it_and_offers_movement_orders_only()
    {
        var (session, controls, view, officer) = Open();
        var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
        Assert.True(view.Select(section.Id));
        Assert.Equal(Enum.GetValues<TacticalOrder>(), view.Offered);

        Assert.Empty(Press(view, On(controls, view, officer.Position, BattleView.OfficerHeight)));

        Assert.Equal(officer.Id, view.SelectedOfficerId);
        Assert.Null(view.SelectedSectionId);
        Assert.Equal("officer-" + officer.Id, view.SelectedKey);
        Assert.Equal(new[] { TacticalOrder.Stop, TacticalOrder.ClearWaypoints, TacticalOrder.FallBack }, view.Offered);
        Assert.Equal("No orders", view.OrderText);

        Assert.True(view.Select(section.Id));
        Assert.Null(view.SelectedOfficerId);
        Assert.True(view.SelectOfficer(officer.Id));
        Press(view, new OfficerInput { Deselect = true });
        Assert.Null(view.SelectedKey);
        Assert.Empty(view.Offered);
    }

    [Fact]
    public void CMD_018_PCH_004_neither_the_players_own_Officer_nor_an_enemy_one_is_selected()
    {
        var (session, controls, view, _) = Open();
        var own = controls.Officer!;
        var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Officer;

        Assert.False(view.SelectOfficer(own.Id));
        Assert.False(view.SelectOfficer(enemy.Id));
        Press(view, On(controls, view, own.Position, BattleView.OfficerHeight));
        Press(view, On(controls, view, enemy.Position, BattleView.OfficerHeight));

        Assert.Null(view.SelectedOfficerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMD_018_CMD_005_CMD_024_a_click_on_the_ground_moves_the_Officer_and_draws_the_waypoint(bool sprint)
    {
        var (session, controls, view, officer) = Open();
        Assert.True(view.SelectOfficer(officer.Id));
        Assert.Empty(view.Route);

        var sent = Press(view, At(controls, view, -20, 5, sprint: sprint));

        var move = Assert.IsType<OfficerWaypointsCommand>(Assert.Single(sent));
        Assert.Equal((officer.Id, sprint), (move.OfficerId, move.Sprint));
        Assert.Same(move, session.State.Log.Last().Command);
        Assert.Single(officer.Waypoints);
        Assert.Equal(2, view.Route.Count);
        Assert.Equal(SkirmishSession.Metres(officer.Position.X), view.Route[0].X);
        Assert.Equal(-20, view.Route[1].X, 2);
        Assert.Equal("Moving: 1 of 2 waypoints", view.OrderText);
        Assert.Equal(officer.Id, view.SelectedOfficerId);
        Assert.Null(view.Refusal);

        Press(view, At(controls, view, -10, 5));
        Press(view, At(controls, view, 0, 10));
        Assert.Equal("An Officer can have at most 2 waypoints.", view.Refusal);
        Assert.Equal(3, view.Route.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMD_018_CMD_006_CMD_007_CMD_011_each_movement_order_reaches_the_Officer(bool key)
    {
        var (session, controls, view, officer) = Open();
        Assert.True(view.SelectOfficer(officer.Id));
        Press(view, At(controls, view, -20, 5));

        IBattleCommand Order(TacticalOrder order)
        {
            var sent = key
                ? Press(view, new OfficerInput
                {
                    StopOrder = order == TacticalOrder.Stop,
                    ClearOrder = order == TacticalOrder.ClearWaypoints,
                    FallBackOrder = order == TacticalOrder.FallBack,
                })
                : view.Give(order);
            Assert.Same(sent.Single(), session.State.Log.Last().Command);
            return sent.Single();
        }

        Assert.IsType<OfficerHoldCommand>(Order(TacticalOrder.Stop));
        Assert.Equal("Moving: 1 of 2 waypoints, then hold", view.OrderText);
        Assert.IsType<OfficerClearWaypointsCommand>(Order(TacticalOrder.ClearWaypoints));
        Assert.Equal("Holding", view.OrderText);
        Assert.Empty(view.Route);
        Assert.IsType<OfficerFallBackCommand>(Order(TacticalOrder.FallBack));
        Assert.Equal("Falling back", view.OrderText);
    }

    [Fact]
    public void CMD_018_an_Officer_is_offered_no_Target_or_Protect()
    {
        var (session, controls, view, officer) = Open();
        Assert.True(view.SelectOfficer(officer.Id));
        var logged = session.State.Log.Count;
        var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0];

        Assert.Empty(view.Give(TacticalOrder.TargetGround));
        Assert.Empty(view.Give(TacticalOrder.Protect));
        Assert.Empty(Press(view, new OfficerInput { TargetGroundOrder = true, ProtectOrder = true }));
        Assert.Empty(Press(view, On(controls, view, enemy.UnitPositions[0], BattleView.UnitHeight)));

        Assert.Null(view.Awaiting);
        Assert.Null(view.TargetLine);
        Assert.Equal(logged, session.State.Log.Count);
        Assert.Equal(officer.Id, view.SelectedOfficerId);
    }
}
