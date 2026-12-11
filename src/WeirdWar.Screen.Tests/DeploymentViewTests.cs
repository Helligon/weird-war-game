using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>The deployment screen: the view from above before a campaign battle runs.</summary>
public class DeploymentViewTests
{
    private const float Aspect = 16f / 9;

    private static BattleMap Map => MapFrom(BattleEdge.West);

    private static BattleMap MapFrom(BattleEdge attacker, TerrainType terrain = TerrainType.Open) =>
        BattleMapPieces.LoadShipped().Generate(terrain, 7, attackerEdge: attacker);

    private static (SkirmishSession Session, OfficerControls Controls, TacticalView View) Open(
        SupplyState supply = SupplyState.Supplied, int player = 0, BattleEdge attacker = BattleEdge.West,
        TerrainType terrain = TerrainType.Open)
    {
        var map = MapFrom(attacker, terrain);
        SideSetup Side(int side, string faction)
        {
            var places = map.DefaultDeployment(side, 2);
            return new SideSetup(faction, new[]
            {
                new BrigadeSetup(
                    new[] { new SectionSetup("riflemen", SectionTypeTable.LoadShipped().Get("riflemen").Health, places[0], default) },
                    new BattleOfficerSetup("generic", places[1], default), supply: supply),
            }, side == player);
        }

        var state = new BattleState(BattleSettings.LoadShipped(), 1, new BattleSetup(Side(0, "west"), Side(1, "east"), map),
            SectionTypeTable.LoadShipped(), new HitRules(ParameterTable.LoadShipped()), new BattleRules(ParameterTable.LoadShipped()));
        var session = new SkirmishSession(new BattleRunner(state, new BattleAi(1 - player, attacking: false)), player);
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        return (session, controls, new TacticalView(session, controls, new TacticalSettings()));
    }

    private static BattleSection Own(SkirmishSession session) => session.State.Sides[0].Brigades[0].Sections[0];

    private static IReadOnlyList<IBattleCommand> Click(TacticalView view, double x, double y, double height = 0)
    {
        var camera = view.Camera(Aspect)!.Value;
        var half = (camera.Height - height) * Math.Tan(new ThirdPersonSettings().FieldOfView * Math.PI / 360);
        var yaw = camera.Yaw * Math.PI / 180;
        var (east, north) = (x - camera.X, y - camera.Y);
        var up = east * Math.Cos(yaw) + north * Math.Sin(yaw);
        var right = east * Math.Sin(yaw) - north * Math.Cos(yaw);
        return view.Update(new OfficerInput
        {
            Click = true,
            PointerX = right / (2 * half * Aspect) + 0.5,
            PointerY = up / (2 * half) + 0.5,
        }, 0, Aspect);
    }

    private static void Pick(SkirmishSession session, TacticalView view) => Click(view,
        SkirmishSession.Metres(Own(session).Position.X), SkirmishSession.Metres(Own(session).Position.Y),
        BattleView.UnitHeight / 2);

    [Fact]
    public void DEP_001_a_picked_Section_is_placed_at_the_clicked_point_in_the_zone_by_command()
    {
        var (session, _, view) = Open();
        var zone = view.Zone!.Value;
        Assert.True(view.Deploying);
        Assert.True(view.Arrived);
        Pick(session, view);
        Assert.Equal(Own(session).Id, view.SelectedSectionId);
        var (x, y) = (zone.X, zone.Y + zone.Depth * 0.4f);

        var sent = Click(view, x, y);

        Assert.IsType<PlaceSectionCommand>(Assert.Single(sent));
        Assert.Null(view.Refusal);
        Assert.Equal(x, SkirmishSession.Metres(Own(session).Position.X), 0.01f);
        Assert.Equal(y, SkirmishSession.Metres(Own(session).Position.Y), 0.01f);
        Assert.Equal(Own(session).Id, view.SelectedSectionId);
    }

    [Fact]
    public void DEP_001_the_battle_runs_only_once_the_player_has_finished_deploying()
    {
        var (session, controls, view) = Open();
        session.Elapse(2);
        Assert.Equal(0, session.State.Step);
        Assert.True(session.State.Sides[1].HasDeployed);
        // Nothing else of a battle is offered yet: no third person, no orders, no time.
        view.Update(new OfficerInput { SwitchView = true, ToggleTime = true, Forward = true }, 1, Aspect);
        Pick(session, view);
        Assert.True(view.Deploying);
        Assert.Empty(view.Offered);
        Assert.False(view.TimeRunning);
        Assert.Equal(90, view.Camera(Aspect)!.Value.Pitch);

        Assert.IsType<FinishDeployingCommand>(Assert.Single(view.FinishDeploying()));

        Assert.False(view.Deploying);
        Assert.False(view.Active);
        Assert.Null(view.Zone);
        Assert.Null(view.SelectedSectionId);
        Assert.Equal(controls.Camera!.Value.X, view.Camera(Aspect)!.Value.X);
        session.Elapse(2);
        Assert.True(session.State.Step > 0);
        Assert.Empty(view.FinishDeploying());
    }

    [Fact]
    public void DEP_001_an_Overextended_Brigade_is_not_placed_but_can_finish()
    {
        var (session, _, view) = Open(SupplyState.Overextended);
        var from = Own(session).Position;
        var zone = view.Zone!.Value;
        Pick(session, view);

        Click(view, zone.X, zone.Y + zone.Depth * 0.4f);

        Assert.NotNull(view.Refusal);
        Assert.Equal(from, Own(session).Position);
        view.FinishDeploying();
        Assert.False(session.State.AwaitsDeployment);
    }

