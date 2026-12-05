using System;
using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class BattleDeploymentTests
{
    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // 108 m between the west and east edges, so each zone is 21.6 m deep.
    private static BattleMap Plain => BattleMapPieces.LoadShipped().Generate(TerrainType.Open, 7);

    private static BrigadeSetup Brigade(FixedVector2 at, SupplyState supply = SupplyState.Supplied) => new(
        new[] { new SectionSetup("riflemen", SectionTypeTable.LoadShipped().Get("riflemen").Health, at, default) },
        new BattleOfficerSetup("generic", at, default), supply: supply);

    // Section 0 is the first side's, on the west edge, and section 1 the second's.
    private static BattleSetup Setup(BattleMap map, SupplyState supply = SupplyState.Supplied) => new(
        new SideSetup("west", new[] { Brigade(map.DefaultDeployment(0, 1)[0], supply) }),
        new SideSetup("east", new[] { Brigade(map.DefaultDeployment(1, 1)[0], supply) }),
        map);

    private static BattleState Start(BattleSetup setup) =>
        new(BattleSettings.LoadShipped(), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static BattleSection Section(BattleState state, int id) =>
        state.Sides.SelectMany(s => s.Brigades).SelectMany(b => b.Sections).Single(s => s.Id == id);

    private static void Finish(BattleState state)
    {
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(1)).Accepted);
    }

    private static BattleRunner Runner(BattleState state) => new(state, new BattleAi(1, attacking: false));

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    public void DEP_001_the_battle_does_not_advance_until_both_sides_have_finished(int? finished)
    {
        var state = Start(Setup(Plain));
        if (finished is int side) Assert.True(state.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        var before = state.ComputeHash();

        state.Advance();

        Assert.True(state.AwaitsDeployment);
        Assert.Equal(0, state.Step);
        Assert.Equal(before, state.ComputeHash());
    }

    [Fact]
    public void DEP_001_once_both_sides_have_finished_it_advances_and_placement_is_refused()
    {
        var state = Start(Setup(Plain));
        Finish(state);

        Rejected(state, 0, At(-40, 10));
        Rejected(state, 1, At(40, 10));
        state.Advance();

        Assert.Equal(1, state.Step);
        Rejected(state, 0, At(-40, 10));
    }

    [Fact]
    public void DEP_001_a_side_that_has_finished_places_no_more_and_the_other_still_may()
    {
        var state = Start(Setup(Plain));
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);

        Rejected(state, 0, At(-40, 10));

        Assert.True(state.ApplyCommand(new PlaceSectionCommand(1, At(40, -10))).Accepted);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)] // already finished
    [InlineData(2)]
    public void DEP_001_a_finish_that_is_not_due_is_rejected(int side)
    {
        var state = Start(Setup(Plain));
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);
        var (before, logged) = (state.ComputeHash(), state.Log.Count);

        Assert.False(state.ApplyCommand(new FinishDeployingCommand(side)).Accepted);

        Assert.Equal((before, logged), (state.ComputeHash(), state.Log.Count));
    }

    [Fact]
    public void DEP_001_the_AI_side_finishes_without_input_and_no_time_is_saved_up_while_the_other_deploys()
    {
        var state = Start(Setup(Plain));
        var runner = Runner(state);

        Assert.True(state.Sides[1].HasDeployed);
        Assert.False(state.Sides[0].HasDeployed);
        Assert.Equal(0, runner.Elapse(5_000_000));
        Assert.Single(state.Log);

        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);

        Assert.Equal(state.Settings.StepsPerSecond, runner.Elapse(1_000_000));
    }

    [Fact]
    public void DEP_001_a_replay_of_the_log_gives_the_same_hash()
    {
        var state = Start(Setup(Plain));
        var runner = Runner(state);
        Assert.True(state.ApplyCommand(new PlaceSectionCommand(0, At(-40, 10))).Accepted);
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);
        runner.Elapse(2_000_000);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.LoadShipped(),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(state.Step, replayed.Step);
        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }

    private static void Rejected(BattleState state, int id, FixedVector2 at)
    {
        var (before, logged) = (state.ComputeHash(), state.Log.Count);

        Assert.False(state.ApplyCommand(new PlaceSectionCommand(id, at)).Accepted);

        Assert.Equal(before, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    [Theory]
    [InlineData(0, -40, 10)]
    [InlineData(1, 40, -10)]
    public void DEP_001_a_Section_placed_in_its_zone_before_the_start_starts_there(int id, int x, int y)
    {
        var state = Start(Setup(Plain));

        Assert.True(state.ApplyCommand(new PlaceSectionCommand(id, At(x, y))).Accepted);

        Assert.Equal(At(x, y), Section(state, id).Position);
    }

    [Theory]
    [InlineData(0, 0, 0)]     // between the zones
    [InlineData(0, 40, 0)]    // the other side's zone
    [InlineData(1, -40, 0)]
    [InlineData(1, 32, 0)]    // just short of the zone
    [InlineData(1, 55, 0)]    // off the map
    [InlineData(1, 40, 41)]
    [InlineData(9, 40, 0)]    // no such Section
    public void DEP_001_a_place_outside_the_zone_is_rejected(int id, int x, int y) =>
        Rejected(Start(Setup(Plain)), id, At(x, y));

    [Fact]
    public void DEP_001_a_place_after_the_start_is_rejected()
    {
        var state = Start(Setup(Plain));
        Finish(state);
        state.Advance();

        Rejected(state, 0, At(-40, 10));
    }

    [Fact]
    public void DEP_001_a_map_without_zones_takes_no_placement()
    {
        var sides = Setup(Plain).Sides;
        var bare = new BattleMap(At(-54, -40), At(54, 40), BattleEdge.West, BattleEdge.East);

        Rejected(Start(new BattleSetup(sides[0], sides[1], bare)), 0, At(-40, 0));
    }

    [Fact]
    public void DEP_001_an_Overextended_Brigade_does_not_choose_and_stays_in_the_default_layout()
    {
        var state = Start(Setup(Plain, SupplyState.Overextended));

        Rejected(state, 0, At(-40, 10));

        Assert.Equal(Plain.DefaultDeployment(0, 1)[0], Section(state, 0).Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CMD_017_each_of_12_Sections_starts_in_its_zone_and_can_be_given_an_order(int side)
    {
        var map = Plain;
        var health = SectionTypeTable.LoadShipped().Get("riflemen").Health;
        // Two Brigades of six Sections, each with its Officer.
        SideSetup Twelve(int s)
        {
            var places = map.DefaultDeployment(s, 14);
            return new SideSetup(s == 0 ? "west" : "east", new[] { 0, 7 }.Select(first => new BrigadeSetup(
                places.Skip(first).Take(6).Select(at => new SectionSetup("riflemen", health, at, default)).ToArray(),
                new BattleOfficerSetup("generic", places[first + 6], default))).ToArray());
        }

        var state = Start(new BattleSetup(Twelve(0), Twelve(1), map));
        var zone = map.DeploymentZone(side)!;
        var sections = state.Sides[side].Brigades.SelectMany(b => b.Sections).ToList();

        Assert.Equal(12, sections.Count);
        Assert.All(sections, s => Assert.True(s.Position.X >= zone.Min.X && s.Position.X <= zone.Max.X
            && s.Position.Y >= zone.Min.Y && s.Position.Y <= zone.Max.Y));
        Finish(state);
        state.Advance();
        Assert.All(sections, s => Assert.True(state.ApplyCommand(new MoveCommand(s.Id, At(0, 0))).Accepted));
    }

    [Theory]
    [InlineData(BattleEdge.West, -30, -20, -18, 20)]
    [InlineData(BattleEdge.East, 18, -20, 30, 20)]
    [InlineData(BattleEdge.South, -30, -20, 30, -12)]
    [InlineData(BattleEdge.North, -30, 12, 30, 20)]
    public void DEP_009_each_sides_zone_is_a_strip_along_its_own_edge(BattleEdge edge, int minX, int minY, int maxX, int maxY)
    {
        var other = edge == BattleEdge.West ? BattleEdge.East : BattleEdge.West;
        // 20% of the 60 m between west and east is 12 m; of the 40 m between south and north, 8 m.
        var map = new BattleMap(At(-30, -20), At(30, 20), edge, other, 20, Array.Empty<DefenceArea>());

        var zone = map.DeploymentZone(0)!;

        Assert.Equal((At(minX, minY), At(maxX, maxY)), (zone.Min, zone.Max));
    }

    [Fact]
    public void DEP_009_shipped_maps_give_each_side_P_DEP_06_of_the_depth()
    {
        var depth = Fixed.FromRaw(Fixed.FromInt(108).Raw * 20 / 100);

        Assert.Equal(Plain.Min.X + depth, Plain.DeploymentZone(0)!.Max.X);
        Assert.Equal(Plain.Max.X - depth, Plain.DeploymentZone(1)!.Min.X);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DEP_009_the_default_layout_is_inside_the_zone_and_spread_out(int side)
    {
        var layout = Plain.DefaultDeployment(side, 12);
        var zone = Plain.DeploymentZone(side)!;

        Assert.Equal(12, layout.Distinct().Count());
        Assert.All(layout, p => Assert.True(p.X >= zone.Min.X && p.X <= zone.Max.X && p.Y >= zone.Min.Y && p.Y <= zone.Max.Y));
    }

    [Theory]
    [InlineData(LocationType.Fob, false)]
    [InlineData(LocationType.Hq, false)]
    [InlineData(LocationType.Major, false)]
    [InlineData(null, true)]
    [InlineData(LocationType.Supply, true)]
    [InlineData(LocationType.Command, true)]
    public void DAI_003_DEP_009_a_defender_can_start_in_a_trench(LocationType? location, bool trenched)
    {
        var map = BattleMapPieces.LoadShipped().Generate(TerrainType.Open, 7, location, trenched);
        var zone = map.DeploymentZone(1)!;
        var trench = map.Defences.First(d => d.Min.X >= zone.Min.X);
        var state = Start(Setup(map));

        Assert.True(state.ApplyCommand(new PlaceSectionCommand(1, trench.Min)).Accepted);

        Assert.True(Section(state, 1).HoldsByDefault);
        // Every defence area is where the defender can deploy.
        Assert.All(map.Defences, d => Assert.True(d.Min.X >= zone.Min.X));
    }

    [Fact]
    public void MUL_015_a_placement_replays_from_the_written_log()
    {
        var state = Start(Setup(Plain));
        Assert.True(state.ApplyCommand(new PlaceSectionCommand(0, At(-40, 10))).Accepted);
        Finish(state);
        state.Advance();

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.LoadShipped(),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    public void DEP_009_a_Section_may_be_placed_exactly_on_the_zone_boundary(int side, int sign)
    {
        var state = Start(Setup(Plain));
        var zone = Plain.DeploymentZone(side)!;
        var boundary = new FixedVector2(side == 0 ? zone.Max.X : zone.Min.X, Fixed.Zero);

        Assert.True(state.ApplyCommand(new PlaceSectionCommand(side, boundary)).Accepted);

        Assert.Equal(boundary, Section(state, side).Position);
        // The smallest step further from the side's own edge is outside.
        Rejected(state, side, new FixedVector2(boundary.X - Fixed.FromRaw(sign), Fixed.Zero));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DEP_001_a_setup_with_a_start_outside_the_sides_zone_is_refused(bool officer)
    {
        var sides = Setup(Plain).Sides;
        var inside = Plain.DefaultDeployment(0, 1)[0];
        var health = SectionTypeTable.LoadShipped().Get("riflemen").Health;
        var outside = new BrigadeSetup(new[] { new SectionSetup("riflemen", health, officer ? inside : At(0, 0), default) },
            new BattleOfficerSetup("generic", officer ? At(0, 0) : inside, default));

        Assert.Throws<ArgumentException>(() => new BattleSetup(new SideSetup("west", new[] { outside }), sides[1], Plain));
    }

    [Fact]
    public void DEP_001_nothing_is_fired_until_both_sides_have_finished_deploying()
    {
        var map = Plain;
        BrigadeSetup Gun(int side) => new(Brigade(map.DefaultDeployment(side, 1)[0]).Sections,
            new BattleOfficerSetup("generic", map.DefaultDeployment(side, 1)[0], default, playerControlled: side == 0));
        var state = Start(new BattleSetup(new SideSetup("west", new[] { Gun(0) }), new SideSetup("east", new[] { Gun(1) }), map));
        var fire = new IBattleCommand[] { new FireCommand(0, At(0, 0)), new OfficerFireCommand(0) };
        void Refused()
        {
            var before = state.ComputeHash();
            foreach (var command in fire)
            {
                var result = state.ApplyCommand(command);
                Assert.False(result.Accepted);
                Assert.Equal(BattleState.NotStarted, result.Reason);
            }
            Assert.Equal(before, state.ComputeHash());
        }

        Refused();
        Assert.Empty(state.Log);
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(0)).Accepted);
        Refused();
        Assert.True(state.ApplyCommand(new FinishDeployingCommand(1)).Accepted);

        Assert.Equal(0, state.Step);
        foreach (var command in fire) Assert.True(state.ApplyCommand(command).Accepted);
    }

    [Fact]
    public void DEP_001_a_map_without_zones_allows_firing_before_the_first_step()
    {
        var bare = new BattleMap(Plain.Min, Plain.Max, BattleEdge.West, BattleEdge.East);
        var state = Start(new BattleSetup(Setup(Plain).Sides[0], Setup(Plain).Sides[1], bare));

        var result = state.ApplyCommand(new FireCommand(0, At(0, 0)));

        Assert.True(result.Accepted, result.Reason);
    }
}
