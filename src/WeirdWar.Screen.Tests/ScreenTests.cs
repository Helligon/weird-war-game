using System.Diagnostics;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class ScreenTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "WeirdWar.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string UnityFile(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { RepoRoot(), "src", "WeirdWar.Unity" }.Concat(parts).ToArray()));

    [Fact]
    public void SCR_001_turn_text_names_the_active_faction_of_the_demo_game()
    {
        Assert.Equal("EAST'S TURN", TurnText.For(DemoGame.Start()));
    }

    [Fact]
    public void SCR_001_turn_text_follows_the_state_after_a_command()
    {
        var state = DemoGame.Start();

        Assert.True(state.ApplyCommand(new EndTurnCommand(state.ActiveFaction)).Accepted);

        Assert.Equal("WEST'S TURN", TurnText.For(state));
    }

    [Fact]
    public void DLV_012_screen_assembly_references_no_unity_assembly()
    {
        var references = typeof(TurnText).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.Contains("WeirdWar.Core", references);
        Assert.DoesNotContain(references, r => r.StartsWith("Unity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SCR_002_launch_options_without_arguments_are_a_normal_start()
    {
        var options = LaunchOptions.Parse(new[] { "/some/app", "-logFile", "x.log" });

        Assert.Null(options.ScreenshotPath);
        Assert.Equal(Situations.Start, options.Situation);
    }

    [Fact]
    public void DLV_011_launch_options_read_the_screenshot_path_and_situation()
    {
        var options = LaunchOptions.Parse(new[] { "app", "-screenshot", "/tmp/a.png", "-situation", "second-turn" });

        Assert.Equal("/tmp/a.png", options.ScreenshotPath);
        Assert.Equal("second-turn", options.Situation);
    }

    [Theory]
    [InlineData("-screenshot")]
    [InlineData("-situation")]
    public void DLV_011_launch_options_reject_a_missing_value(string flag)
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "app", flag }));
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "app", flag, "-logFile" }));
    }

    [Fact]
    public void DLV_013_a_situation_is_the_demo_game_plus_commands()
    {
        var expected = DemoGame.Start();
        Assert.Equal(expected.ComputeHash(), Situations.Build(Situations.Start).ComputeHash());

        expected.ApplyCommand(new EndTurnCommand(expected.ActiveFaction));

        Assert.Equal(expected.ComputeHash(), Situations.Build("second-turn").ComputeHash());
    }

    [Fact]
    public void DLV_013_an_unknown_situation_is_an_error()
    {
        Assert.Throws<ArgumentException>(() => Situations.Build("nope"));
    }

    [Fact]
    public void TEC_015_the_project_is_on_the_pinned_editor_version()
    {
        Assert.Contains("m_EditorVersion: 6000.3.29f1\n", UnityFile("ProjectSettings", "ProjectVersion.txt"));
    }

    [Fact]
    public void TEC_020_the_project_uses_the_input_system_and_not_the_input_manager()
    {
        Assert.Contains("\"com.unity.inputsystem\"", UnityFile("Packages", "manifest.json"));
        // 0 = legacy Input Manager, 1 = Input System, 2 = both.
        Assert.Contains("activeInputHandler: 1\n", UnityFile("ProjectSettings", "ProjectSettings.asset"));
    }

    [Fact]
    public void TEC_016_no_dll_is_committed_and_the_unity_copies_are_ignored()
    {
        Assert.DoesNotContain(
            Git("ls-files", "src").Output.Split('\n'),
            f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        foreach (var name in new[] { "WeirdWar.Core.dll", "WeirdWar.Screen.dll", "Data/parameters.txt" })
            Assert.Equal(0, Git("check-ignore", "-q", "src/WeirdWar.Unity/Assets/WeirdWarDlls/" + name).Code);
    }

    private static (int Code, string Output) Git(params string[] args)
    {
        var info = new ProcessStartInfo("git") { WorkingDirectory = RepoRoot(), RedirectStandardOutput = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
