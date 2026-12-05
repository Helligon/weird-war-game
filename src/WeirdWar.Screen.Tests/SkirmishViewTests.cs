using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class SkirmishViewTests
{
    // Past the choice of Officer, so that the clock runs.
    private static SkirmishSession Load(string situation = SkirmishSession.Start)
    {
        var session = SkirmishSession.Load(situation);
        if (session.Choices.Count > 0) Assert.True(session.Choose(session.Choices[0].OfficerId));
        return session;
    }

    private static IEnumerable<BattleSection> Sections(SkirmishSession session, int side) =>
        session.State.Sides[side].Brigades.SelectMany(b => b.Sections);

    private static void Destroy(BattleSection section) =>
        section.Hit(new HitRules(ParameterTable.LoadShipped()), Fixed.FromInt(10000), section.Type.Weapon, Fixed.Zero);

    [Fact]
    public void FOW_011_every_living_enemy_Unit_and_Officer_is_shown_whatever_the_distance_or_cover()
    {
        // At the start the sides are over 100 m apart with cover between them.
        foreach (var situation in new[] { SkirmishSession.Start, SkirmishSession.Advance })
        {
            var session = Load(situation);
            var enemy = 1 - session.OwnSide;
            var shown = session.Figures.Where(f => !f.Own).ToList();

            Assert.Equal(Sections(session, enemy).Sum(s => s.UnitPositions.Count), shown.Count(f => !f.Officer));
            Assert.Equal(session.State.Sides[enemy].Brigades.Count(b => !b.Officer.IsDead), shown.Count(f => f.Officer));
        }
        Assert.Equal(21, Load().Figures.Count(f => !f.Own && !f.Officer));
    }

    [Fact]
    public void CMD_027_each_Section_in_the_battle_and_each_living_Officer_has_one_name_label()
    {
        var session = Load();
        var labels = session.Labels;

        Assert.Equal(13, labels.Select(l => l.Key).Distinct().Count());
        Assert.Equal(13, labels.Count);
        foreach (var own in new[] { true, false })
        {
            var expected = new List<string> { "Heavy Infantry 1", "Medic 1", "Officer 1", "Riflemen 1", "Riflemen 2", "Shotgunners 1" };
            if (own) expected.Insert(3, "Officer 2");
            Assert.Equal(expected, labels.Where(l => l.Own == own).Select(l => l.Text).OrderBy(t => t, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void CMD_027_a_label_moves_with_its_Section()
    {
        var session = Load();
        var section = Sections(session, session.OwnSide).First();
        var before = session.Labels.Single(l => l.Key == "section-" + section.Id);
        Assert.True(session.State.ApplyCommand(
            new MoveCommand(section.Id, new FixedVector2(Fixed.Zero, section.Position.Y))).Accepted);

        session.Elapse(2);

        var after = session.Labels.Single(l => l.Key == before.Key);
        Assert.True(after.X > before.X);
        Assert.Equal(SkirmishSession.Metres(section.Position.X), after.X);
        Assert.Equal(before.Text, after.Text);
    }

    [Fact]
    public void CMD_027_a_destroyed_or_escaped_Section_and_a_dead_Officer_lose_their_labels()
    {
        var session = Load();
        var riflemen = Sections(session, session.OwnSide).Take(2).ToArray();
        var third = Sections(session, session.OwnSide).ElementAt(3);
        var officer = session.State.Sides[1 - session.OwnSide].Brigades[0].Officer;

        Destroy(riflemen[0]);
        third.Escape(new WeirdWar.Core.Simulation.RoutRules(WeirdWar.Core.ParameterTable.LoadShipped()));
        officer.Hit(Fixed.FromInt(10000), Fixed.Zero);

        var own = session.Labels.Where(l => l.Own).Select(l => l.Text).ToList();
        Assert.DoesNotContain("Riflemen 1", own);
        Assert.Contains("Riflemen 2", own);
        Assert.DoesNotContain("Shotgunners 1", own);
        Assert.DoesNotContain(session.Labels, l => !l.Own && l.Text == "Officer 1");
        Assert.DoesNotContain(session.Figures, f => !f.Own && f.Officer);
    }

    [Fact]
    public void VIC_001_a_battle_with_a_result_says_so_and_takes_no_more_steps()
    {
        Assert.Null(Load(SkirmishSession.Advance).Result);
        var session = Load(SkirmishSession.Over);
        var step = session.State.Step;

        session.Elapse(5);

        Assert.Contains(session.Result, new[] { "VICTORY", "DEFEAT", "DRAW" });
        Assert.Equal(step, session.State.Step);
    }

    [Theory]
    [InlineData(0, "DEFEAT")]
    [InlineData(1, "VICTORY")]
    public void VIC_001_the_result_is_told_from_the_players_side(int lost, string expected)
    {
        var session = Load();
        foreach (var brigade in session.State.Sides[lost].Brigades)
        {
            foreach (var section in brigade.Sections) Destroy(section);
            brigade.Officer.Hit(Fixed.FromInt(10000), Fixed.Zero);
        }
        session.Elapse(1);

        // The player is side 0.
        Assert.Equal(0, session.OwnSide);
        Assert.Equal(expected, session.Result);
    }

    [Fact]
    public void VIC_007_both_sides_going_at_once_is_a_draw()
    {
        var session = Load();
        foreach (var brigade in session.State.Sides.SelectMany(s => s.Brigades).ToList())
        {
            foreach (var section in brigade.Sections) Destroy(section);
            brigade.Officer.Hit(Fixed.FromInt(10000), Fixed.Zero);
        }
        session.Elapse(1);

        Assert.Equal("DRAW", session.Result);
    }

    [Fact]
    public void BMP_004_each_edge_strip_lies_just_outside_its_edge()
    {
        var map = Load().State.Map;
        var west = BattleView.Edge(map, BattleEdge.West);
        var east = BattleView.Edge(map, BattleEdge.East);

        Assert.Equal((-61f, 0f, 2f, 80f), (west.X, west.Y, west.Width, west.Depth));
        Assert.Equal(61f, east.X);
    }

    [Theory]
    [InlineData(16f / 9f)]
    [InlineData(4f / 3f)]
    [InlineData(21f / 9f)]
    public void BMP_010_the_overview_camera_shows_the_whole_map(float aspect)
    {
        var half = BattleView.CameraHalfHeight(Load().State.Map, aspect);

        Assert.True(2 * half * aspect >= 124);
        Assert.True(2 * half >= 84 * Math.Sin(Math.PI / 3));
    }

    [Fact]
    public void FOW_011_launch_options_read_the_skirmish_argument()
    {
        Assert.False(LaunchOptions.Parse(new[] { "app" }).Skirmish);
        var options = LaunchOptions.Parse(new[] { "app", "-skirmish", "-situation", "advance" });
        Assert.True(options.Skirmish);
        Assert.Equal(SkirmishSession.Advance, options.Situation);
        Assert.Throws<ArgumentException>(() => SkirmishSession.Load("contact"));
    }
}
