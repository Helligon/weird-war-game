using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleTargetingTests
{
    // 10 steps a second: one unit of distance per step walking, one firing every 10 steps, no spread.
    private const string Json =
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"heavy-infantry\":2000,\"field-gun\":2000,\"officer\":2000}," +
        "\"P-CMD-10\":{\"riflemen\":1000,\"heavy-infantry\":1000,\"field-gun\":1000,\"officer\":1000}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"heavy-infantry\":\"rifle\",\"field-gun\":\"rifle\",\"officer\":\"rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":50},\"P-CMD-06\":{\"rifle\":60},\"P-CMD-07\":{\"rifle\":0},\"P-CMD-08\":0," +
        "\"P-CMD-11\":{\"rifle\":1},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":1},\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200," +
        "\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":-1,\"casualty-health-percent\":2,\"friendly-destroyed\":-10,\"friendly-routed\":-5,\"enemy-destroyed\":5,\"officer-death\":-10,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":20,\"P-ROS-02\":{\"health-per-minute\":60,\"reach\":10},\"P-HIE-02\":{\"officer\":6}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // A Section of one Unit.
    private static SectionSetup One(string type, int x, int y) =>
        new(type, SectionTypeTable.LoadShipped().Get(type).HealthPerUnit, At(x, y), default);

    private static SectionSetup Rifles(int x, int y) => One("riflemen", x, y);

    // Section ids run through red then blue, in the order given.
    private static BattleState Battle(SectionSetup[] red, SectionSetup[] blue, FixedVector2? blueOfficer = null, ulong seed = 1,
        CoverObject[]? cover = null)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, cover ?? Array.Empty<CoverObject>());
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(red, new BattleOfficerSetup("generic", At(-400, -400), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(blue.OrBystander(500, -500), new BattleOfficerSetup("generic", blueOfficer ?? At(400, 400), default, playerControlled: true)) }),
            map);
        return new BattleState(BattleSettings.Parse(Json), seed, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
    }

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    // Steps the battle and returns every shot of one Section.
    private static List<BattleShot> Run(BattleState state, int steps, int shooter = 0)
    {
        var shots = new List<BattleShot>();
        for (var i = 0; i < steps; i++)
        {
            state.Advance();
            shots.AddRange(state.Shots.Where(s => s.ShooterSectionId == shooter));
        }
        return shots;
    }

    private static void Rejected(BattleState state, IBattleCommand command)
    {
        var before = state.ComputeHash();
        Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(before, state.ComputeHash());
        Assert.Empty(state.Log);
    }

    [Fact]
    public void CMD_008_a_section_fires_at_its_target_whenever_it_can()
    {
        // The nearer Section is not the target and is off the line of fire.
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(0, 20), One("heavy-infantry", 30, 0) }).HoldFire(1, 2);
        // With no order it takes the nearest (DAI-006).
        Assert.Same(Section(state, 1), Assert.Single(Run(state, 5)).Section);

        Do(state, new TargetCommand(0, 2));
        var shots = Run(state, 21);

        Assert.Equal(2, shots.Count); // at steps 11 and 21
        Assert.All(shots, s => Assert.Same(Section(state, 2), s.Section));
        Assert.Same(Section(state, 2), Section(state, 0).Target);
        Assert.Equal(At(0, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_008_a_target_with_an_even_number_of_units_is_aimed_at_a_unit_not_the_gap()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { new SectionSetup("riflemen", 4, At(30, 0), default) });
        Do(state, new TargetCommand(0, 1));

        Assert.Same(Section(state, 1), Assert.Single(Run(state, 1)).Section);
    }

    [Fact]
    public void CMD_008_a_target_out_of_range_is_not_fired_at_until_it_is_in_range()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(60, 0) }).HoldStill(1);
        Do(state, new TargetCommand(0, 1));
        Assert.Empty(Run(state, 20));
        Assert.Equal(At(0, 0), Section(state, 0).Position);

        Do(state, new MoveCommand(1, At(40, 0)));
        Assert.NotEmpty(Run(state, 30));
    }

    [Fact]
    public void CMD_008_waypoints_and_a_pending_stop_come_before_the_target()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { One("heavy-infantry", 30, 0) });
        Do(state, new MoveCommand(0, At(0, 10)));
        Do(state, new StopCommand(0));
        Do(state, new TargetCommand(0, 1));

        Assert.True(Section(state, 0).StopPending);
        Assert.NotEmpty(Run(state, 10)); // riflemen fire on the move (CMD-019)
        Assert.Equal(At(0, 10), Section(state, 0).Position);
        Assert.Equal(SectionOrder.Holding, Section(state, 0).Order);
        Run(state, 10);
        Assert.Equal(At(0, 10), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_008_a_heavy_section_finishes_its_move_before_it_fires()
    {
        var state = Battle(new[] { One("heavy-infantry", 0, 0) }, new[] { Rifles(30, 0) });
        Do(state, new TargetCommand(0, 1));
        Do(state, new MoveCommand(0, At(0, 10)));

        Assert.Empty(Run(state, 9));
        Assert.Single(Run(state, 1));
    }

    [Fact]
    public void CMD_008_only_a_live_enemy_section_can_be_targeted()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 10) }, new[] { Rifles(30, 0) });
        Rejected(state, new TargetCommand(0, 1));
        Rejected(state, new TargetCommand(0, 0));
        Section(state, 2).Damage(Section(state, 2).Health);
        Rejected(state, new TargetCommand(0, 2));
    }

    [Theory]
    [InlineData("field-gun")]
    [InlineData("riflemen")]
    [InlineData("heavy-infantry")]
    public void CMD_009_any_section_may_target_ground_and_its_fire_goes_into_that_area(string type)
    {
        var state = Battle(new[] { One(type, 0, 0) }, Array.Empty<SectionSetup>());
        var centre = At(30, 0);
        Do(state, new TargetGroundCommand(0, centre, Fixed.FromInt(5)));
        var shots = Run(state, 200);

        Assert.Equal(20, shots.Count);
        Assert.True(shots.Select(s => s.Direction).Distinct().Count() > 1);
        // Every line of fire passes within the radius of the centre.
        Assert.All(shots, s => Assert.True(Fixed.Abs(FixedVector2.Cross(centre - s.Origin,
            new FixedVector2(s.Direction.Cos(), s.Direction.Sin()))) <= Fixed.FromInt(5)));
    }

    [Fact]
    public void CMD_009_ground_fire_is_direct_and_hits_what_stands_in_the_way()
    {
        var state = Battle(new[] { One("field-gun", 0, 0) }, new[] { Rifles(10, 0) });
        Do(state, new TargetGroundCommand(0, At(30, 0), Fixed.Zero));

        Assert.Same(Section(state, 1), Assert.Single(Run(state, 1)).Section);
    }

    [Fact]
    public void CMD_009_an_area_off_the_map_or_with_a_bad_radius_is_rejected()
    {
        var state = Battle(new[] { Rifles(0, 0) }, Array.Empty<SectionSetup>());
        Rejected(state, new TargetGroundCommand(0, At(501, 0), Fixed.One));
        Rejected(state, new TargetGroundCommand(0, At(30, 0), Fixed.FromInt(-1)));
        Rejected(state, new TargetGroundCommand(0, At(30, 0), Fixed.FromInt(51)));
    }

    // Far enough east that nothing reaches it, so it only sets which way a protector stands.
    private static readonly FixedVector2 FarEast = At(400, 0);

    [Theory]
    [InlineData(0)] // the protector is looked at before its ward
    [InlineData(1)] // and after it
    public void CMD_010_a_protector_stands_between_its_moving_ward_and_the_enemy(int protector)
    {
        var ward = 1 - protector;
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 0) }, Array.Empty<SectionSetup>(), blueOfficer: FarEast).HoldStill(ward);
        Do(state, new ProtectCommand(protector, ward));
        Run(state, 5);
        Assert.Equal(At(5, 0), Section(state, protector).Position); // P-CMD-15 from the ward, towards the enemy

        Do(state, new MoveCommand(ward, At(-20, 0)));
        for (var i = 0; i < 20; i++)
        {
            state.Advance();
            Assert.Equal(Section(state, ward).Position + At(5, 0), Section(state, protector).Position);
        }
        Assert.Equal(At(-15, 0), Section(state, protector).Position);
    }

    [Fact]
    public void CMD_010_a_protector_moves_round_its_ward_as_the_nearest_enemy_changes()
    {
        var state = Battle(new[] { Rifles(5, 0), Rifles(0, 0) }, new[] { Rifles(100, 0), Rifles(0, 200) },
            blueOfficer: At(-400, 400)).HoldStill(1, 2, 3);
        Do(state, new ProtectCommand(0, 1));
        Run(state, 3);
        Assert.Equal(At(5, 0), Section(state, 0).Position);

        Section(state, 2).Damage(Section(state, 2).Health);
        Run(state, 20);
        Assert.Equal(At(0, 5), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_a_protector_only_walks_and_is_left_behind_by_a_sprinting_ward()
    {
        var state = Battle(new[] { Rifles(5, 0), Rifles(0, 0) }, Array.Empty<SectionSetup>(), blueOfficer: FarEast);
        Do(state, new ProtectCommand(0, 1));
        Do(state, new MoveCommand(1, true, At(100, 0)));

        for (var i = 1; i <= 20; i++)
        {
            state.Advance();
            Assert.True(Section(state, 0).Position.X <= Fixed.FromInt(5 + i)); // never more than a walking step
        }
        Assert.Equal(At(40, 0), Section(state, 1).Position);
        Assert.Equal(At(25, 0), Section(state, 0).Position);
    }

    // The step that removes the last enemy also ends the battle (VIC-001), so no step after it is taken: ask the
    // Section for its Protect steps directly.
    private static void NoEnemyLeft(BattleSection protector, int steps)
    {
        for (var i = 0; i < steps; i++) protector.Follow(Fixed.FromInt(5), Array.Empty<FixedVector2>());
    }

    [Fact]
    public void CMD_010_with_no_enemy_left_a_protector_moves_to_the_nearest_cover_and_takes_it()
    {
        var near = new CoverObject(At(10, -1), At(12, 1));
        var state = Battle(new[] { Rifles(0, 0), Rifles(-20, 0) }, new[] { Rifles(300, 0) },
            cover: new[] { new CoverObject(At(-40, -1), At(-38, 1)), near });
        Do(state, new ProtectCommand(0, 1));

        NoEnemyLeft(Section(state, 0), 30);
        // Next to the cover (P-CMD-04, 3 m), not in it.
        Assert.Equal(At(7, 0), Section(state, 0).Position);
        Assert.Same(near, Section(state, 0).Cover);
    }

    [Fact]
    public void CMD_010_with_no_enemy_and_no_cover_a_protector_stays_where_it_is()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(20, 0) }, Array.Empty<SectionSetup>());
        Do(state, new ProtectCommand(0, 1));

        NoEnemyLeft(Section(state, 0), 5);
        Assert.Equal(At(0, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_the_place_to_stand_is_never_off_the_map()
    {
        var state = Battle(new[] { Rifles(490, 0), Rifles(498, 0) }, new[] { Rifles(500, 0) }).HoldFire().HoldStill(1, 2);
        Do(state, new ProtectCommand(0, 1));

        Run(state, 20);
        Assert.Equal(At(500, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_a_protector_ends_a_hold_to_follow_but_a_later_stop_or_move_comes_first()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(20, 0) }, Array.Empty<SectionSetup>(), blueOfficer: FarEast).HoldStill(1);
        Do(state, new StopCommand(0));
        Do(state, new ProtectCommand(0, 1));
        Run(state, 3);
        Assert.Equal(At(3, 0), Section(state, 0).Position);

        Do(state, new StopCommand(0));
        Run(state, 3);
        Assert.Equal(At(3, 0), Section(state, 0).Position);

        Do(state, new MoveCommand(0, At(3, 2)));
        Run(state, 2);
        Assert.Equal(At(3, 2), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_protect_clears_a_pending_stop_so_the_section_follows_after_its_waypoints()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(20, 0) }, Array.Empty<SectionSetup>(), blueOfficer: FarEast).HoldStill(1);
        Do(state, new MoveCommand(0, At(2, 0)));
        Do(state, new StopCommand(0));
        Do(state, new ProtectCommand(0, 1));
        Assert.False(Section(state, 0).StopPending);

        Run(state, 30);
        Assert.Equal(At(25, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_a_heavy_protector_does_not_fire_while_keeping_up()
    {
        var state = Battle(new[] { One("heavy-infantry", 0, 0), Rifles(10, 0) }, new[] { Rifles(40, 0) }).HoldStill(1, 2);
        Do(state, new ProtectCommand(0, 1));

        Assert.Empty(Run(state, 15));
        Assert.NotEmpty(Run(state, 1));
    }

    [Theory]
    [InlineData(20, 20)]
    [InlineData(-20, 20)]
    [InlineData(-17, -23)]
    [InlineData(23, -31)]
    public void CMD_010_a_heavy_protector_closing_diagonally_arrives_and_then_fires(int x, int y)
    {
        var state = Battle(new[] { One("heavy-infantry", 0, 0), Rifles(x, y) }, new[] { new SectionSetup("riflemen", SectionTypeTable.LoadShipped().Get("riflemen").Health, At(x, y + 30), default) })
            .HoldFire(1, 2).HoldStill(1, 2);
        Do(state, new ProtectCommand(0, 1));
        var shots = Run(state, 80);

        Assert.Equal(At(x, y + 5), Section(state, 0).Position);
        Assert.NotEmpty(shots);
    }

    [Fact]
    public void CMD_010_a_protector_engages_the_nearest_enemy_in_reach_and_does_not_chase()
    {
        var state = Battle(new[] { Rifles(5, 0), Rifles(0, 0) }, new[] { Rifles(30, 0), Rifles(0, 40), Rifles(200, 0) }).HoldFire(1, 2, 3, 4).HoldStill(1, 2, 3, 4);
        Do(state, new ProtectCommand(0, 1));

        Assert.Same(Section(state, 2), Assert.Single(Run(state, 1)).Section);
        Section(state, 2).Damage(Section(state, 2).Health);
        Run(state, 20);
        Assert.Same(Section(state, 3), Assert.Single(Run(state, 10)).Section);
        Section(state, 3).Damage(Section(state, 3).Health);
        Run(state, 20);
        Assert.Empty(Run(state, 30));
        Assert.Equal(At(5, 0), Section(state, 0).Position);
    }

    [Fact]
    public void CMD_010_an_enemy_officer_in_reach_is_engaged_too()
    {
        var state = Battle(new[] { Rifles(5, 0), Rifles(0, 0) }, Array.Empty<SectionSetup>(), blueOfficer: At(20, 0)).HoldStill(1);
        Do(state, new ProtectCommand(0, 1));

        Assert.Equal(ShotHitKind.Officer, Assert.Single(Run(state, 1)).Kind);
    }

    // Three red Sections, still and silent, so any of them can be ordered about.
    private static BattleState Three() =>
        Battle(new[] { Rifles(0, 0), Rifles(0, 10), Rifles(0, 20) }, new[] { Rifles(300, 0) }).HoldFire().HoldStill();

    private static void Refused(BattleState state, IBattleCommand command)
    {
        var (hash, logged) = (state.ComputeHash(), state.Log.Count);
        Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(hash, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    [Theory]
    [InlineData(0)] // back at its own protector
    [InlineData(2)] // or at anyone else
    public void CMD_010_a_protected_section_cannot_protect(int other)
    {
        var state = Three();
        Do(state, new ProtectCommand(0, 1));

        Refused(state, new ProtectCommand(1, other));
    }

    [Fact]
    public void CMD_010_a_section_that_is_protecting_cannot_be_protected()
    {
        var state = Three();
        Do(state, new ProtectCommand(1, 2));

        Refused(state, new ProtectCommand(0, 1));
    }

    [Fact]
    public void CMD_010_a_ward_can_be_shared_and_the_same_protect_given_again()
    {
        var state = Three();
        Do(state, new ProtectCommand(0, 2));
        Do(state, new ProtectCommand(1, 2));
        Do(state, new ProtectCommand(0, 2));

        Assert.Same(Section(state, 2), Section(state, 0).Protected);
    }

    [Theory]
    [InlineData("target")]
    [InlineData("fallback")]
    [InlineData("destroyed")]
    [InlineData("routs")]
    public void CMD_010_a_section_is_no_longer_protected_once_its_protector_stops(string how)
    {
        var state = Three();
        Do(state, new ProtectCommand(0, 1));
        switch (how)
        {
            case "target": Do(state, new TargetCommand(0, 3)); break;
            case "fallback": Do(state, new FallBackCommand(0)); break;
            case "destroyed": Section(state, 0).Damage(Section(state, 0).Health); break;
            default: Section(state, 0).Rout(); break;
        }

        Do(state, new ProtectCommand(1, 2));
    }

    [Fact]
    public void CMD_010_a_protector_whose_ward_is_gone_can_be_protected()
    {
        var state = Three();
        Do(state, new ProtectCommand(1, 2));
        Section(state, 2).Damage(Section(state, 2).Health);

        Do(state, new ProtectCommand(0, 1));
    }

    [Fact]
    public void CMD_010_only_another_live_allied_section_can_be_protected()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 10) }, new[] { Rifles(30, 0) });
        Rejected(state, new ProtectCommand(0, 0));
        Rejected(state, new ProtectCommand(0, 2));
        Section(state, 1).Damage(Section(state, 1).Health);
        Rejected(state, new ProtectCommand(0, 1));
    }

    [Fact]
    public void CMD_010_a_new_engagement_order_replaces_the_last_and_CMD_011_fall_back_drops_it()
    {
        var state = Battle(new[] { Rifles(0, 0), Rifles(0, 10) }, new[] { Rifles(30, 0) });
        var section = Section(state, 0);
        Do(state, new TargetCommand(0, 2));
        Do(state, new TargetGroundCommand(0, At(10, 0), Fixed.One));
        Assert.Null(section.Target);
        Assert.NotNull(section.GroundTarget);
        Do(state, new ProtectCommand(0, 1));
        Assert.Null(section.GroundTarget);
        Do(state, new FallBackCommand(0));
        Assert.Null(section.Protected);
    }

    [Fact]
    public void CMD_016_a_target_or_protect_naming_a_section_that_does_not_exist_is_rejected()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(30, 0) });
        Rejected(state, new TargetCommand(0, 9));
        Rejected(state, new TargetCommand(9, 1));
        Rejected(state, new ProtectCommand(0, 9));
        Rejected(state, new ProtectCommand(9, 0));
        Rejected(state, new TargetGroundCommand(9, At(1, 0), Fixed.One));
    }

    [Fact]
    public void MUL_015_engagement_orders_replay_and_are_hashed()
    {
        BattleState Start(ulong seed) => Battle(new[] { Rifles(0, 0), Rifles(0, 10) }, new[] { Rifles(30, 0), TestBystander.At(500, -500) }, seed: seed);
        var state = Start(3);
        var unordered = state.ComputeHash();
        Do(state, new TargetGroundCommand(0, At(30, 0), Fixed.FromInt(5)));
        Do(state, new ProtectCommand(1, 0));
        Assert.NotEqual(unordered, state.ComputeHash());
        Run(state, 25);

        var again = Start(3);
        foreach (var entry in state.Log) Do(again, entry.Command);
        Run(again, 25);
        Assert.Null(again.Report);

        Assert.Equal(state.ComputeHash(), again.ComputeHash());
    }

    [Fact]
    public void DLV_014_the_protect_distance_comes_from_data()
    {
        Assert.True(BattleSettings.LoadShipped().ProtectDistance > Fixed.Zero);
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"P-CMD-15\"", "\"other\"")));
    }

    [Fact]
    public void DAI_006_opposing_Sections_on_the_same_point_both_fire_and_hit()
    {
        var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(0, 0) });
        var (red, blue) = (Section(state, 0), Section(state, 1));
        var (redHealth, blueHealth) = (red.Health, blue.Health);

        state.Advance();

        Assert.Equal(new[] { 0, 1 }, state.Shots.Select(s => s.ShooterSectionId).OrderBy(id => id));
        Assert.True(red.Health < redHealth);
        Assert.True(blue.Health < blueHealth);
    }

    [Fact]
    public void DAI_006_a_Unit_standing_on_the_aim_point_at_its_Sections_centre_fires_the_way_the_Section_faces()
    {
        var west = FixedAngle.FromDegrees(180);
        var shooter = new SectionSetup("riflemen", Rifles(0, 0).Health, At(0, 0), west);
        var state = Battle(new[] { shooter }, new[] { Rifles(0, 0) }).HoldFire(1);

        Assert.Equal(west, Assert.Single(Run(state, 1)).Direction);
    }

    [Fact]
    public void CMD_010_a_protector_whose_place_is_an_enemys_point_fires_on_it()
    {
        // The edge of the map puts the protector on the enemy (500,0).
        var state = Battle(new[] { Rifles(490, 0), Rifles(498, 0) }, new[] { Rifles(500, 0), TestBystander.At(-500, -500) }).HoldFire(1, 2).HoldStill(1, 2);
        Do(state, new ProtectCommand(0, 1));
        Run(state, 20);
        Assert.Equal(At(500, 0), Section(state, 0).Position);

        var health = Section(state, 2).Health;
        var shots = Run(state, 20);

        Assert.NotEmpty(shots);
        Assert.True(Section(state, 2).IsDestroyed || Section(state, 2).Health < health);
        Assert.Null(state.Report);
    }

    [Fact]
    public void VIC_001_a_battle_between_Sections_on_the_same_point_ends_and_replays_the_same()
    {
        BattleState Fought()
        {
            var state = Battle(new[] { Rifles(0, 0) }, new[] { Rifles(0, 0) });
            for (var i = 0; i < 600 && state.Report == null; i++) state.Advance();
            return state;
        }

        var first = Fought();
        Assert.NotNull(first.Report);
        Assert.Equal(first.ComputeHash(), Fought().ComputeHash());
    }

    [Fact]
    public void DAI_005_an_uncontrolled_Officer_fires_on_an_enemy_on_the_same_point()
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, Array.Empty<CoverObject>());
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(Array.Empty<SectionSetup>(), new BattleOfficerSetup("generic", At(0, 0), default)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(new[] { Rifles(0, 0) }, new BattleOfficerSetup("generic", At(400, 400), default, playerControlled: true)) }),
            map);
        var state = new BattleState(BattleSettings.Parse(Json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules)
            .HoldFire(0);
        var health = Section(state, 0).Health;

        state.Advance();

        Assert.Single(state.Shots);
        Assert.True(Section(state, 0).IsDestroyed || Section(state, 0).Health < health);
    }
}
