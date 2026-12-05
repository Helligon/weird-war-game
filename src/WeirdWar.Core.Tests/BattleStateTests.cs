using System.Text.RegularExpressions;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleStateTests
{
    private static BattleSettings Settings() => BattleSettings.Parse(SettingsJson(30));

    private static string SettingsJson(int stepsPerSecond) =>
        "{" + TestWeapons.Json("riflemen") + "\"stepsPerSecond\":" + stepsPerSecond + ",\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25,\"P-CMD-09\":{\"riflemen\":300,\"officer\":300},\"P-CMD-10\":{\"riflemen\":150,\"officer\":150}}";

    // One Officer a side and no Sections: with no Units at all a battle is over at once (VIC-001).
    private static SideSetup Side(string faction) => new(faction, new[]
        { new BrigadeSetup(Array.Empty<SectionSetup>(), new BattleOfficerSetup("generic", default, default, playerControlled: true)) });

    private static BattleSetup OfficersOnly() =>
        new(Side("red"), Side("blue"),
            new BattleMap(new(Fixed.FromInt(-16384), Fixed.FromInt(-16384)), new(Fixed.FromInt(16384), Fixed.FromInt(16384)), BattleEdge.West, BattleEdge.East));

    private static SectionTypeTable Types() => SectionTypeTable.LoadShipped();

    /// <summary>Test-only command: draws random numbers, or is rejected.</summary>
    private sealed class DrawCommand : IBattleCommand
    {
        private readonly string? _reason;
        public DrawCommand(int draws = 1, string? reason = null) { Draws = draws; _reason = reason; }
        public int Draws { get; }
        public List<int> Drawn { get; } = new();
        public string Canonical => "testdraw " + Draws;
        public string? Validate(BattleState state) => _reason;
        public void Apply(BattleState state)
        {
            for (var i = 0; i < Draws; i++) Drawn.Add(state.Random.NextInt(1_000_000));
        }
    }

    private static void StepTo(BattleState state, int step)
    {
        while (state.Step < step) state.Advance();
    }

    [Fact]
    public void MUL_015_the_clock_reads_the_number_of_steps_taken_and_nothing_else_advances_it()
    {
        var state = new BattleState(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules);
        Assert.Equal(0, state.Step);

        for (var i = 0; i < 90; i++) state.Advance();
        state.ApplyCommand(new DrawCommand());
        state.ComputeHash();

        Assert.Equal(90, state.Step);
    }

    [Fact]
    public void MUL_015_an_accepted_command_is_logged_with_its_step()
    {
        var state = new BattleState(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules);
        var first = new DrawCommand();
        var second = new DrawCommand(2);
        StepTo(state, 7);

        Assert.True(state.ApplyCommand(first).Accepted);
        Assert.True(state.ApplyCommand(second).Accepted);

        Assert.Equal(new[] { (7, (IBattleCommand)first), (7, second) }, state.Log.Select(e => (e.Step, e.Command)));
    }

    private static BattleState Play(ulong seed, out DrawCommand a, out DrawCommand b)
    {
        var state = new BattleState(Settings(), seed, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules);
        a = new DrawCommand(3);
        b = new DrawCommand(2);
        StepTo(state, 4);
        state.ApplyCommand(a);
        StepTo(state, 9);
        state.ApplyCommand(b);
        StepTo(state, 12);
        return state;
    }

    [Fact]
    public void MUL_015_replaying_the_same_setup_seed_and_log_gives_the_same_hash()
    {
        var played = Play(42, out var a, out var b);
        var drawn = a.Drawn.Concat(b.Drawn).ToList();
        a.Drawn.Clear();
        b.Drawn.Clear();

        var replayed = BattleState.Replay(Settings(), 42, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules, played.Log, played.Step);

        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(drawn, a.Drawn.Concat(b.Drawn));
    }

    [Fact]
    public void MUL_015_a_different_seed_gives_different_random_draws_and_a_different_hash()
    {
        var one = Play(42, out var a, out _);
        var two = Play(43, out var c, out _);

        Assert.NotEqual(a.Drawn, c.Drawn);
        Assert.NotEqual(one.ComputeHash(), two.ComputeHash());
    }

    [Fact]
    public void MUL_015_the_hash_covers_the_step_the_setup_and_when_each_command_was_applied()
    {
        string Hash(int stepsPerSecond, int commandStep, int end)
        {
            var state = new BattleState(BattleSettings.Parse(SettingsJson(stepsPerSecond)), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules);
            StepTo(state, commandStep);
            state.ApplyCommand(new DrawCommand());
            StepTo(state, end);
            return state.ComputeHash();
        }

        Assert.Equal(Hash(30, 2, 5), Hash(30, 2, 5));
        Assert.NotEqual(Hash(30, 2, 5), Hash(30, 2, 6));
        Assert.NotEqual(Hash(30, 2, 5), Hash(30, 3, 5));
        Assert.NotEqual(Hash(30, 2, 5), Hash(60, 2, 5));
    }

    [Fact]
    public void MUL_015_replay_fails_on_a_log_it_cannot_reproduce()
    {
        var rejected = new[] { new BattleLogEntry(0, new DrawCommand(1, "no")) };
        var backwards = new[] { new BattleLogEntry(5, new DrawCommand()), new BattleLogEntry(4, new DrawCommand()) };
        var beyondEnd = new[] { new BattleLogEntry(11, new DrawCommand()) };

        Assert.Throws<ReplayDivergenceException>(() => BattleState.Replay(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules, rejected, 10));
        Assert.Throws<ReplayDivergenceException>(() => BattleState.Replay(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules, backwards, 10));
        Assert.Throws<ReplayDivergenceException>(() => BattleState.Replay(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules, beyondEnd, 10));
    }

    [Fact]
    public void TEC_021_a_rejected_command_changes_nothing_and_is_not_logged()
    {
        var state = new BattleState(Settings(), 1, OfficersOnly(), Types(), TestHits.Shipped, TestHits.Rules);
        state.Advance();
        var before = state.ComputeHash();

        var result = state.ApplyCommand(new DrawCommand(1, "Not allowed."));

        Assert.False(result.Accepted);
        Assert.Equal("Not allowed.", result.Reason);
        Assert.Equal(before, state.ComputeHash());
        Assert.Empty(state.Log);
    }

    [Fact]
    public void DLV_014_the_step_length_comes_from_the_shipped_data_file_with_no_default()
    {
        Assert.True(BattleSettings.LoadShipped().StepsPerSecond > 0);
        Assert.Throws<FormatException>(() => BattleSettings.Parse("{}"));
        Assert.Throws<FormatException>(() => BattleSettings.Parse("{\"stepsPerSecond\":0}"));
        Assert.Throws<FormatException>(() => BattleSettings.Parse("{\"stepsPerSecond\":\"30\"}"));
    }

    private static readonly Regex Banned = new(
        @"\b(float|double|decimal|Single|Double|Decimal|Half|Math|MathF|System\.Numerics|DateTime|DateTimeOffset|Stopwatch|TimeSpan|Timer|TickCount|Environment|System\.Random|Guid)\b|\bnew Random\b|\b\d+(\.\d+)?[fFdDmM]\b|(?<![\w.])\d+\.\d+");

    private static string WithoutCommentsAndStrings(string source) =>
        Regex.Replace(source, "//[^\n]*|/\\*.*?\\*/|\"(\\\\.|[^\"\\\\])*\"", " ", RegexOptions.Singleline);

    [Fact]
    public void MUL_016_battle_code_uses_no_floating_point_platform_trigonometry_or_wall_clock()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "WeirdWar.Core", "Battle")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var core = Path.Combine(dir!.FullName, "WeirdWar.Core");
        var files = Directory.GetFiles(Path.Combine(core, "Battle"), "*.cs", SearchOption.AllDirectories)
            .Append(Path.Combine(core, "Simulation", "SeededRandom.cs"))
            .ToList();

        Assert.True(files.Count > 1);
        foreach (var file in files)
        {
            var match = Banned.Match(WithoutCommentsAndStrings(File.ReadAllText(file)));
            Assert.False(match.Success, Path.GetFileName(file) + " uses " + match.Value);
        }
    }

    [Theory]
    [InlineData("float x;")]
    [InlineData("var y = Math.Sin(a);")]
    [InlineData("var z = 1.5;")]
    [InlineData("var w = 2f;")]
    [InlineData("var t = DateTime.Now;")]
    public void MUL_016_the_guard_catches_banned_code(string code)
    {
        Assert.Matches(Banned, WithoutCommentsAndStrings(code));
    }
}
