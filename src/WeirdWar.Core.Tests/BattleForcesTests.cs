using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleForcesTests
{
    private static string Type(int healthPerUnit, int maxUnits) =>
        "{\"class\":\"Infantry\",\"spCost\":1,\"healthPerUnit\":" + healthPerUnit + ",\"maxUnits\":" + maxUnits +
        ",\"health\":1,\"sight\":1,\"capacityContribution\":1,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}";

    private static SectionTypeTable Types() => SectionTypeTable.Parse(
        "{\"version\":1,\"sectionTypes\":{\"squad\":" + Type(2, 5) + ",\"beast\":" + Type(6, 1) + "}}");

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static SectionSetup Squad(int health = 10, int x = 0, int degrees = 0, string type = "squad") =>
        new(type, health, At(x, 0), FixedAngle.FromDegrees(degrees));

    private static BattleOfficerSetup Leader(string id = "generic", int x = 0, int degrees = 0) =>
        new(id, At(x, 1), FixedAngle.FromDegrees(degrees));

    private static BattleSetup Setup(params SectionSetup[] sections) => With(Leader(), sections);

    private static BattleSetup With(BattleOfficerSetup officer, params SectionSetup[] sections) => new(
        new SideSetup("red", new[] { new BrigadeSetup(sections, officer) }),
        new SideSetup("blue", new[] { new BrigadeSetup(new[] { Squad() }, Leader()) }),
        new BattleMap(new(Fixed.FromInt(-16384), Fixed.FromInt(-16384)), new(Fixed.FromInt(16384), Fixed.FromInt(16384)), BattleEdge.West, BattleEdge.East));

    private static BattleState Battle(BattleSetup setup) =>
        new(BattleSettings.Parse("{" + TestWeapons.Json("squad", "beast") + "\"stepsPerSecond\":30,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"squad\":300,\"beast\":300,\"officer\":300},\"P-CMD-10\":{\"squad\":150,\"beast\":150,\"officer\":150}}"), 1, setup, Types(), TestHits.Shipped, TestHits.Rules);

    private static BattleSection First(BattleState state) => state.Sides[0].Brigades[0].Sections[0];

    [Fact]
    public void HIE_001_each_unit_of_a_section_is_a_single_fighting_member()
    {
        var section = First(Battle(Setup(Squad(10))));

        Assert.Equal(5, section.UnitCount);
        section.Damage(Fixed.FromInt(2)); // one Unit's health is one fighter
        Assert.Equal(4, section.UnitCount);
    }

    [Fact]
    public void HIE_002_a_section_has_one_or_more_units_all_of_its_one_type()
    {
        var section = First(Battle(Setup(Squad(1))));

        Assert.Equal("squad", section.TypeId);
        Assert.Equal(1, section.UnitCount);
        Assert.Throws<ArgumentException>(() => Battle(Setup(Squad(0))));
        Assert.Throws<KeyNotFoundException>(() => Battle(Setup(Squad(type: "nothing"))));
    }

    [Fact]
    public void HIE_003_full_section_sizes_differ_by_type_down_to_one_unit()
    {
        var brigade = Battle(Setup(Squad(10), Squad(6, type: "beast"))).Sides[0].Brigades[0];

        Assert.Equal(new[] { 5, 1 }, brigade.Sections.Select(s => s.UnitCount));
        Assert.Throws<ArgumentException>(() => Battle(Setup(Squad(11))));
        Assert.Throws<ArgumentException>(() => Battle(Setup(Squad(7, type: "beast"))));
    }

    [Fact]
    public void HIE_004_units_follow_health_down_and_back_up_but_never_above_the_maximum()
    {
        var section = First(Battle(Setup(Squad(10))));

        section.Damage(Fixed.FromInt(6));
        Assert.Equal(2, section.UnitCount);
        section.Restore(Fixed.FromInt(4));
        Assert.Equal(4, section.UnitCount);
        section.Restore(Fixed.FromInt(100));
        Assert.Equal(5, section.UnitCount);
        Assert.Equal(Fixed.FromInt(10), section.Health);
        Assert.Throws<ArgumentOutOfRangeException>(() => section.Damage(Fixed.FromInt(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => section.Restore(Fixed.FromInt(-1)));
    }

    [Fact]
    public void HIE_005_setup_accepts_a_brigade_below_three_sections_with_its_officer()
    {
        foreach (var count in new[] { 0, 1, 2 })
        {
            var brigade = Battle(Setup(Enumerable.Range(0, count).Select(_ => Squad()).ToArray())).Sides[0].Brigades[0];

            Assert.Equal(count, brigade.Sections.Count);
            Assert.Equal("generic", brigade.Officer.OfficerId);
        }
    }

    [Fact]
    public void HIE_006_an_officer_is_its_own_unit_in_no_section_and_not_in_any_section_size()
    {
        var brigade = Battle(With(Leader("iron", x: 7, degrees: 90), Squad(10, x: 3, degrees: 45))).Sides[0].Brigades[0];

        Assert.Equal("iron", brigade.Officer.OfficerId);
        Assert.Equal(At(7, 1), brigade.Officer.Position);
        Assert.Equal(FixedAngle.FromDegrees(90), brigade.Officer.Facing);
        var section = Assert.Single(brigade.Sections);
        Assert.Equal(5, section.UnitCount);
        Assert.Equal(At(3, 0), section.Position);
        Assert.Equal(FixedAngle.FromDegrees(45), section.Facing);
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 2)]
    [InlineData(1, 1)]
    public void HIE_010_a_part_unit_rounds_up(int health, int units)
    {
        Assert.Equal(units, First(Battle(Setup(Squad(health)))).UnitCount);
    }

    [Fact]
    public void HIE_010_the_smallest_health_left_is_a_unit_and_zero_health_destroys_the_section()
    {
        var section = First(Battle(Setup(Squad(2))));

        section.Damage(Fixed.FromInt(2) - Fixed.FromRaw(1));
        Assert.Equal(1, section.UnitCount);
        Assert.False(section.IsDestroyed);

        section.Damage(Fixed.FromInt(50));
        Assert.Equal(Fixed.Zero, section.Health);
        Assert.Equal(0, section.UnitCount);
        Assert.True(section.IsDestroyed);

        section.Restore(Fixed.FromInt(5)); // a destroyed Section stays destroyed
        Assert.True(section.IsDestroyed);
    }

    [Fact]
    public void MUL_015_sections_are_numbered_across_the_battle_in_setup_order()
    {
        var state = Battle(Setup(Squad(), Squad()));

        Assert.Equal(new[] { "red", "blue" }, state.Sides.Select(s => s.FactionId));
        Assert.Equal(new[] { 0, 1, 2 }, state.Sides.SelectMany(s => s.Brigades).SelectMany(b => b.Sections).Select(s => s.Id));
    }

    [Fact]
    public void MUL_015_the_hash_covers_the_forces_and_their_current_health()
    {
        string Hash(BattleSetup setup) => Battle(setup).ComputeHash();
        var hashes = new[]
        {
            Hash(Setup(Squad())),
            Hash(Setup(Squad(9))),
            Hash(Setup(Squad(x: 1))),
            Hash(Setup(Squad(degrees: 1))),
            Hash(Setup(Squad(6, type: "beast"))),
            Hash(Setup(Squad(6))),
            Hash(Setup(Squad(), Squad())),
            Hash(With(Leader("iron"), Squad())),
            Hash(With(Leader(x: 1), Squad())),
            Hash(With(Leader(degrees: 1), Squad())),
        };
        var damaged = Battle(Setup(Squad()));
        damaged.Sides[0].Brigades[0].Sections[0].Damage(Fixed.FromRaw(1));

        Assert.Equal(hashes.Length + 1, hashes.Append(damaged.ComputeHash()).Distinct().Count());
        Assert.Equal(Hash(Setup(Squad())), hashes[0]);
    }

    [Fact]
    public void MUL_015_replay_starts_from_the_setup_not_from_the_played_state()
    {
        var setup = Setup(Squad());
        var played = Battle(setup);
        var start = played.ComputeHash();
        First(played).Damage(Fixed.One);

        var replayed = BattleState.Replay(played.Settings, 1, setup, Types(), TestHits.Shipped, TestHits.Rules, played.Log, 0);

        Assert.Equal(start, replayed.ComputeHash());
    }

    [Fact]
    public void MUL_015_setup_rejects_ids_that_could_blur_the_hash_text()
    {
        Assert.Throws<ArgumentException>(() => Leader("a b"));
        Assert.Throws<ArgumentException>(() => new SideSetup("", Array.Empty<BrigadeSetup>()));
    }

    [Fact]
    public void DLV_014_P_HIE_01_P_HIE_02_every_shipped_type_has_its_size_and_unit_health()
    {
        // The loader fails on a missing value (SectionTypeTests); these are the placeholders recorded in hierarchy.md.
        var shipped = SectionTypeTable.LoadShipped();
        var order = new[] { "riflemen", "shotgunners", "snipers", "sappers", "heavy-infantry", "medic", "field-gun" };

        Assert.Equal(new[] { 5, 5, 4, 3, 3, 3, 3 }, order.Select(id => shipped.Get(id).MaxUnits));
        Assert.Equal(new[] { 2, 2, 1, 2, 4, 2, 3 }, order.Select(id => shipped.Get(id).HealthPerUnit));
    }
}
