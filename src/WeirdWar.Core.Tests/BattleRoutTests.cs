using System.Reflection;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleRoutTests
{
    // Riflemen walk 1.5 m a second, 30 steps a second.
    private static readonly string Json =
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static readonly int Full =
        SectionTypeTable.LoadShipped().Get("riflemen").MaxUnits * SectionTypeTable.LoadShipped().Get("riflemen").HealthPerUnit;

    private static BrigadeSetup Brigade(params FixedVector2[] positions) => new(
        positions.Select(p => new SectionSetup("riflemen", Full, p, default)).ToArray(),
        new BattleOfficerSetup("generic", At(0, 90), default, playerControlled: true), baseMorale: 50);

    private static BattleRules Rules(string id, string value) => new(ParameterTable.Parse(string.Join("\n",
        File.ReadAllLines(ParameterTable.ShippedPath("parameters.txt"))
            .Select(line => line.StartsWith(id + " ") ? id + " = " + value : line))));

    // Red (West edge): Sections 0, 1 (20 m off), 2 (21 m off). Blue (East edge): 3 and 4.
    private static BattleState Battle(BattleRules? rules = null, ulong seed = 1, params DefenceArea[] defences) => new(BattleSettings.Parse(Json), seed,
        new BattleSetup(
            new SideSetup("red", new[] { Brigade(At(-97, 0), At(-97, 20), At(-97, -21)) }),
            new SideSetup("blue", new[] { Brigade(At(-60, 0), At(50, -60)) }),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East, defences)),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, rules ?? TestHits.Rules);

    private static ulong AfterOneDraw(ulong position)
    {
        var random = new SeededRandom(position);
        random.NextUInt64();
        return random.Position;
    }

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Run(BattleState state, int steps)
    {
        for (var i = 0; i < steps; i++) state.Advance();
    }

    // Morale 0 makes the chance 100%, so the next event routs for certain.
    private static void Rout(BattleState state, int id)
    {
        var section = Section(state, id);
        section.ChangeMorale(-section.Morale);
        section.Shake(-1);
        Assert.True(section.IsRouting);
    }

    [Theory]
    [InlineData(45, 0)]
    [InlineData(20, 0)]
    [InlineData(19, 5)]
    [InlineData(10, 50)]
    [InlineData(4, 80)]
    [InlineData(0, 100)]
    public void MOR_007_MOR_008_the_rout_chance_grows_below_the_threshold(int morale, int chance)
    {
        Assert.Equal(chance, new RoutRules(ParameterTable.LoadShipped()).Chance(morale));
    }

    [Fact]
    public void MOR_011_P_MOR_02_P_MOR_03_the_chance_follows_the_data()
    {
        Assert.Equal(0, Rules("P-MOR-02", "10").Rout().Chance(10));
        Assert.Equal(55, Rules("P-MOR-02", "10").Rout().Chance(9));
        Assert.Equal(62, Rules("P-MOR-03", "2").Rout().Chance(19));
    }

    [Fact]
    public void MOR_010_an_event_below_the_threshold_rolls_once()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-31);
        var before = state.Random.Position;

        Section(state, 0).Shake(-1);

        Assert.Equal(AfterOneDraw(before), state.Random.Position);
    }

    [Fact]
    public void MOR_010_casualties_below_the_threshold_roll_once()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-31);
        var before = state.Random.Position;

        Section(state, 0).Damage(Fixed.FromInt(Full / 10));

        Assert.Equal(AfterOneDraw(before), state.Random.Position);
    }

    [Fact]
    public void MOR_010_an_event_that_raises_morale_below_the_threshold_does_not_roll()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-45);
        // Section 0 fired on the enemy that is destroyed, so it gains morale (MOR-019).
        Section(state, 3).MarkFiredOnBy(0);
        var before = state.Random.Position;

        Section(state, 3).Damage(Section(state, 3).Health);

        Assert.Equal(10, Section(state, 0).Morale);
        Assert.Equal(before, state.Random.Position);
        Assert.False(Section(state, 0).IsRouting);
    }

    [Fact]
    public void MOR_007_MOR_010_an_event_at_the_threshold_does_not_roll()
    {
        var state = Battle();
        Section(state, 0).ChangeMorale(-29);
        var before = state.Random.Position;

        Section(state, 0).Shake(-1);

        Assert.Equal(before, state.Random.Position);
        Assert.False(Section(state, 0).IsRouting);
    }

    [Fact]
    public void MOR_010_time_and_natural_recovery_do_not_roll()
    {
        var state = Battle().HoldFire();
        Section(state, 0).ChangeMorale(-50);
        var before = state.Random.Position;

        Run(state, 90);

        Assert.Equal(3, Section(state, 0).Morale);
        Assert.Equal(before, state.Random.Position);
        Assert.False(Section(state, 0).IsRouting);
    }

    [Fact]
    public void MOR_009_VIC_002_a_routing_section_leaves_by_its_own_edge()
    {
        var state = Battle();
        Assert.True(state.ApplyCommand(new MoveCommand(0, At(0, 0))).Accepted);
        Assert.True(state.ApplyCommand(new TargetCommand(0, 3)).Accepted);

        Rout(state, 0);

        Assert.Equal(new[] { At(-100, 0) }, Section(state, 0).Waypoints);
        Assert.Null(Section(state, 0).Target);
        Assert.NotNull(Section(state, 0).CannotFire(state.Step));
        Run(state, 59);
        Assert.False(Section(state, 0).HasEscaped);
        Run(state, 2);
        Assert.True(Section(state, 0).HasEscaped);
        Assert.False(Section(state, 0).IsRouting);
        Assert.Equal(At(-100, 0), Section(state, 0).Position);
    }

    [Theory]
    [InlineData(BattleEdge.North, 0, 0, 40)]
    [InlineData(BattleEdge.North, 1, 0, -40)]
    [InlineData(BattleEdge.South, 0, 0, -40)]
    [InlineData(BattleEdge.South, 1, 0, 40)]
    [InlineData(BattleEdge.East, 0, 54, 0)]
    [InlineData(BattleEdge.West, 0, -54, 0)]
    public void DEP_007_MOR_009_a_routing_section_leaves_by_its_own_sides_edge_of_the_unturned_108_by_80_map(
        BattleEdge attacker, int side, int x, int y)
    {
        var map = BattleMapPieces.LoadShipped().Generate(WeirdWar.Core.Maps.TerrainType.Open, 7, attackerEdge: attacker);
        var places = new[] { map.DefaultDeployment(0, 2), map.DefaultDeployment(1, 2) };
        BrigadeSetup Side(int i) => new(new[] { new SectionSetup("riflemen", Full, places[i][0], default) },
            new BattleOfficerSetup("generic", places[i][1], default, playerControlled: i == 0), baseMorale: 50);
        var state = new BattleState(BattleSettings.Parse(Json), 1,
            new BattleSetup(new SideSetup("red", new[] { Side(0) }), new SideSetup("blue", new[] { Side(1) }), map),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        var id = state.Sides[side].Brigades[0].Sections[0].Id;
        var before = Section(state, id).Position;

        Rout(state, id);

        // Straight across to the edge: the other coordinate stays.
        Assert.Equal(new[] { new FixedVector2(x == 0 ? before.X : Fixed.FromInt(x), y == 0 ? before.Y : Fixed.FromInt(y)) },
            Section(state, id).Waypoints);
    }

    [Fact]
    public void MOR_009_a_routing_section_takes_no_orders()
    {
        var state = Battle();
        Rout(state, 0);

        foreach (var order in new SectionCommand[]
            { new MoveCommand(0, At(0, 0)), new StopCommand(0), new ClearWaypointsCommand(0), new FireCommand(0, At(-60, 0)) })
            Assert.False(state.ApplyCommand(order).Accepted);
        Assert.Empty(state.Log);
    }

    // Red Section 0 starts at the middle, 100 m from its own West edge.
    private static BattleState Field(CoverObject[]? cover = null, int baseMorale = 50, FixedVector2? officer = null,
        BattleRules? rules = null, string? settings = null, FixedVector2? enemy = null) => new BattleState(BattleSettings.Parse(settings ?? Json), 1,
        new BattleSetup(
            // Section 1 stays out of it, so that red is still in the battle when Section 0 routs (VIC-001).
            new SideSetup("red", new[] { new BrigadeSetup(new[]
                { new SectionSetup("riflemen", Full, At(0, 0), default), new SectionSetup("riflemen", Full, At(90, 90), default) },
                new BattleOfficerSetup("generic", officer ?? At(0, 90), default, playerControlled: true), baseMorale: baseMorale) }),
            new SideSetup("blue", new[] { Brigade(enemy ?? At(90, -90)) }),
            new BattleMap(At(-100, -100), At(100, 100), BattleEdge.West, BattleEdge.East, cover ?? Array.Empty<CoverObject>())),
        SectionTypeTable.LoadShipped(), TestHits.Shipped, rules ?? TestHits.Rules).HoldFire(1).HoldStill(1);

    private static CoverObject Block(int x, int y) => new(At(x, y), At(x + 4, y + 4));

    [Fact]
    public void MOR_012_a_routing_section_out_of_cover_does_not_recover()
    {
        var state = Field();
        Rout(state, 0);

        Run(state, 90);

        Assert.True(Section(state, 0).IsRouting);
        Assert.Equal(0, Section(state, 0).Morale);
    }

    [Theory]
    [InlineData(-14, 10)] // ahead and to one side
    [InlineData(-29, -2)] // 25 m off exactly
    public void MOR_012_P_MOR_08_it_detours_to_cover_on_its_way_and_waits_there(int x, int y)
    {
        var state = Field(new[] { Block(x, y) });
        Rout(state, 0);

        Run(state, 600);

        var section = Section(state, 0);
        Assert.NotNull(section.Cover);
        Assert.True(section.IsRouting);
        Assert.False(section.HasEscaped);
        Assert.Empty(section.Waypoints);
    }

    [Theory]
    [InlineData(-30, -2)] // 26 m off
    [InlineData(6, -2)] // behind it
    public void MOR_012_P_MOR_08_otherwise_it_keeps_running(int x, int y)
    {
        var state = Field(new[] { Block(x, y) });
        Rout(state, 0);

        Run(state, 1);

        Assert.Equal(new[] { At(-100, 0) }, Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_P_MOR_08_cover_coming_within_reach_on_the_run_is_taken()
    {
        var state = Field(new[] { Block(-60, 5) });
        Rout(state, 0);

        Run(state, 1500);

        Assert.NotNull(Section(state, 0).Cover);
        Assert.True(Section(state, 0).IsRouting);
    }

    [Fact]
    public void MOR_012_P_MOR_08_the_detour_distance_follows_the_data()
    {
        var state = Field(new[] { Block(-30, -2) }, rules: Rules("P-MOR-08", "26"));
        Rout(state, 0);

        Run(state, 1);

        Assert.Equal(new[] { At(-26, 0) }, Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_a_section_that_could_never_rally_does_not_stop_for_cover()
    {
        var state = Field(new[] { Block(-14, -2) }, baseMorale: 20);
        Rout(state, 0);

        Run(state, 1);

        Assert.Equal(new[] { At(-100, 0) }, Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_it_rallies_once_morale_climbs_above_the_threshold()
    {
        var state = Field(new[] { Block(-2, -2) });
        Rout(state, 0);
        var section = Section(state, 0);

        for (var i = 0; i < 3000 && section.Morale < 20; i++) state.Advance();
        Assert.Equal(20, section.Morale);
        Assert.True(section.IsRouting);
        for (var i = 0; i < 30 && section.IsRouting; i++) state.Advance();

        Assert.Equal(21, section.Morale);
        Assert.False(section.IsRouting);
        Assert.Equal(SectionOrder.DefaultBehaviour, section.Order);
        Assert.True(state.ApplyCommand(new MoveCommand(0, At(0, 0))).Accepted);
    }

    [Fact]
    public void MOR_012_a_gain_above_the_threshold_rallies_it_on_the_run()
    {
        var state = Field();
        Rout(state, 0);
        Run(state, 30);

        Section(state, 0).ChangeMorale(21);
        Run(state, 1);

        Assert.False(Section(state, 0).IsRouting);
        Assert.Empty(Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_it_recovers_faster_in_cover_near_a_friendly_officer()
    {
        var alone = Field(new[] { Block(-2, -2) });
        var led = Field(new[] { Block(-2, -2) }, officer: At(0, 10));
        Rout(alone, 0);
        Rout(led, 0);

        Run(alone, 150);
        Run(led, 150);

        Assert.Equal(5, Section(alone, 0).Morale);
        Assert.Equal(10, Section(led, 0).Morale);
    }

    // Section 0 routs standing in the block and waits there (MOR-012).
    private static BattleState Waiting(BattleRules? rules = null)
    {
        var state = Field(new[] { Block(-2, -2) }, rules: rules);
        Rout(state, 0);
        Run(state, 1);
        Assert.NotNull(Section(state, 0).Cover);
        Assert.Empty(Section(state, 0).Waypoints);
        return state;
    }

    private static void ShootAt(BattleState state, int id) => Section(state, id).TakeFire(state.Step);

    // P-MOR-10 is 3 s: 90 steps from the first shot.
    [Fact]
    public void MOR_012_P_MOR_10_shot_at_again_it_stays_for_the_wait_and_then_runs_on()
    {
        var state = Waiting();
        ShootAt(state, 0);
        Run(state, 30);
        ShootAt(state, 0);

        Run(state, 59);
        Assert.NotNull(Section(state, 0).Cover);
        Assert.Empty(Section(state, 0).Waypoints);
        Run(state, 1);

        var section = Section(state, 0);
        Assert.Null(section.Cover);
        Assert.True(section.IsRouting);
        Assert.Equal(new[] { At(-100, 0) }, section.Waypoints);
        // It does not turn back to the cover it was driven from.
        Run(state, 60);
        Assert.True(section.Position.X < Fixed.FromInt(-2));
        Assert.Equal(new[] { At(-100, 0) }, section.Waypoints);
    }

    [Fact]
    public void MOR_012_P_MOR_10_a_shot_on_the_last_step_of_the_wait_counts()
    {
        // Blue Section 2 is in range, and silent until the step the wait ends.
        var state = Field(new[] { Block(-2, -2) }, enemy: At(30, 0)).HoldFire(2).HoldStill(2);
        Rout(state, 0);
        Run(state, 1);
        ShootAt(state, 0);
        Run(state, 89);
        Assert.NotNull(Section(state, 0).Cover);
        state.Ready(2);

        Run(state, 1);

        // Fired on at this step: the shot was at Section 0, though the tall block stops it.
        Assert.Equal(state.Step, Section(state, 0).LastFiredOnStep);
        Assert.Equal(new[] { At(-100, 0) }, Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_one_firing_is_not_being_shot_at_again()
    {
        var state = Waiting();
        // Several shots of one firing land at one step.
        ShootAt(state, 0);
        ShootAt(state, 0);

        Run(state, 300);

        Assert.NotNull(Section(state, 0).Cover);
        Assert.Empty(Section(state, 0).Waypoints);
        Assert.True(Section(state, 0).Morale > 0);
    }

    [Fact]
    public void MOR_012_P_MOR_10_a_shot_after_the_wait_starts_a_new_wait()
    {
        var state = Waiting();
        ShootAt(state, 0);
        Run(state, 90);
        ShootAt(state, 0);

        Run(state, 120);

        Assert.Null(state.Report);
        Assert.True(Section(state, 0).IsRouting);
        Assert.NotNull(Section(state, 0).Cover);
        Assert.Empty(Section(state, 0).Waypoints);
    }

    [Fact]
    public void MOR_012_a_shot_before_it_waits_does_not_count()
    {
        var state = Field(new[] { Block(-2, -2) });
        Rout(state, 0);
        ShootAt(state, 0);
        Run(state, 30);
        ShootAt(state, 0);

        Run(state, 120);

        Assert.Null(state.Report);
        Assert.True(Section(state, 0).IsRouting);
        Assert.NotNull(Section(state, 0).Cover);
    }

    [Fact]
    public void MOR_012_driven_from_cover_it_still_detours_to_other_cover_on_its_way()
    {
        var state = Field(new[] { Block(-2, -2), Block(-20, -2) });
        Rout(state, 0);
        Run(state, 1);
        ShootAt(state, 0);
        Run(state, 1);
        ShootAt(state, 0);

        Run(state, 600);

        var section = Section(state, 0);
        Assert.Same(state.Map.Cover[1], section.Cover);
        Assert.True(section.IsRouting);
    }

    [Fact]
    public void MOR_012_P_MOR_10_the_wait_follows_the_data()
    {
        var settings = Json.Replace("\"P-MOR-10\":3", "\"P-MOR-10\":1");
        var state = Field(new[] { Block(-2, -2) }, settings: settings);
        Rout(state, 0);
        Run(state, 1);
        ShootAt(state, 0);
        Run(state, 1);
        ShootAt(state, 0);

        Run(state, 29);

        Assert.Equal(new[] { At(-100, 0) }, Section(state, 0).Waypoints);
        var error = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(BattleLogFile.Write(Battle()),
            BattleSettings.Parse(settings), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules));
        Assert.Equal(BattleLogError.DataMismatch, error.Error);
    }

    [Theory]
    [InlineData("_waitFrom")]
    [InlineData("_shotAgain")]
    [InlineData("_leftCover")]
    public void MUL_017_the_hash_covers_the_wait_under_fire(string field)
    {
        var state = Waiting();
        var before = state.ComputeHash();
        var section = Section(state, 0);
        var info = typeof(BattleSection).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!;

        if (info.GetValue(section) is ISet<CoverObject> left) left.Add(state.Map.Cover[0]);
        else info.SetValue(section, field == "_shotAgain" ? true : (object)1);

        Assert.NotEqual(before, state.ComputeHash());
    }

    [Fact]
    public void VIC_002_a_routing_section_can_be_destroyed_on_the_way()
    {
        var state = Battle();
        Rout(state, 0);

        Section(state, 0).Damage(Section(state, 0).Health);
        Run(state, 90);

        Assert.True(Section(state, 0).IsDestroyed);
        Assert.False(Section(state, 0).IsRouting);
        Assert.False(Section(state, 0).HasEscaped);
        Assert.Equal(At(-97, 0), Section(state, 0).Position);
    }

    [Theory]
    [InlineData("0.25", 4)]
    [InlineData("0.5", 2)]
    public void VIC_003_P_VIC_01_an_escaped_section_keeps_at_most_that_share_of_full_health(string share, int divisor)
    {
        var state = Battle(Rules("P-VIC-01", share));
        Rout(state, 0);

        Run(state, 90);

        Assert.True(Section(state, 0).HasEscaped);
        Assert.False(Section(state, 0).IsDestroyed);
        Assert.Equal(Fixed.FromInt((Full + divisor - 1) / divisor), Section(state, 0).Health); // rounded up
    }

    [Fact]
    public void VIC_003_an_escaped_section_already_below_the_share_keeps_what_it_has()
    {
        var state = Battle();
        Section(state, 0).Damage(Section(state, 0).Health - Fixed.One);
        if (!Section(state, 0).IsRouting) Rout(state, 0);

        Run(state, 90);

        Assert.Equal(Fixed.One, Section(state, 0).Health);
    }

    [Fact]
    public void VIC_003_an_escaped_section_is_out_of_the_battle()
    {
        var state = Battle();
        Rout(state, 0);
        Run(state, 90);
        var section = Section(state, 0);
        var morale = section.Morale;
        var health = section.Health;

        Assert.Empty(section.UnitPositions);
        Assert.False(state.ApplyCommand(new MoveCommand(0, At(0, 0))).Accepted);
        Assert.False(state.ApplyCommand(new TargetCommand(3, 0)).Accepted);
        Assert.False(state.ApplyCommand(new ProtectCommand(1, 0)).Accepted);
        var officer = state.Sides[0].Brigades[0].Officer;
        officer.Damage(officer.Health);
        section.Damage(Fixed.One);

        Assert.Equal(morale, section.Morale);
        Assert.Equal(health, section.Health);
    }

    [Fact]
    public void VIC_003_a_protector_does_not_follow_a_ward_that_has_escaped()
    {
        // Defences everywhere: once its ward is gone the protector has no orders, and only holding there keeps it
        // from moving by default (DAI-001, DAI-003).
        var state = Battle(defences: new DefenceArea(At(-100, -100), At(100, 100)));
        Assert.True(state.ApplyCommand(new ProtectCommand(1, 0)).Accepted);
        Rout(state, 0);
        Run(state, 90);
        var position = Section(state, 1).Position;

        Run(state, 30);

        Assert.Equal(position, Section(state, 1).Position);
    }

    [Fact]
    public void MUL_015_a_battle_with_a_rout_replays_to_the_same_hash()
    {
        // Threshold 100 and slope 1: any casualty may now rout, so firing soon does.
        var parameters = File.ReadAllText(ParameterTable.ShippedPath("parameters.txt"))
            .Replace("P-MOR-02 = 20", "P-MOR-02 = 100").Replace("P-MOR-03 = 5", "P-MOR-03 = 1");
        var rules = new BattleRules(ParameterTable.Parse(parameters));
        var state = Battle(rules);
        for (var i = 0; i < 3000 && !Section(state, 0).HasEscaped; i++)
        {
            state.ApplyCommand(new FireCommand(3, At(-97, 0)));
            state.Advance();
        }
        Assert.True(Section(state, 0).HasEscaped);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(state), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, rules);

        Assert.Equal(state.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void MOR_019_a_rout_costs_friends_within_20_m_5_and_pays_those_who_fired_on_it_5()
    {
        var state = Battle();
        Assert.True(state.ApplyCommand(new FireCommand(3, At(-97, 0))).Accepted);
        var before = state.Sections.Select(s => s.Morale).ToArray();

        Rout(state, 0);

        Assert.Equal(before[1] - 5, Section(state, 1).Morale);
        Assert.Equal(before[2], Section(state, 2).Morale);
        Assert.Equal(before[3] + 5, Section(state, 3).Morale);
        Assert.Equal(before[4], Section(state, 4).Morale);
    }

    [Fact]
    public void MOR_010_a_rout_makes_a_shaken_friend_nearby_roll()
    {
        var state = Battle();
        Section(state, 1).ChangeMorale(-45);

        Rout(state, 0);

        // 5 less 5 is 0, so the chance is 100%.
        Assert.True(Section(state, 1).IsRouting);
    }

    [Fact]
    public void MOR_010_an_officers_death_rolls_for_each_shaken_section()
    {
        var state = Battle();
        foreach (var id in new[] { 0, 1, 2 }) Section(state, id).ChangeMorale(-50);
        var officer = state.Sides[0].Brigades[0].Officer;

        officer.Damage(officer.Health);

        Assert.All(new[] { 0, 1, 2 }, id => Assert.True(Section(state, id).IsRouting));
    }

    [Fact]
    public void P_MOR_05_a_missing_rout_value_is_refused()
    {
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json.Replace("\"friendly-routed\":-5", "\"other\":-5")));
    }

    [Fact]
    public void MUL_015_a_log_made_with_other_rout_values_is_refused()
    {
        var log = BattleLogFile.Write(Battle());

        foreach (var (settings, rules) in new[]
        {
            (Json.Replace("\"friendly-routed\":-5", "\"friendly-routed\":-6"), TestHits.Rules),
            (Json, Rules("P-MOR-02", "21")),
            (Json, Rules("P-MOR-03", "4")),
            (Json, Rules("P-VIC-01", "0.5")),
            (Json, Rules("P-MOR-08", "26")),
        })
        {
            var error = Assert.Throws<BattleLogException>(() => BattleLogFile.Replay(log,
                BattleSettings.Parse(settings), SectionTypeTable.LoadShipped(), TestHits.Shipped, rules));
            Assert.Equal(BattleLogError.DataMismatch, error.Error);
        }
    }

    // The flag is set on its own: routing for real also changes orders, which are hashed anyway.
    [Theory]
    [InlineData(nameof(BattleSection.IsRouting))]
    [InlineData(nameof(BattleSection.HasEscaped))]
    public void MUL_017_the_hash_covers_routing_and_escape(string flag)
    {
        var state = Battle();
        var before = state.ComputeHash();

        typeof(BattleSection).GetProperty(flag)!.SetValue(Section(state, 0), true);

        Assert.NotEqual(before, state.ComputeHash());
    }
}
