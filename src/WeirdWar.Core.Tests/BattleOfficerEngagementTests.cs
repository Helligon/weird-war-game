using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleOfficerEngagementTests
{
    // 10 steps a second: an Officer walks 1 m a step. P-CMD-15 is 5 m and P-DAI-02 is not.
    private static readonly string Json = "{" + TestWeapons.Json("riflemen") +
        "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // Red: Sections 0 and 1, Officer 0 (uncontrolled) and Officer 1 (the player's). Blue: Section 2, Officer 2 far off.
    private static BattleSetup Setup() => new(
        new SideSetup("red", new[]
        {
            new BrigadeSetup(new[]
            {
                new SectionSetup("riflemen", 10, At(0, 20), default),
                new SectionSetup("riflemen", 10, At(0, -20), default),
            }, new BattleOfficerSetup("generic", At(0, 0), default, false), baseMorale: 100),
            new BrigadeSetup(Array.Empty<SectionSetup>(), new BattleOfficerSetup("generic", At(-200, 0), default, true)),
        }),
        new SideSetup("blue", new[] { new BrigadeSetup(new[] { new SectionSetup("riflemen", 10, At(15, 0), default) },
            new BattleOfficerSetup("generic", At(400, 400), default, true), baseMorale: 100) }),
        new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East));

    private static BattleState Battle() =>
        new BattleState(BattleSettings.Parse(Json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules).HoldFire().HoldStill();

    private static BattleOfficer Officer(BattleState state) => state.Officers.Single(o => o.Id == 0);

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Rejected(BattleState state, IBattleCommand command)
    {
        var before = state.ComputeHash();
        var logged = state.Log.Count;
        Assert.False(state.ApplyCommand(command).Accepted);
        Assert.Equal(before, state.ComputeHash());
        Assert.Equal(logged, state.Log.Count);
    }

    // The Officer's shots in one step, with it free to fire.
    private static List<BattleShot> Shots(BattleState state)
    {
        state.Advance();
        return state.Shots.Where(s => s.ShooterOfficerId == 0).ToList();
    }

    private static BattleState Armed() =>
        new BattleState(BattleSettings.Parse(Json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules).HoldStill();

    // Whether the Officer faces the point exactly: it has no spread of its own to turn it.
    private static bool Toward(BattleState state, int x, int y)
    {
        var to = At(x, y) - Officer(state).Position;
        return Officer(state).Facing.Equals(FixedAngle.Atan2(to.Y, to.X));
    }

    [Fact]
    public void CMD_018_an_uncontrolled_officer_given_target_fires_on_that_section_not_a_nearer_enemy()
    {
        var state = Armed();
        Section(state, 2).Position = At(15, 10);
        state.Officers.Single(o => o.Id == 2).Position = At(0, -3);
        Do(state, new OfficerTargetCommand(0, 2));

        Assert.NotEmpty(Shots(state));
        Assert.True(Officer(state).Facing.Raw != 0 && Officer(state).Facing.Raw < 1u << 30);
        Assert.Equal(At(0, 0), Officer(state).Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void CMD_018_a_friendly_or_unknown_target_is_rejected(int target) =>
        Rejected(Battle(), new OfficerTargetCommand(0, target));

    [Fact]
    public void CMD_018_CMD_009_an_officer_given_target_ground_fires_into_the_area()
    {
        var state = Armed();
        Do(state, new OfficerTargetGroundCommand(0, At(0, -10), Fixed.Zero));

        Assert.NotEmpty(Shots(state));
        Assert.True(Toward(state, 0, -10));
    }

    [Fact]
    public void CMD_018_CMD_009_target_ground_has_the_limits_a_section_has()
    {
        var state = Battle();
        var range = Officer(state).Weapon.Range;

        Rejected(state, new OfficerTargetGroundCommand(0, At(600, 0), Fixed.Zero));
        Rejected(state, new OfficerTargetGroundCommand(0, At(5, 0), Fixed.FromInt(-1)));
        Rejected(state, new OfficerTargetGroundCommand(0, At(5, 0), Fixed.FromInt(range + 1)));
        Do(state, new OfficerTargetGroundCommand(0, At(5, 0), Fixed.FromInt(range)));
    }

    [Fact]
    public void CMD_018_CMD_010_a_protecting_officer_keeps_P_CMD_15_in_front_of_its_ward()
    {
        var state = Battle();
        Do(state, new OfficerProtectCommand(0, 1));

        for (var i = 0; i < 60; i++) state.Advance();

        // 5 m from (0, -20) towards Section 2 at (15, 0).
        Assert.Equal(At(3, -16), Officer(state).Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(99)]
    public void CMD_018_CMD_010_an_officer_protects_only_an_allied_section_still_in_battle(int ward)
    {
        var state = Battle();
        if (ward == 0) Section(state, 0).Damage(Section(state, 0).Health);
        Rejected(state, new OfficerProtectCommand(0, ward));
    }

    [Fact]
    public void CMD_010_an_officer_cannot_protect_a_section_that_is_protecting()
    {
        var state = Battle();
        Do(state, new ProtectCommand(0, 1));

        Rejected(state, new OfficerProtectCommand(0, 0));
    }

    [Fact]
    public void CMD_010_a_section_protected_by_an_officer_cannot_protect_until_the_order_is_dropped()
    {
        var state = Battle();
        Do(state, new OfficerProtectCommand(0, 0));

        Rejected(state, new ProtectCommand(0, 1));

        Do(state, new OfficerTargetCommand(0, 2));
        Do(state, new ProtectCommand(0, 1));
    }

    [Fact]
    public void CMD_018_CMD_008_an_officer_with_waypoints_and_a_target_moves_first()
    {
        var state = Battle();
        Do(state, new OfficerWaypointsCommand(0, At(0, 3)));
        Do(state, new OfficerProtectCommand(0, 1));
        state.Advance();
        Assert.Equal(At(0, 1), Officer(state).Position);

        Do(state, new OfficerTargetCommand(0, 2));
        state.Advance();
        Assert.Equal(At(0, 2), Officer(state).Position);
    }

    [Fact]
    public void CMD_018_an_officer_taken_by_a_player_drops_its_engagement_order()
    {
        var state = Battle();
        Do(state, new OfficerProtectCommand(0, 0));

        var player = state.Officers.Single(o => o.Id == 1);
        player.Damage(player.Health);

        Assert.True(Officer(state).IsPlayerControlled);
        Assert.Null(Officer(state).Protected);
        Do(state, new ProtectCommand(0, 1));
    }

    [Fact]
    public void CMD_004_DAI_007_a_handed_over_officer_fires_by_itself_at_the_ai_rate()
    {
        var state = Armed();
        var player = state.Officers.Single(o => o.Id == 1);
        player.Position = At(10, 0);
        state.Advance();
        Assert.DoesNotContain(state.Shots, s => s.ShooterOfficerId == 1);

        Do(state, new OfficerHandOverCommand(1));
        state.Advance();

        Assert.Contains(state.Shots, s => s.ShooterOfficerId == 1);
        // P-DAI-06: slower than the weapon.
        Assert.True(player.NextFiringStep - state.Step > player.FiringInterval);
    }

    private static void Destroy(BattleSection section) => section.Damage(section.Health);

    [Fact]
    public void CMD_018_DAI_005_a_target_order_lapses_when_its_section_is_destroyed()
    {
        var state = Battle();
        Do(state, new OfficerTargetCommand(0, 2));
        state.Advance();
        Assert.Equal(At(0, 0), Officer(state).Position);
        // Another enemy, so that the battle goes on (VIC-001).
        state.Officers.Single(o => o.Id == 2).Position = At(15, 0);
        Destroy(Section(state, 2));
        var away = (Officer(state).Position - Section(state, 0).Position).Length;

        state.Advance();

        // Back to DAI-005: it walks to keep in front of Section 0, the nearest friendly one.
        Assert.True((Officer(state).Position - Section(state, 0).Position).Length < away);
    }

    [Fact]
    public void CMD_018_DAI_005_a_protect_order_lapses_when_its_section_is_destroyed()
    {
        var state = Battle();
        Do(state, new OfficerProtectCommand(0, 1));
        state.Advance();
        Destroy(Section(state, 1));

        for (var i = 0; i < 100; i++) state.Advance();

        // DAI-005: it now keeps P-DAI-02 in front of Section 0.
        var offset = Officer(state).Position - Section(state, 0).Position;
        Assert.InRange((offset.Length - state.Settings.OfficerProtectDistance).Raw, -Fixed.One.Raw, Fixed.One.Raw);
    }

    [Fact]
    public void CMD_010_a_dead_officer_no_longer_stops_its_ward_protecting()
    {
        var state = Battle();
        Do(state, new OfficerProtectCommand(0, 0));
        Rejected(state, new ProtectCommand(0, 1));

        Officer(state).Damage(Officer(state).Health);

        Do(state, new ProtectCommand(0, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CMD_018_CMD_011_fall_back_drops_the_engagement_order(int order)
    {
        var state = Battle();
        Do(state, order == 0 ? new OfficerTargetCommand(0, 2)
            : order == 1 ? new OfficerTargetGroundCommand(0, At(5, 0), Fixed.Zero)
            : new OfficerProtectCommand(0, 0));

        Do(state, new OfficerFallBackCommand(0));

        Assert.Null(Officer(state).Target);
        Assert.Null(Officer(state).GroundTarget);
        Assert.Null(Officer(state).Protected);
    }

    [Fact]
    public void MUL_017_officer_engagement_orders_are_logged_hashed_and_replayed()
    {
        BattleState Fresh() => new(BattleSettings.Parse(Json), 1, Setup(), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules);
        var state = Fresh();
        var before = state.ComputeHash();
        Do(state, new OfficerTargetCommand(0, 2));
        Assert.NotEqual(before, state.ComputeHash());
        Do(state, new OfficerTargetGroundCommand(0, At(5, 5), Fixed.One));
        Do(state, new OfficerProtectCommand(0, 1));
        state.Advance();

        var text = BattleLogFile.Write(state);

        Assert.Contains("officertarget 0 2", text);
        Assert.Contains("officertargetground 0 ", text);
        Assert.Contains("officerprotect 0 1", text);
        var replayed = BattleLogFile.Replay(text, BattleSettings.Parse(Json), SectionTypeTable.LoadShipped(), TestHits.Shipped,
            TestHits.Rules);
        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }
}
