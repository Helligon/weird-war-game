using System.Text.Json.Nodes;
using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class TacticalViewTests
{
    private const double Frame = 1.0 / 60;
    private const float Aspect = 16f / 9f;

    private static (SkirmishSession Session, OfficerControls Controls, TacticalView View) Start(
        SkirmishSession? session = null)
    {
        session ??= SkirmishSession.Load(SkirmishSession.Start);
        Assert.True(session.Choose(session.Choices[0].OfficerId));
        var controls = new OfficerControls(session, new ThirdPersonSettings());
        return (session, controls, new TacticalView(session, controls, new TacticalSettings()));
    }

    // As the screen plays a frame: input first, then the time.
    private static List<IBattleCommand> Play(SkirmishSession session, TacticalView view, OfficerInput input, int frames = 1)
    {
        var sent = new List<IBattleCommand>();
        for (var i = 0; i < frames; i++)
        {
            sent.AddRange(view.Update(input, Frame, Aspect));
            session.Elapse(Frame);
        }
        return sent;
    }

    private static void Open(SkirmishSession session, TacticalView view)
    {
        Play(session, view, new OfficerInput { SwitchView = true });
        Play(session, view, default, 60);
    }

    private static IReadOnlyList<BattleSection> OwnSections(SkirmishSession session) =>
        session.State.Sides[session.OwnSide].Brigades.SelectMany(b => b.Sections).ToList();

    // Where a point at this height shows in a camera looking straight down: 0 to 1, up and right positive.
    private static (double X, double Y) Seen(ViewPose pose, double fieldOfView, double x, double y, double height)
    {
        var yaw = pose.Yaw * Math.PI / 180;
        var (dx, dy) = (x - pose.X, y - pose.Y);
        var half = (pose.Height - height) * Math.Tan(fieldOfView * Math.PI / 360);
        var right = dx * Math.Sin(yaw) - dy * Math.Cos(yaw);
        var up = dx * Math.Cos(yaw) + dy * Math.Sin(yaw);
        return (0.5 + right / (2 * half * Aspect), 0.5 + up / (2 * half));
    }

    private static OfficerInput ClickOn(TacticalView view, ThirdPersonSettings settings, BattleSection section)
    {
        var at = Seen(view.Camera(Aspect)!.Value, settings.FieldOfView, SkirmishSession.Metres(section.Position.X),
            SkirmishSession.Metres(section.Position.Y), BattleView.UnitHeight / 2);
        return new OfficerInput { Click = true, PointerX = at.X, PointerY = at.Y };
    }

    [Theory]
    [InlineData(16f / 9f)]
    [InlineData(4f / 3f)]
    [InlineData(21f / 9f)]
    public void CMD_001_the_key_opens_a_view_of_the_whole_map_from_straight_above_with_the_own_edge_at_the_bottom(float aspect)
    {
        var (session, controls, view) = Start();

        Open(session, view);

        Assert.True(view.IsOpen);
        var pose = view.Camera(aspect)!.Value;
        Assert.Equal(90, pose.Pitch, 3);
        // The player's edge is the west one, so east is up.
        Assert.Equal(BattleEdge.West, session.State.Map.SideEdges[session.OwnSide]);
        Assert.Equal(0, pose.Yaw, 3);
        var halfUp = pose.Height * Math.Tan(controls.Settings.FieldOfView * Math.PI / 360);
        var map = GroundRect.Between(session.State.Map.Min, session.State.Map.Max);
        Assert.Equal((map.X, map.Y), (pose.X, pose.Y));
        Assert.True(halfUp >= map.Width / 2 + BattleView.EdgeWidth);
        Assert.True(halfUp * aspect >= map.Depth / 2);
    }

    [Theory]
    [InlineData("west", "east")]
    [InlineData("east", "west")]
    [InlineData("south", "north")]
    [InlineData("north", "south")]
    public void CMD_001_whichever_edge_is_the_players_it_is_at_the_bottom(string own, string other)
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "skirmish.json")))!;
        json["map"]!["edges"] = new JsonArray(own, other);
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var (session, controls, view) = Start(new SkirmishSession(Skirmish.Parse(json.ToJsonString(), types).Start(
            BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)), 0));

        Open(session, view);

        var map = session.State.Map;
        var edge = BattleView.Edge(map, map.SideEdges[session.OwnSide]);
        var at = Seen(view.Camera(Aspect)!.Value, controls.Settings.FieldOfView, edge.X, edge.Y, 0);
        Assert.Equal(0.5, at.X, 3);
        Assert.InRange(at.Y, 0, 0.2);
    }

    [Fact]
    public void CMD_001_in_third_person_no_Section_can_be_selected_or_ordered()
    {
        var (session, controls, view) = Start();
        var section = OwnSections(session)[0];

        Assert.False(view.IsOpen);
        Assert.False(view.Select(section.Id));
        Assert.Null(view.SelectedSectionId);
        var sent = Play(session, view, new OfficerInput { Click = true, PointerX = 0.5, PointerY = 0.5 });

        Assert.Null(view.SelectedSectionId);
        Assert.All(sent, c => Assert.IsAssignableFrom<OfficerCommand>(c));
    }

    [Fact]
    public void CMD_002_in_the_tactical_view_no_step_is_taken_and_the_hash_does_not_change()
    {
        var (session, _, view) = Start();
        Play(session, view, default, 30);

        Play(session, view, new OfficerInput { SwitchView = true });
        var (step, hash) = (session.State.Step, session.State.ComputeHash());
        Play(session, view, new OfficerInput { Forward = true, LookX = 30, Click = true }, 600);
        session.Elapse(60);

        Assert.Equal(step, session.State.Step);
        Assert.Equal(hash, session.State.ComputeHash());
    }

    [Fact]
    public void CMP_005_a_skirmish_pauses_in_the_tactical_view_until_the_camera_is_back()
    {
        var (session, _, view) = Start();
        Assert.False(session.Runner.Paused);

        Open(session, view);
        Assert.True(session.Runner.Paused);
        Play(session, view, new OfficerInput { SwitchView = true }, 1);
        Assert.False(view.IsOpen);
        Assert.True(session.Runner.Paused);
        Play(session, view, default, 60);

        Assert.False(session.Runner.Paused);
    }

    [Fact]
    public void CMD_017_ten_Sections_and_the_Officers_are_all_in_view_and_each_Section_is_selected_singly()
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "skirmish.json")))!;
        var brigades = json["sides"]![0]!["brigades"]!.AsArray();
        for (var b = 0; b < 2; b++)
            brigades[b]!["sections"] = new JsonArray(Enumerable.Range(0, 5).Select(i => (JsonNode)new JsonObject
            {
                ["type"] = "riflemen",
                ["at"] = new JsonArray(-54 + b * 12, -32 + i * 16),
                ["facing"] = 0,
            }).ToArray());
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var (session, controls, view) = Start(new SkirmishSession(Skirmish.Parse(json.ToJsonString(), types).Start(
            BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)), 0));

        Open(session, view);

        var pose = view.Camera(Aspect)!.Value;
        Assert.All(session.Labels, label =>
        {
            var at = Seen(pose, controls.Settings.FieldOfView, label.X, label.Y, BattleView.OfficerHeight);
            Assert.InRange(at.X, 0, 1);
            Assert.InRange(at.Y, 0, 1);
        });
        var sections = OwnSections(session);
        Assert.Equal(10, sections.Count);
        foreach (var section in sections)
        {
            Play(session, view, ClickOn(view, controls.Settings, section));
            Assert.Equal(section.Id, view.SelectedSectionId);
        }
    }

    [Fact]
    public void CMD_016_only_a_friendly_Section_is_selected_and_a_right_click_on_empty_ground_clears_it()
    {
        var (session, controls, view) = Start();
        Open(session, view);
        var own = OwnSections(session)[0];
        var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0];

        Assert.True(view.Select(own.Id));
        Assert.False(view.Select(enemy.Id));
        Assert.Equal(own.Id, view.SelectedSectionId);
        // The middle of the map's foot, away from every Section.
        var empty = Seen(view.Camera(Aspect)!.Value, controls.Settings.FieldOfView, -30, 0, 0);
        Assert.All(OwnSections(session), s => Assert.True(Math.Abs(SkirmishSession.Metres(s.Position.X) + 30) > 10));
        Play(session, view, new OfficerInput { Deselect = true, PointerX = empty.X, PointerY = empty.Y });
        Assert.Null(view.SelectedSectionId);
        Play(session, view, new OfficerInput { Click = true, PointerX = empty.X, PointerY = empty.Y });
        Assert.Null(view.SelectedSectionId);

        Assert.True(view.Select(own.Id));
        Play(session, view, new OfficerInput { SwitchView = true });
        Assert.Null(view.SelectedSectionId);
    }

    [Fact]
    public void PCH_011_the_camera_passes_through_in_between_positions_both_ways_and_ends_on_the_target()
    {
        var (session, controls, view) = Start();
        var behind = view.Camera(Aspect)!.Value;
        var third = controls.Camera!.Value;
        Assert.Equal((third.X, third.Y, third.Height), (behind.X, behind.Y, behind.Height));
        var settings = new TacticalSettings();
        var frames = (int)Math.Ceiling(settings.SweepSeconds / Frame) + 1;

        List<ViewPose> Sweep()
        {
            var poses = new List<ViewPose>();
            Play(session, view, new OfficerInput { SwitchView = true });
            poses.Add(view.Camera(Aspect)!.Value);
            for (var i = 0; i < frames; i++)
            {
                Play(session, view, default);
                poses.Add(view.Camera(Aspect)!.Value);
            }
            return poses;
        }

        var up = Sweep();
        var above = up[^1];
        Assert.Equal(90, above.Pitch);
        var down = Sweep();

        Assert.Equal(behind, down[^1]);
        foreach (var poses in new[] { up, down })
        {
            var between = poses.Where(p => p.Height > behind.Height && p.Height < above.Height).ToList();
            Assert.True(between.Count > 20);
            Assert.All(between, p => Assert.InRange(p.Pitch, behind.Pitch, above.Pitch));
        }
        Assert.Equal(up.Select(p => p.Height).OrderBy(h => h), up.Select(p => p.Height));
        Assert.Equal(down.Select(p => p.Height).OrderByDescending(h => h), down.Select(p => p.Height));
    }

    [Fact]
    public void PCH_011_switching_back_part_way_turns_round_from_where_the_camera_is()
    {
        var (session, _, view) = Start();
        Play(session, view, new OfficerInput { SwitchView = true });
        Play(session, view, default, 10);
        var before = view.Camera(Aspect)!.Value;

        view.Update(new OfficerInput { SwitchView = true }, 0, Aspect);

        Assert.Equal(before, view.Camera(Aspect)!.Value);
    }

    [Fact]
    public void CMD_002_back_in_third_person_the_battle_resumes_with_no_held_movement_stuck_on()
    {
        var (session, controls, view) = Start();
        Play(session, view, new OfficerInput { Forward = true }, 10);
        var officer = controls.Officer!;
        Assert.NotNull(officer.Heading);

        var sent = Play(session, view, new OfficerInput { Forward = true, SwitchView = true });
        Assert.IsType<OfficerStopCommand>(Assert.Single(sent));
        Play(session, view, default, 60);
        var (step, at) = (session.State.Step, officer.Position);
        Play(session, view, new OfficerInput { SwitchView = true });
        Play(session, view, default, 120);

        Assert.True(session.State.Step > step);
        Assert.Null(officer.Heading);
        Assert.Equal(at, officer.Position);
    }

    [Fact]
    public void PCH_010_opening_the_tactical_view_drops_a_click_still_waiting_for_the_aim()
    {
        var (session, _, view) = Start();
        view.Update(new OfficerInput { LookX = 400 }, Frame, Aspect);
        Assert.Empty(view.Update(new OfficerInput { Click = true }, Frame, Aspect));

        Open(session, view);
        Play(session, view, new OfficerInput { SwitchView = true });
        var sent = Play(session, view, default, 120);

        Assert.DoesNotContain(sent, c => c is OfficerFireCommand);
        Assert.Empty(session.State.Shots);
    }

    [Fact]
    public void PCH_002_there_is_no_tactical_view_before_an_Officer_is_chosen()
    {
        var session = SkirmishSession.Load(SkirmishSession.Start);
        var view = new TacticalView(session, new OfficerControls(session, new ThirdPersonSettings()), new TacticalSettings());

        view.Update(new OfficerInput { SwitchView = true }, Frame, Aspect);

        Assert.False(view.IsOpen);
        Assert.Null(view.Camera(Aspect));
    }

    private static void Kill(IEnumerable<BattleSide> sides)
    {
        // Damage is the core's own, and no command kills.
        var damage = typeof(BattleOfficer).GetMethod("Damage", System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var officer in sides.SelectMany(s => s.Brigades).Select(b => b.Officer))
            damage.Invoke(officer, new object[] { officer.Health });
    }

    [Fact]
    public void CMD_002_time_is_resumed_and_paused_again_with_the_view_open()
    {
        var (session, _, view) = Start();
        Open(session, view);
        Assert.False(view.TimeRunning);
        var step = session.State.Step;

        Play(session, view, new OfficerInput { ToggleTime = true });
        Play(session, view, default, 60);

        Assert.True(view.IsOpen);
        Assert.True(view.TimeRunning);
        Assert.True(session.State.Step > step);
        Play(session, view, new OfficerInput { ToggleTime = true });
        var stopped = session.State.Step;
        Play(session, view, default, 60);
        Assert.False(view.TimeRunning);
        Assert.Equal(stopped, session.State.Step);
    }

    [Fact]
    public void CMD_002_time_cannot_be_toggled_in_third_person_and_a_reopened_view_is_paused()
    {
        var (session, _, view) = Start();
        Assert.Empty(view.ToggleTime());
        Assert.False(view.TimeRunning);
        Open(session, view);
        view.ToggleTime();

        Play(session, view, new OfficerInput { SwitchView = true });
        Assert.False(view.TimeRunning);
        // CMP-005: paused until the camera is back.
        Assert.True(session.Runner.Paused);
        Play(session, view, default, 60);
        Open(session, view);

        Assert.False(view.TimeRunning);
        Assert.True(session.Runner.Paused);
    }

    [Fact]
    public void CMD_004_the_Officer_is_handed_to_the_AI_when_time_runs_and_taken_back_on_leaving_by_command()
    {
        var (session, controls, view) = Start();
        Open(session, view);
        var officer = controls.Officer!;
        Assert.False(officer.IsHandedOver);

        var resumed = Play(session, view, new OfficerInput { ToggleTime = true });
        Assert.IsType<OfficerHandOverCommand>(Assert.Single(resumed));
        Assert.True(officer.IsHandedOver);
        Assert.Empty(Play(session, view, new OfficerInput { ToggleTime = true }));
        Assert.Empty(Play(session, view, new OfficerInput { ToggleTime = true }));
        var left = Play(session, view, new OfficerInput { SwitchView = true });

        Assert.IsType<OfficerTakeBackCommand>(Assert.Single(left));
        Assert.False(officer.IsHandedOver);
        Assert.Equal(new[] { "OfficerHandOverCommand", "OfficerTakeBackCommand" },
            session.State.Log.Select(e => e.Command.GetType().Name).Where(n => n.Contains("Over") || n.Contains("Back")));
    }

    [Fact]
    public void CMD_004_PCH_001_taking_the_Officer_back_aims_where_it_now_faces()
    {
        var (session, controls, view) = Start();
        Open(session, view);
        var officer = controls.Officer!;
        Play(session, view, new OfficerInput { ToggleTime = true });
        // The AI turns the Officer while it has it.
        var turned = officer.Facing + FixedAngle.FromDegrees(90);
        Face(officer, turned);

        var sent = Play(session, view, new OfficerInput { SwitchView = true }, 120);

        Assert.DoesNotContain(sent, c => c is OfficerAimCommand);
        Assert.Equal(turned, controls.Aim);
        Assert.Equal(turned, officer.Facing);
    }

    private static void Face(BattleOfficer officer, FixedAngle facing) =>
        typeof(BattleOfficer).GetProperty(nameof(BattleOfficer.Facing))!.SetValue(officer, facing);

    [Fact]
    public void PCH_006_CMD_001_with_no_living_Officer_the_tactical_view_opens_paused_and_is_the_only_view()
    {
        var (session, _, view) = Start();
        Play(session, view, default, 10);
        Kill(new[] { session.State.Sides[session.OwnSide] });
        var step = session.State.Step;

        view.Update(default, Frame, Aspect);

        Assert.True(view.IsOpen);
        Assert.True(view.Arrived);
        Assert.True(session.Runner.Paused);
        Assert.Equal(90, view.Camera(Aspect)!.Value.Pitch);
        Play(session, view, new OfficerInput { SwitchView = true }, 60);
        Assert.True(view.IsOpen);
        Assert.Equal(step, session.State.Step);

        var section = OwnSections(session)[0];
        Assert.True(view.Select(section.Id));
        Assert.NotEmpty(view.Give(TacticalOrder.FallBack));
        Assert.Null(view.Refusal);
        Assert.Empty(view.ToggleTime());
        Play(session, view, default, 60);
        Assert.True(session.State.Step > step);
        view.ToggleTime();
        Assert.True(session.Runner.Paused);
    }

    [Fact]
    public void CMD_016_a_selected_Section_destroyed_while_time_runs_is_no_longer_selected()
    {
        var (session, _, view) = Start();
        Open(session, view);
        var section = OwnSections(session)[0];
        Assert.True(view.Select(section.Id));

        typeof(BattleSection).GetMethod("Damage", System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic)!.Invoke(section, new object[] { section.Health });

        Assert.Null(view.SelectedKey);
        Assert.Empty(view.Offered);
    }

    [Fact]
    public void CMD_017_labels_are_moved_towards_the_middle_until_they_cover_no_Unit_or_other_label()
    {
        // Screen pixels, y down: a Unit near the foot, one near the top, and two labels on each.
        var units = new[] { new ScreenBox(95, 640, 10, 10), new ScreenBox(95, 70, 10, 10) };
        var labels = new[]
        {
            new ScreenBox(50, 625, 100, 20), new ScreenBox(60, 625, 100, 20),
            new ScreenBox(50, 62, 100, 20), new ScreenBox(60, 62, 100, 20), new ScreenBox(400, 300, 100, 20),
        };

        var placed = BattleView.Unstack(labels, units, 360);

        Assert.All(placed, a => Assert.DoesNotContain(units, a.Overlaps));
        for (var i = 0; i < placed.Count; i++)
            for (var j = i + 1; j < placed.Count; j++)
                Assert.False(placed[i].Overlaps(placed[j]));
        Assert.Equal(labels.Select(l => l.X), placed.Select(p => p.X));
        // Towards the middle only, and one with room stays put.
        Assert.All(placed.Zip(labels), p => Assert.True(Math.Abs(p.First.Y - 360) <= Math.Abs(p.Second.Y - 360)));
        Assert.Equal(300, placed[4].Y);
    }

    [Fact]
    public void CMD_017_Unstack_returns_for_200000_random_layouts_and_leaves_no_overlap()
    {
        var random = new Random(685);
        var worst = Task.Run(() =>
        {
            for (var n = 0; n < 200_000; n++)
            {
                var units = Enumerable.Range(0, random.Next(0, 13)).Select(_ => new ScreenBox(
                    (float)(random.NextDouble() * 1200), (float)(random.NextDouble() * 700),
                    (float)(8 + random.NextDouble() * 20), (float)(8 + random.NextDouble() * 20))).ToArray();
                var labels = Enumerable.Range(0, random.Next(1, 9)).Select(_ => new ScreenBox(
                    (float)(random.NextDouble() * 1200), (float)(random.NextDouble() * 700),
                    (float)(40 + random.NextDouble() * 60), (float)(18 + random.NextDouble() * 6))).ToArray();
                var placed = BattleView.Unstack(labels, units, 360);
                for (var i = 0; i < placed.Count; i++)
                {
                    if (units.Any(placed[i].Overlaps)) return n;
                    for (var j = i + 1; j < placed.Count; j++)
                        if (placed[i].Overlaps(placed[j])) return n;
                }
            }
            return -1;
        });
        Assert.True(worst.Wait(TimeSpan.FromSeconds(60)), "Unstack did not return in time");
        Assert.Equal(-1, worst.Result);
    }

    [Fact]
    public void CMD_001_a_screenshot_run_can_be_launched_in_the_tactical_view_with_orders()
    {
        Assert.True(LaunchOptions.Parse(new[] { "-skirmish", "-tactical", "-orders" }).Orders);
        Assert.False(LaunchOptions.Parse(new[] { "-skirmish", "-tactical" }).Orders);
        Assert.True(LaunchOptions.Parse(new[] { "-skirmish", "-tactical", "-target" }).Target);
        Assert.False(LaunchOptions.Parse(new[] { "-skirmish", "-tactical" }).Target);
        Assert.True(LaunchOptions.Parse(new[] { "-skirmish", "-tactical", "-officer" }).Officer);
        Assert.False(LaunchOptions.Parse(new[] { "-skirmish", "-tactical" }).Officer);
        Assert.True(LaunchOptions.Parse(new[] { "-skirmish", "-tactical" }).Tactical);
        Assert.False(LaunchOptions.Parse(new[] { "-skirmish" }).Tactical);
    }
}
