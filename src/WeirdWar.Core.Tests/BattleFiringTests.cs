using WeirdWar.Core.Battle;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleFiringTests
{
    // 10 steps a second, so 60 rounds a minute is one firing every 10 steps. No spread unless a test asks for it.
    private static string Json(int rifleSpread = 0, int movingPenalty = 0, int pellets = 6) =>
        "{\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":300,\"shotgunners\":300,\"sappers\":300,\"medic\":300,\"heavy-infantry\":200,\"field-gun\":150,\"officer\":300}," +
        "\"P-CMD-10\":{\"riflemen\":150,\"shotgunners\":150,\"sappers\":150,\"medic\":150,\"heavy-infantry\":120,\"field-gun\":100,\"officer\":150}," +
        "\"weapons\":{\"riflemen\":\"rifle\",\"shotgunners\":\"shotgun\",\"sappers\":\"rifle\",\"medic\":\"rifle\",\"heavy-infantry\":\"rifle\",\"field-gun\":\"rifle\",\"officer\":\"rifle\"}," +
        "\"P-CMD-05\":{\"rifle\":100,\"shotgun\":30},\"P-CMD-06\":{\"rifle\":60,\"shotgun\":45}," +
        "\"P-CMD-07\":{\"rifle\":" + rifleSpread + ",\"shotgun\":80},\"P-CMD-08\":" + movingPenalty + "," +
        "\"P-CMD-11\":{\"rifle\":1,\"shotgun\":" + pellets + "},\"P-CMD-12\":50,\"P-CMD-13\":{\"rifle\":3,\"shotgun\":1}," +
        "\"P-CMD-14\":200,\"P-CMD-15\":500,\"P-DAI-02\":6,\"P-DAI-03\":2,\"P-DAI-05\":30,\"P-DAI-06\":200,\"P-HIE-05\":20,\"P-DEP-03\":120,\"P-DEP-05\":60,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10,\"casualty\":-1,\"casualty-health-percent\":2,\"friendly-destroyed\":-10,\"friendly-routed\":-5,\"enemy-destroyed\":5,\"officer-death\":-10,\"nearby\":20,\"cover-recovery-factor\":2},\"P-MOR-06\":1,\"P-MOR-09\":5,\"P-MOR-10\":3,\"P-PCH-01\":20,\"P-ROS-02\":{\"health-per-minute\":0,\"reach\":10},\"P-HIE-02\":{\"officer\":6}}";

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    // A Section of one Unit, so that each firing is one place to follow. Everyone faces east.
    private static SectionSetup One(string type, int x, int y) =>
        new(type, SectionTypeTable.LoadShipped().Get(type).HealthPerUnit, At(x, y), default);

    private static BattleState Battle(SectionSetup[] red, SectionSetup[] blue, string? json = null,
        FixedVector2? redOfficer = null, FixedVector2? blueOfficer = null, ulong seed = 1, params CoverObject[] cover)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, cover);
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(red, new BattleOfficerSetup("generic", redOfficer ?? At(-400, -400), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(blue.OrBystander(500, -500), new BattleOfficerSetup("generic", blueOfficer ?? At(400, 400), default, playerControlled: true)) }),
            map);
        return new BattleState(BattleSettings.Parse(json ?? Json()), seed, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
    }

    private static SectionSetup[] None => Array.Empty<SectionSetup>();

    private static BattleSection Section(BattleState state, int id) => state.Sections.Single(s => s.Id == id);

    private static void Do(BattleState state, IBattleCommand command)
    {
        var result = state.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Steps(BattleState state, int count)
    {
        for (var i = 0; i < count; i++) state.Advance();
    }

    private static IReadOnlyList<BattleShot> Fire(BattleState state, int id, FixedVector2 aim)
    {
        var before = state.Shots.Count;
        Do(state, new FireCommand(id, aim));
        return state.Shots.Skip(before).ToList();
    }

    [Theory]
    [InlineData("riflemen", 100)]
    [InlineData("medic", 100)] // another type with the same weapon
    [InlineData("heavy-infantry", 100)]
    [InlineData("shotgunners", 30)]
    public void CMD_021_a_shots_reach_is_its_weapons_P_CMD_05_whatever_the_section_or_officer(string type, int range)
    {
        foreach (var officer in new[] { At(-400, -400), At(0, 1) })
        {
            var shots = Fire(Battle(new[] { One(type, 0, 0) }, None, redOfficer: officer), 0, At(200, 0));

            Assert.All(shots, s => Assert.Equal(ShotHitKind.Nothing, s.Kind));
            Assert.All(shots, s => Assert.InRange((s.End - s.Origin).Length.Raw,
                Fixed.FromInt(range).Raw - 256, Fixed.FromInt(range).Raw + 256));
        }
    }

    [Fact]
    public void CMD_021_a_target_just_beyond_range_is_not_hit()
    {
        var near = Battle(new[] { One("shotgunners", 0, 0) }, new[] { One("heavy-infantry", 30, 0) }, Json().Replace("\"shotgun\":80", "\"shotgun\":0"));
        var far = Battle(new[] { One("shotgunners", 0, 0) }, new[] { One("heavy-infantry", 31, 0) }, Json().Replace("\"shotgun\":80", "\"shotgun\":0"));

        Assert.All(Fire(near, 0, At(30, 0)), s => Assert.Equal(ShotHitKind.Unit, s.Kind));
        Assert.All(Fire(far, 0, At(31, 0)), s => Assert.Equal(ShotHitKind.Nothing, s.Kind));
    }

    [Fact]
    public void CMD_022_a_weapon_fires_no_faster_than_its_P_CMD_06()
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, None);
        Fire(state, 0, At(100, 0));
        Assert.False(state.ApplyCommand(new FireCommand(0, At(100, 0))).Accepted);
        Steps(state, 9);
        Assert.False(state.ApplyCommand(new FireCommand(0, At(100, 0))).Accepted);
        Steps(state, 1);
        Assert.Single(Fire(state, 0, At(100, 0)));
    }

    [Fact]
    public void CMD_022_a_rate_that_does_not_divide_into_steps_waits_the_longer_time()
    {
        // 45 a minute at 10 steps a second is one every 13 and a third steps.
        var state = Battle(new[] { One("shotgunners", 0, 0) }, None);
        Fire(state, 0, At(30, 0));
        Steps(state, 13);
        Assert.False(state.ApplyCommand(new FireCommand(0, At(30, 0))).Accepted);
        Steps(state, 1);
        Fire(state, 0, At(30, 0));
    }

    // The largest angle between a shot and its aim over many firings, in angle units.
    private static long Widest(int spread, int penalty, bool moving)
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, None, Json(spread, penalty)).HoldStill();
        var widest = 0L;
        for (var i = 0; i < 200; i++)
        {
            if (moving && Section(state, 0).Order != SectionOrder.Moving) Do(state, new MoveCommand(0, At(0, 400)));
            var aim = At(300, 0);
            var shot = Assert.Single(Fire(state, 0, aim));
            var to = aim - shot.Origin;
            widest = Math.Max(widest, Math.Abs((long)shot.Direction.SignedDifference(FixedAngle.Atan2(to.Y, to.X))));
            Steps(state, 10);
        }
        return widest;
    }

    private static long Units(int tenthsOfDegree) => tenthsOfDegree * (1L << 32) / 3600;

    [Fact]
    public void CMD_022_shots_stay_within_the_weapons_P_CMD_07_spread_and_use_it()
    {
        Assert.InRange(Widest(40, 100, moving: false), Units(30), Units(40));
        Assert.Equal(0, Widest(0, 100, moving: false));
    }

    [Fact]
    public void CMD_023_a_moving_shooters_spread_is_wider_by_P_CMD_08()
    {
        Assert.InRange(Widest(40, 100, moving: true), Units(120), Units(140));
    }

    [Theory]
    [InlineData("riflemen", true)]
    [InlineData("medic", true)]
    [InlineData("heavy-infantry", false)]
    [InlineData("field-gun", false)]
    public void CMD_019_moving_infantry_and_support_may_fire_and_heavy_and_artillery_may_not(string type, bool mayFire)
    {
        var state = Battle(new[] { One(type, 0, 0) }, None);
        Do(state, new MoveCommand(0, At(0, 100)));
        var before = state.ComputeHash();

        Assert.Equal(mayFire, state.ApplyCommand(new FireCommand(0, At(50, 0))).Accepted);
        Assert.Equal(mayFire ? 1 : 0, state.Shots.Count);
        if (!mayFire) Assert.Equal(before, state.ComputeHash());

        Do(state, new StopCommand(0));
        Do(state, new ClearWaypointsCommand(0));
        Steps(state, 10);
        Assert.Single(Fire(state, 0, At(50, 0)));
    }

    [Theory]
    [InlineData("riflemen")]
    [InlineData("heavy-infantry")]
    public void CMD_025_a_sprinting_section_does_not_fire(string type)
    {
        var state = Battle(new[] { One(type, 0, 0) }, None);
        Do(state, new MoveCommand(0, true, At(0, 100)));
        Assert.False(state.ApplyCommand(new FireCommand(0, At(50, 0))).Accepted);
        Assert.Empty(state.Shots);
    }

    [Fact]
    public void HIE_012_a_shot_hits_the_first_enemy_in_its_path()
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", 40, 0), One("riflemen", 20, 0) });
        var shot = Assert.Single(Fire(state, 0, At(40, 0)));
        Assert.Equal(ShotHitKind.Unit, shot.Kind);
        Assert.Same(Section(state, 2), shot.Section);
    }

    // Red has two Brigades: the shooter's at the origin, and another with a Section at 10 m and its Officer at 15 m.
    // Section ids: 0 the shooter, 1 the friend, 2 the enemy.
    private static BattleState FriendsInTheWay()
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East, Array.Empty<CoverObject>());
        BattleOfficerSetup Officer(int x, int y) => new("generic", At(x, y), default, playerControlled: true);
        var setup = new BattleSetup(
            new SideSetup("red", new[]
            {
                new BrigadeSetup(new[] { One("riflemen", 0, 0) }, Officer(5, 0)),
                new BrigadeSetup(new[] { One("riflemen", 10, 0) }, Officer(15, 0)),
            }),
            new SideSetup("blue", new[] { new BrigadeSetup(new[] { One("riflemen", 30, 0) }, Officer(400, 400)) }),
            map);
        return new BattleState(BattleSettings.Parse(Json()), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
    }

    private static void AssertOnlyTheEnemyIsHit(BattleState state, BattleShot shot)
    {
        Assert.Equal(ShotHitKind.Unit, shot.Kind);
        Assert.Same(Section(state, 2), shot.Section);
        Assert.Equal(Fixed.FromInt(One("riflemen", 10, 0).Health), Section(state, 1).Health);
        Assert.All(state.Sides[0].Brigades, b => Assert.Equal(state.Sides[1].Brigades[0].Officer.Health, b.Officer.Health));
    }

    [Fact]
    public void HIE_018_a_Sections_shot_passes_through_its_sides_Sections_and_Officers_from_any_Brigade()
    {
        var state = FriendsInTheWay();
        AssertOnlyTheEnemyIsHit(state, Assert.Single(Fire(state, 0, At(30, 0))));
    }

    [Fact]
    public void HIE_018_an_Officers_shot_passes_through_its_sides_Sections_and_other_Officers()
    {
        // The first Officer, at 5 m and facing east, has a Section and the other Officer ahead of it.
        var state = FriendsInTheWay();
        Do(state, new OfficerFireCommand(0));
        AssertOnlyTheEnemyIsHit(state, Assert.Single(state.Shots));
    }

    [Theory]
    [InlineData("target")]
    [InlineData("ground")]
    [InlineData("protect")]
    public void HIE_018_the_fire_of_an_engagement_order_passes_through_its_own_side(string order)
    {
        var state = FriendsInTheWay();
        Do(state, order switch
        {
            "target" => new TargetCommand(0, 2),
            "ground" => new TargetGroundCommand(0, At(30, 0), Fixed.Zero),
            _ => (IBattleCommand)new ProtectCommand(0, 1),
        });
        // Protect walks the Section in front of its ward first, so step until it has fired.
        for (var i = 0; i < 100 && !state.Shots.Any(s => s.ShooterSectionId == 0); i++) state.Advance();

        AssertOnlyTheEnemyIsHit(state, Assert.Single(state.Shots, s => s.ShooterSectionId == 0));
    }

    [Fact]
    public void HIE_012_aiming_at_a_target_does_not_hit_it_unless_the_geometry_reaches_it()
    {
        // P-CMD-12 is 50 cm, so a target 1 m off the line is missed and one on the line behind it is hit.
        var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", 20, 1), One("riflemen", 40, 0) });
        Assert.Same(Section(state, 2), Assert.Single(Fire(state, 0, At(40, 0))).Section);

        var behind = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", -10, 0) });
        Assert.Equal(ShotHitKind.Nothing, Assert.Single(Fire(behind, 0, At(10, 0))).Kind);
    }

    [Fact]
    public void HIE_012_an_officer_in_the_path_is_hit()
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", 40, 0) }, blueOfficer: At(20, 0));
        var shot = Assert.Single(Fire(state, 0, At(40, 0)));

        Assert.Equal(ShotHitKind.Officer, shot.Kind);
        Assert.Same(state.Sides[1].Brigades[0].Officer, shot.Officer);
    }

    [Theory]
    [InlineData(40, 0)]   // along x
    [InlineData(0, 40)]   // along y
    [InlineData(-40, -40)] // diagonal
    public void HIE_012_cover_in_the_path_stops_the_shot(int x, int y)
    {
        var wall = new CoverObject(At(x / 2 - 2, y / 2 - 2), At(x / 2 + 2, y / 2 + 2));
        var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", x, y) }, cover: wall);
        var shot = Assert.Single(Fire(state, 0, At(x, y)));

        Assert.Equal(ShotHitKind.Cover, shot.Kind);
        Assert.Same(wall, shot.Cover);
        Assert.Null(shot.Section);
        Assert.Equal(Fixed.Zero, shot.Damage);
    }

    [Fact]
    public void HIE_012_cover_behind_the_target_or_beside_the_path_does_not_stop_the_shot()
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", 20, 0) },
            cover: new[] { new CoverObject(At(25, -2), At(27, 2)), new CoverObject(At(5, 1), At(9, 3)), new CoverObject(At(-9, -1), At(-5, 1)) });

        Assert.Equal(ShotHitKind.Unit, Assert.Single(Fire(state, 0, At(20, 0))).Kind);
    }

    [Fact]
    public void HIE_001_each_unit_stands_in_its_own_place_fires_its_own_weapon_and_can_be_struck_alone()
    {
        // 5 riflemen in a line 2 m apart, across their facing; each aims at the same point.
        var state = Battle(new[] { new SectionSetup("riflemen", 10, At(0, 0), default) },
            new[] { One("riflemen", 20, 4) });
        var shooters = Section(state, 0);
        Assert.Equal(new[] { At(0, -4), At(0, -2), At(0, 0), At(0, 2), At(0, 4) }, shooters.UnitPositions);

        var shots = Fire(state, 0, At(100, 0));
        Assert.Equal(shooters.UnitPositions, shots.Select(s => s.Origin));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, shots.Select(s => s.ShooterUnit));

        var target = Battle(new[] { One("riflemen", 0, 2) }, new[] { new SectionSetup("riflemen", 10, At(20, 0), default) });
        var hit = Assert.Single(Fire(target, 0, At(20, 2)));
        Assert.Same(Section(target, 1), hit.Section);
        Assert.Equal(3, hit.Unit);

        shooters.Damage(Fixed.FromInt(2));
        state.HoldFire();
        Steps(state, 10);
        state.Ready(0);
        Assert.Equal(4, Fire(state, 0, At(100, 0)).Count);
    }

    [Fact]
    public void HIE_016_each_pellet_is_resolved_separately()
    {
        var state = Battle(new[] { One("shotgunners", 0, 0) }, new[] { One("riflemen", 20, 0) }, Json(pellets: 40));
        var shots = Fire(state, 0, At(20, 0));

        Assert.Equal(40, shots.Count);
        Assert.True(shots.Select(s => s.Direction).Distinct().Count() > 1);
        Assert.Contains(shots, s => s.Kind == ShotHitKind.Unit);
        Assert.Contains(shots, s => s.Kind == ShotHitKind.Nothing);
    }

    [Fact]
    public void HIE_016_damage_per_shot_is_the_same_at_short_and_long_range()
    {
        var damage = new[] { 2, 99 }.Select(x =>
        {
            var state = Battle(new[] { One("riflemen", 0, 0) }, new[] { One("riflemen", x, 0) });
            var shot = Assert.Single(Fire(state, 0, At(x, 0)));
            Assert.Equal(ShotHitKind.Unit, shot.Kind);
            return shot.Damage;
        }).ToList();

        Assert.Equal(new[] { Fixed.FromInt(3), Fixed.FromInt(3) }, damage);
    }

    // Fires one shot at a Section 20 m away and returns the health it took off.
    private static Fixed Taken(string shooter, SectionSetup target, DefenderBonus bonus = default)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East);
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(new[] { One(shooter, 0, 0) }, new BattleOfficerSetup("generic", At(-400, -400), default, playerControlled: true)) }),
            new SideSetup("blue", new[] { new BrigadeSetup(new[] { target }, new BattleOfficerSetup("generic", At(400, 400), default, playerControlled: true), bonus) }),
            map);
        var state = new BattleState(BattleSettings.Parse(Json()), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        var before = Section(state, 1).Health;
        Assert.Equal(ShotHitKind.Unit, Assert.Single(Fire(state, 0, At(20, 0))).Kind);
        return before - Section(state, 1).Health;
    }

    private static SectionSetup Full(string type) =>
        new(type, SectionTypeTable.LoadShipped().Get(type).Health, At(20, 0), default);

    // The rifle's damage in these settings is 3. Fixed-point may be out by a few 1/65536ths.
    private static void AssertRifle(decimal share, Fixed taken)
    {
        var expected = (long)(3m * share * Fixed.One.Raw);
        Assert.InRange(taken.Raw, expected - 4, expected + 4);
    }

    private static decimal Defence(string type) => SectionTypeTable.LoadShipped().Get(type).Defence;

    [Fact]
    public void HIE_011_every_section_type_has_a_defence_value_from_data_and_a_missing_one_is_an_error()
    {
        Assert.All(SectionTypeTable.LoadShipped().All, t => Assert.InRange(t.Defence, 0m, 1m));

        var without = "{\"version\":1,\"sectionTypes\":{\"squad\":{\"class\":\"Infantry\",\"spCost\":1,\"healthPerUnit\":1," +
            "\"maxUnits\":1,\"health\":1,\"sight\":1,\"capacityContribution\":1,\"consumptionPerHex\":1,\"attack\":1," +
            "\"target\":\"soft\",\"weapon\":\"ordinary\"}}}";
        Assert.Contains("defence", Assert.Throws<SectionTypeFormatException>(() => SectionTypeTable.Parse(without)).Message);
    }

    [Fact]
    public void HIE_013_an_ordinary_weapon_does_only_P_HIE_03_to_armour()
    {
        var share = ParameterTable.LoadShipped().GetDecimal("P-HIE-03");

        AssertRifle(share * (1 - Defence("heavy-infantry")), Taken("riflemen", Full("heavy-infantry")));
    }

    [Theory]
    [InlineData("sappers", "heavy-infantry")]
    [InlineData("field-gun", "heavy-infantry")]
    [InlineData("riflemen", "riflemen")]
    [InlineData("heavy-infantry", "riflemen")]
    [InlineData("sappers", "riflemen")]
    public void HIE_013_anti_armour_or_a_soft_target_takes_the_full_damage_before_defence(string shooter, string target)
    {
        AssertRifle(1 - Defence(target), Taken(shooter, Full(target)));
    }

    [Fact]
    public void HIE_014_the_defence_value_comes_off_as_a_percentage_and_the_defender_bonus_adds_to_it()
    {
        var bonus = new DefenderBonusRules(ParameterTable.LoadShipped()).For(LocationType.Major, trenches: false);
        Assert.Equal(10, bonus.DefencePoints); // P-MAP-08 as shipped

        AssertRifle(1 - Defence("riflemen"), Taken("riflemen", Full("riflemen")));
        AssertRifle(1 - Defence("riflemen") - 0.10m, Taken("riflemen", Full("riflemen"), bonus));
    }

    // A full Section of the type with this defender bonus, in a battle with the shipped settings.
    private static BattleSection Alone(string type, int bonusPoints)
    {
        var map = new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East);
        var officer = new BattleOfficerSetup("generic", At(0, 0), default, playerControlled: true);
        var setup = new BattleSetup(
            new SideSetup("red", new[] { new BrigadeSetup(new[] { Full(type) }, officer, new DefenderBonus(0, bonusPoints)) }),
            new SideSetup("blue", Array.Empty<BrigadeSetup>()), map);
        return Section(new BattleState(BattleSettings.LoadShipped(), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules), 0);
    }

    [Fact]
    public void HIE_013_HIE_014_the_battles_fixed_point_damage_agrees_with_the_decimal_formula()
    {
        foreach (var type in SectionTypeTable.LoadShipped().All)
            foreach (var weapon in new[] { WeaponKind.Ordinary, WeaponKind.AntiArmour })
                foreach (var points in new[] { 0, 10 })
                {
                    var section = Alone(type.Id, points);
                    var before = section.Health;
                    section.Hit(TestHits.Shipped, Fixed.FromInt(3), weapon);

                    var expected = (long)(TestHits.Shipped.Damage(3m, weapon, type, points / 100m) * Fixed.One.Raw);
                    // The two fractions and the products each round down: at most 3 damage x 2 raw, plus 2.
                    Assert.InRange((before - section.Health).Raw, expected - 8, expected + 8);
                }
    }

    [Fact]
    public void HIE_014_defence_of_100_percent_or_more_takes_no_damage()
    {
        var section = Alone("riflemen", 100);
        section.Hit(TestHits.Shipped, Fixed.FromInt(3), WeaponKind.Ordinary);
        Assert.Equal(section.MaxHealth, section.Health);
    }

    [Fact]
    public void HIE_015_a_hit_on_any_unit_comes_off_the_shared_health_and_units_follow_it()
    {
        // 5 riflemen, 2 health each, 2 m apart across their facing; the shooter hits the one at y=4, then y=-4.
        foreach (var y in new[] { 4, -4 })
        {
            var state = Battle(new[] { One("riflemen", 0, y) }, new[] { new SectionSetup("riflemen", 10, At(20, 0), default) });
            var target = Section(state, 1);
            var shot = Assert.Single(Fire(state, 0, At(20, y)));

            Assert.Same(target, shot.Section);
            Assert.Equal(y > 0 ? 4 : 0, shot.Unit);
            AssertRifle(1 - Defence("riflemen"), Fixed.FromInt(10) - target.Health);
            Assert.Equal(4, target.UnitCount); // 7.3 health is 4 Units, rounded up (HIE-010)
        }
    }

    [Fact]
    public void HIE_015_at_health_0_the_section_is_destroyed_and_stops_no_more_shots()
    {
        var state = Battle(new[] { One("shotgunners", 0, 0) }, new[] { One("riflemen", 10, 0), One("riflemen", 20, 0), TestBystander.At(500, -500) },
            Json().Replace("\"shotgun\":80", "\"shotgun\":0"));
        Do(state, new FireCommand(0, At(10, 0)));
        var front = Section(state, 1);

        // One Unit's 2 health: the first 3 pellets of 0.9 destroy it, and the rest fly on.
        Assert.True(front.IsDestroyed);
        Assert.Equal(0, front.UnitCount);
        Assert.Equal(3, state.Shots.Count(s => s.Section == front));
        Assert.Contains(state.Shots, s => s.Section == Section(state, 2));
        Assert.Null(state.Report);
        Assert.False(state.ApplyCommand(new StopCommand(1)).Accepted);
    }

    [Fact]
    public void TEC_021_a_fire_order_with_a_bad_aim_or_Section_is_rejected_and_not_logged()
    {
        var state = Battle(new[] { One("riflemen", 0, 0) }, None);
        Assert.False(state.ApplyCommand(new FireCommand(0, At(501, 0))).Accepted);
        Assert.False(state.ApplyCommand(new FireCommand(0, At(0, 0))).Accepted);
        Assert.False(state.ApplyCommand(new FireCommand(7, At(1, 0))).Accepted);
        Assert.Empty(state.Log);
    }

    [Fact]
    public void MUL_015_shots_come_from_the_seed_replay_and_are_hashed()
    {
        BattleState Play(ulong seed)
        {
            var state = Battle(new[] { One("shotgunners", 0, 0) }, None, seed: seed);
            Fire(state, 0, At(30, 0));
            return state;
        }
        var one = Play(5);
        var replayed = BattleState.Replay(BattleSettings.Parse(Json()), 5,
            new BattleSetup(
                new SideSetup("red", new[] { new BrigadeSetup(new[] { One("shotgunners", 0, 0) }, new BattleOfficerSetup("generic", At(-400, -400), default, playerControlled: true)) }),
                new SideSetup("blue", new[] { new BrigadeSetup(None.OrBystander(500, -500), new BattleOfficerSetup("generic", At(400, 400), default, playerControlled: true)) }),
                one.Map),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules, one.Log, 0);

        Assert.Equal(one.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(one.Shots.Select(s => s.Direction), replayed.Shots.Select(s => s.Direction));
        Assert.NotEqual(one.Shots.Select(s => s.Direction), Play(6).Shots.Select(s => s.Direction));
        one.Advance();
        Assert.Empty(one.Shots); // a step's shots only
    }

    [Fact]
    public void DLV_014_weapon_values_come_from_data_by_parameter_id_with_no_default()
    {
        var shipped = BattleSettings.LoadShipped();
        Assert.All(SectionTypeTable.LoadShipped().All, t => Assert.True(shipped.Weapon(t.Id).Range > 0));
        foreach (var id in new[] { "weapons", "P-CMD-05", "P-CMD-06", "P-CMD-07", "P-CMD-08", "P-CMD-11", "P-CMD-12", "P-CMD-13", "P-CMD-14", "P-CMD-15" })
            Assert.Throws<FormatException>(() => BattleSettings.Parse(Json().Replace("\"" + id + "\"", "\"other\"")));
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json().Replace("\"rifle\":100,", "")));
        Assert.Throws<FormatException>(() => BattleSettings.Parse(Json()).Weapon("nothing"));
    }
}
