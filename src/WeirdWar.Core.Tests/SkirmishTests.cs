using System.Text.RegularExpressions;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class SkirmishTests
{
    private static string Shipped => File.ReadAllText(ParameterTable.ShippedPath("skirmish.json"));

    private static Skirmish Load() => Skirmish.Parse(Shipped, SectionTypeTable.LoadShipped());

    private static BattleRunner Start(Skirmish skirmish, BattleSettings? settings = null) => skirmish.Start(
        settings ?? BattleSettings.LoadShipped(), SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    // Microseconds.
    private static long Seconds(double seconds) => (long)Math.Round(seconds * 1_000_000);

    [Fact]
    public void BMP_004_each_side_has_its_own_map_edge_and_the_two_differ()
    {
        var map = Load().Setup.Map;

        Assert.Equal(2, map.SideEdges.Count);
        Assert.NotEqual(map.SideEdges[0], map.SideEdges[1]);
    }

    [Fact]
    public void BMP_005_the_skirmish_map_has_low_and_tall_cover()
    {
        var cover = Load().Setup.Map.Cover;

        Assert.Contains(cover, c => c.Height == CoverHeight.Low);
        Assert.Contains(cover, c => c.Height == CoverHeight.Tall);
    }

    [Theory]
    [InlineData(CoverHeight.Low)]
    [InlineData(CoverHeight.Tall)]
    public void BMP_005_a_Section_moved_next_to_a_block_takes_that_cover(CoverHeight height)
    {
        var state = Chosen().State;
        var section = state.Sides[0].Brigades[0].Sections[0];
        var block = state.Map.Cover.Where(c => c.Height == height)
            .OrderBy(c => (c.NearestPoint(section.Position) - section.Position).Length).First();
        // One metre short of the block's near side.
        var beside = new FixedVector2(block.Min.X - Fixed.One, block.Min.Y);

        Assert.True(state.ApplyCommand(new MoveCommand(section.Id, beside)).Accepted);
        for (var i = 0; i < 10000 && section.Waypoints.Count > 0; i++) state.Advance();

        Assert.Equal(beside, section.Position);
        Assert.Same(block, section.Cover);
    }

    [Fact]
    public void BMP_010_a_Riflemen_Section_walks_from_edge_to_edge_in_60_to_90_seconds()
    {
        var skirmish = Load();
        var map = skirmish.Setup.Map;
        Assert.Equal(BattleEdge.West, map.SideEdges[0]);
        Assert.Equal(BattleEdge.East, map.SideEdges[1]);
        var start = new FixedVector2(map.Min.X, Fixed.Zero);
        var setup = new BattleSetup(
            new SideSetup("west", new[] { new BrigadeSetup(new[] { new SectionSetup("riflemen", 10, start, default) },
                new BattleOfficerSetup("generic", start, default, true)) }),
            new SideSetup("east", new[] { new BrigadeSetup(new[] { new SectionSetup("riflemen", 10, map.Max, default) },
                new BattleOfficerSetup("generic", map.Max, default)) }),
            map);
        // Every weapon reaches 1 m, so nothing but walking happens.
        var json = Regex.Replace(File.ReadAllText(ParameterTable.ShippedPath("battle.json")),
            "\"P-CMD-05\": \\{[^}]*\\}",
            "\"P-CMD-05\": { \"rifle\": 1, \"shotgun\": 1, \"sniper-rifle\": 1, \"machine-gun\": 1, \"pistol\": 1, \"gun\": 1, \"officer-rifle\": 1 }");
        var settings = BattleSettings.Parse(json);
        var state = new BattleState(settings, 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);
        var section = state.Sides[0].Brigades[0].Sections[0];
        Assert.True(state.ApplyCommand(new MoveCommand(section.Id, new FixedVector2(map.Max.X, Fixed.Zero))).Accepted);

        while (section.Waypoints.Count > 0 && state.Step < 100000) state.Advance();

        Assert.Equal(map.Max.X, section.Position.X);
        Assert.InRange(state.Step / (double)settings.StepsPerSecond, 60, 90);
    }

    // The shipped skirmish with its first Officer chosen, so that the clock runs (PCH-002).
    private static BattleRunner Chosen()
    {
        var runner = Start(Load());
        Assert.True(runner.State.ApplyCommand(
            new ChooseOfficerCommand(runner.State.Sides[0].Brigades[0].Officer.Id)).Accepted);
        return runner;
    }

    // The same orders at the same steps, however the real time is cut into frames.
    private static string Run(double frame)
    {
        var runner = Chosen();
        var id = runner.State.Sides[0].Brigades[0].Sections[0].Id;
        Assert.True(runner.State.ApplyCommand(new MoveCommand(id, new FixedVector2(default, default))).Accepted);
        var total = 0L;
        for (; total < Seconds(60); total += Seconds(frame)) runner.Elapse(Seconds(frame));
        Assert.Equal(1800, runner.State.Step);
        return runner.State.ComputeHash();
    }

    [Fact]
    public void BMP_004_the_same_data_seed_and_commands_give_the_same_state_hash() =>
        Assert.Equal(Run(0.25), Run(0.01));

    [Fact]
    public void BMP_004_the_seed_and_the_forces_come_from_the_data()
    {
        var skirmish = Load();

        Assert.Equal(1UL, skirmish.Seed);
        Assert.Equal(1, skirmish.AiSide);
        Assert.False(skirmish.AiAttacking);
        Assert.All(skirmish.Setup.Sides, side => Assert.Equal(
            new[] { "riflemen", "riflemen", "medic", "shotgunners", "heavy-infantry" }.OrderBy(t => t),
            side.Brigades.SelectMany(b => b.Sections).Select(s => s.TypeId).OrderBy(t => t)));
        Assert.Equal(new[] { "riflemen", "riflemen", "shotgunners", "heavy-infantry", "medic" },
            Assert.Single(skirmish.Setup.Sides[1].Brigades).Sections.Select(s => s.TypeId));
        Assert.False(skirmish.Setup.Sides[1].Brigades[0].Officer.PlayerControlled);
        Assert.False(skirmish.Setup.Sides[1].PlayerChooses);
    }

    [Fact]
    public void PCH_002_the_shipped_skirmish_gives_the_player_two_Officers_to_choose_from()
    {
        var side = Load().Setup.Sides[0];

        Assert.True(side.PlayerChooses);
        Assert.Equal(2, side.Brigades.Count);
        Assert.All(side.Brigades, brigade => Assert.False(brigade.Officer.PlayerControlled));
    }

    [Fact]
    public void AIO_008_the_runner_commands_the_AI_side_before_each_step()
    {
        var runner = Chosen();

        Assert.Equal(1, runner.Elapse(33_334));

        // Its orders are logged at step 0, so they were given before the first step.
        Assert.NotEmpty(runner.State.Log.Skip(1));
        Assert.All(runner.State.Log, entry => Assert.Equal(0, entry.Step));
    }

    [Fact]
    public void AIO_008_a_paused_runner_takes_no_step_and_gives_no_AI_order()
    {
        var runner = Chosen();
        var before = runner.State.ComputeHash();
        runner.Paused = true;

        Assert.Equal(0, runner.Elapse(Seconds(10)));
        Assert.Equal(0, runner.State.Step);
        Assert.Single(runner.State.Log);
        Assert.Equal(before, runner.State.ComputeHash());

        // The paused time is not made up afterwards.
        runner.Paused = false;
        Assert.Equal(30, runner.Elapse(Seconds(1)));
    }

    [Fact]
    public void MUL_015_part_of_a_step_is_carried_to_the_next_call()
    {
        var runner = Chosen();

        Assert.Equal(0, runner.Elapse(Seconds(0.02)));
        Assert.Equal(1, runner.Elapse(Seconds(0.02)));
        Assert.Throws<ArgumentOutOfRangeException>(() => runner.Elapse(Seconds(-1)));
    }

    [Theory]
    [InlineData("seed")]
    [InlineData("P-CMD-02")]
    [InlineData("map")]
    [InlineData("ai")]
    [InlineData("sides")]
    [InlineData("playerChooses")]
    public void DLV_014_a_missing_skirmish_value_is_an_error(string key)
    {
        var json = Shipped.Replace("\"" + key + "\":", "\"other\":");

        Assert.Throws<FormatException>(() => Skirmish.Parse(json, SectionTypeTable.LoadShipped()));
    }

    [Fact]
    public void CMD_017_a_side_with_more_Sections_than_P_CMD_02_is_an_error()
    {
        var json = Shipped.Replace("\"P-CMD-02\": 12", "\"P-CMD-02\": 4");

        Assert.Throws<FormatException>(() => Skirmish.Parse(json, SectionTypeTable.LoadShipped()));
    }

    // The shipped skirmish with more Riflemen on the second side, which starts with five Sections.
    private static string WithSecondSide(int sections)
    {
        const string Last = "{ \"type\": \"medic\", \"at\": [56, -6], \"facing\": 180 }";
        Assert.Contains(Last, Shipped);
        return Shipped.Replace(Last, Last + string.Concat(Enumerable.Range(0, sections - 5).Select(i =>
            ", { \"type\": \"riflemen\", \"at\": [50, " + (i * 6 - 24) + "], \"facing\": 180 }")));
    }

    [Fact]
    public void CMD_017_a_skirmish_with_12_Sections_on_a_side_can_be_started()
    {
        var skirmish = Skirmish.Parse(WithSecondSide(12), SectionTypeTable.LoadShipped());

        var state = Start(skirmish).State;

        Assert.Equal(12, state.Sides[1].Brigades.Sum(b => b.Sections.Count));
    }

    [Fact]
    public void CMD_017_a_skirmish_with_13_Sections_on_a_side_is_refused()
    {
        var json = WithSecondSide(13);

        Assert.Throws<FormatException>(() => Skirmish.Parse(json, SectionTypeTable.LoadShipped()));
    }
}