    [Fact]
    public void DEP_009_the_zone_shown_runs_along_the_played_sides_own_edge()
    {
        var (session, _, view) = Open();
        var map = session.State.Map;
        var expected = GroundRect.Between(map.DeploymentZone(0)!.Min, map.DeploymentZone(0)!.Max);

        Assert.Equal(expected, view.Zone!.Value);
    }

    [Fact]
    public void DEP_009_a_player_on_side_1_is_shown_that_sides_zone()
    {
        var (session, _, view) = Open(player: 1);
        var map = session.State.Map;
        var expected = GroundRect.Between(map.DeploymentZone(1)!.Min, map.DeploymentZone(1)!.Max);

        Assert.Equal(expected, view.Zone!.Value);
        Assert.NotEqual(GroundRect.Between(map.DeploymentZone(0)!.Min, map.DeploymentZone(0)!.Max), view.Zone!.Value);
    }

    [Fact]
    public void DEP_009_a_point_outside_the_zone_is_refused()
    {
        var (session, _, view) = Open();
        var from = Own(session).Position;
        Pick(session, view);

        Click(view, 0, 0);

        Assert.Equal("That is outside the deployment zone.", view.Refusal);
        Assert.Equal(from, Own(session).Position);
    }

    [Theory]
    [InlineData(BattleEdge.North, 0)]
    [InlineData(BattleEdge.South, 1)]
    [InlineData(BattleEdge.East, 0)]
    [InlineData(BattleEdge.West, 1)]
    public void DEP_007_the_view_from_above_frames_the_whole_100_by_100_map_with_the_players_edge_at_the_bottom(
        BattleEdge attacker, int player)
    {
        var (session, _, view) = Open(player: player, attacker: attacker);
        var map = session.State.Map;
        var camera = view.Camera(Aspect)!.Value;
        var half = camera.Height * Math.Tan(new ThirdPersonSettings().FieldOfView * Math.PI / 360);
        var yaw = camera.Yaw * Math.PI / 180;

        Assert.Equal((Fixed.FromInt(100), Fixed.FromInt(100)), (map.Max.X - map.Min.X, map.Max.Y - map.Min.Y));
        var ups = new List<double>();
        foreach (var x in new[] { map.Min.X, map.Max.X })
            foreach (var y in new[] { map.Min.Y, map.Max.Y })
            {
                var (east, north) = (SkirmishSession.Metres(x) - camera.X, SkirmishSession.Metres(y) - camera.Y);
                var up = east * Math.Cos(yaw) + north * Math.Sin(yaw);
                var right = east * Math.Sin(yaw) - north * Math.Cos(yaw);
                Assert.InRange(right / (2 * half * Aspect) + 0.5, 0, 1);
                Assert.InRange(up / (2 * half) + 0.5, 0, 1);
                ups.Add(up);
            }
        // Upwards on screen is towards the far side, so the player's own edge is the lowest.
        var own = SkirmishSession.Metres(map.SideEdges[player] is BattleEdge.West or BattleEdge.East
            ? (map.SideEdges[player] == BattleEdge.West ? map.Min.X : map.Max.X)
            : (map.SideEdges[player] == BattleEdge.South ? map.Min.Y : map.Max.Y));
        var ownUp = map.SideEdges[player] is BattleEdge.West or BattleEdge.East
            ? (own - camera.X) * Math.Cos(yaw) : (own - camera.Y) * Math.Sin(yaw);
        Assert.Equal(ups.Min(), ownUp, 3);
    }

    [Theory]
    [InlineData(BattleEdge.North, 0, TerrainType.Open)]
    [InlineData(BattleEdge.North, 1, TerrainType.River)]
    [InlineData(BattleEdge.South, 0, TerrainType.River)]
    [InlineData(BattleEdge.South, 1, TerrainType.Open)]
    [InlineData(BattleEdge.East, 0, TerrainType.Open)]
    [InlineData(BattleEdge.West, 1, TerrainType.River)]
    public void DEP_007_Charge_advances_from_the_sides_own_edge_towards_the_far_one_on_the_unturned_map(
        BattleEdge attacker, int player, TerrainType terrain)
    {
        var (session, _, _) = Open(player: player, attacker: attacker, terrain: terrain);
        var map = session.State.Map;
        Assert.True(session.State.ApplyCommand(new FinishDeployingCommand(player)).Accepted);

        session.Charge();

        Assert.NotNull(session.State.Report);
        var move = session.State.Log.Select(e => e.Command).OfType<OfficerMoveCommand>().First();
        // From the middle of the player's zone to the middle of the other's.
        FixedVector2 Middle(int side) { var z = map.DeploymentZone(side)!; return (z.Min + z.Max) * Fixed.FromRaw(Fixed.One.Raw / 2); }
        var far = Middle(1 - player) - Middle(player);
        double Metres(Fixed f) => f.Raw / 65536.0;
        var (dx, dy) = (Metres(far.X), Metres(far.Y));
        var length = Math.Sqrt(dx * dx + dy * dy);
        var along = (Metres(move.Heading.Cos()) * dx + Metres(move.Heading.Sin()) * dy) / length;
        Assert.True(along > 0.99, "the Officer is sent " + along + " of the way towards the far side");
    }
}
