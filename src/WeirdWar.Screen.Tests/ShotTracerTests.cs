using WeirdWar.Core;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen.Tests;

public class ShotTracerTests
{
    private static SkirmishSession Load()
    {
        var session = SkirmishSession.Load(SkirmishSession.Advance);
        return session;
    }

    private static int StepsOf(float seconds, SkirmishSession session) =>
        (int)Math.Ceiling(seconds * session.State.Settings.StepsPerSecond);

    // One step at a time, as the screen sees it, until a step has a shot for which the test is true.
    private static BattleShot PlayUntil(SkirmishSession session, Func<BattleShot, bool> wanted)
    {
        var step = 1_000_000 / session.State.Settings.StepsPerSecond;
        for (var i = 0; i < 60 * session.State.Settings.StepsPerSecond * 5; i++)
        {
            session.Runner.Elapse(step);
            session.Tracers.Observe(session.State);
            var found = session.State.Shots.FirstOrDefault(wanted);
            if (found != null) return found;
        }
        throw new Xunit.Sdk.XunitException("No such shot was fired.");
    }

    private static bool Same(ShotTracer t, BattleShot s) =>
        t.FromX == SkirmishSession.Metres(s.Origin.X) && t.FromY == SkirmishSession.Metres(s.Origin.Y)
        && t.ToX == SkirmishSession.Metres(s.End.X) && t.ToY == SkirmishSession.Metres(s.End.Y);

    [Fact]
    public void CMD_028_an_AI_Section_shot_shows_a_tracer_from_the_shooter_along_the_shot_that_then_goes()
    {
        var session = Load();
        var shot = PlayUntil(session, s => s.ShooterSectionId >= 0);

        var shown = session.Tracers.Shown(session.State).Single(t => Same(t, shot) && t.LineShown);
        Assert.False(shown.OfficerShot);

        for (var i = 0; i < StepsOf(ShotTracers.TracerSeconds, session); i++) session.State.Advance();
        session.Tracers.Observe(session.State);
        Assert.DoesNotContain(session.Tracers.Shown(session.State), t => Same(t, shot) && t.LineShown);
    }

    [Fact]
    public void CMD_028_an_AI_Officer_shot_shows_a_tracer()
    {
        var session = Load();
        var shot = PlayUntil(session, s => s.ShooterOfficerId >= 0);

        Assert.Contains(session.Tracers.Shown(session.State), t => Same(t, shot) && t.LineShown && t.OfficerShot);
    }

    [Fact]
    public void CMD_028_the_players_Officer_firing_by_command_shows_a_tracer()
    {
        var session = Load();
        var other = session.State.Sides[session.OwnSide].Brigades.Select(b => b.Officer).First(o => o.IsPlayerControlled);
        var result = session.State.ApplyCommand(new OfficerFireCommand(other.Id));
        Assert.True(result.Accepted, result.Reason);
        Assert.Single(session.State.Shots);
        session.Tracers.Observe(session.State);

        Assert.Contains(session.Tracers.Shown(session.State), t => t.LineShown && t.OfficerShot
            && t.FromX == SkirmishSession.Metres(other.Position.X) && t.FromY == SkirmishSession.Metres(other.Position.Y));
    }

    [Fact]
    public void CMD_028_a_hit_shows_a_marker_at_the_target_for_a_short_time_and_a_miss_shows_none()
    {
        var session = Load();
        var hit = PlayUntil(session, s => s.Kind == ShotHitKind.Unit || s.Kind == ShotHitKind.Officer);
        var marker = session.Tracers.Shown(session.State).First(t => Same(t, hit));
        Assert.True(marker.MarkerShown);

        // The tracer goes first and the marker stays a little longer.
        var steps = StepsOf(ShotTracers.TracerSeconds, session);
        Assert.True(StepsOf(ShotTracers.MarkerSeconds, session) > steps);
        for (var i = 0; i < steps; i++) session.State.Advance();
        session.Tracers.Observe(session.State);
        var later = session.Tracers.Shown(session.State).First(t => Same(t, hit));
        Assert.False(later.LineShown);
        Assert.True(later.MarkerShown);

        for (var i = 0; i < StepsOf(ShotTracers.MarkerSeconds, session); i++) session.State.Advance();
        session.Tracers.Observe(session.State);
        Assert.DoesNotContain(session.Tracers.Shown(session.State), t => Same(t, hit));
    }

    [Fact]
    public void CMD_028_a_miss_shows_a_tracer_but_no_marker()
    {
        var session = Load();
        var miss = PlayUntil(session, s => s.Kind == ShotHitKind.Nothing || s.Kind == ShotHitKind.Cover);

        var shown = session.Tracers.Shown(session.State).First(t => Same(t, miss));
        Assert.True(shown.LineShown);
        Assert.False(shown.MarkerShown);
    }

    [Fact]
    public void CMD_028_drawing_the_same_step_twice_does_not_duplicate_a_tracer()
    {
        var session = Load();
        PlayUntil(session, _ => true);
        var once = session.Tracers.Shown(session.State).Count;
        Assert.Equal(session.State.Shots.Count, once);

        session.Tracers.Observe(session.State);
        session.Tracers.Observe(session.State);

        Assert.Equal(once, session.Tracers.Shown(session.State).Count);
    }

    [Fact]
    public void CMD_028_a_long_frame_of_many_steps_draws_the_shots_of_each_step()
    {
        var perFrame = Load();
        var perStep = Load();
        // One frame a second, 20 or so steps each.
        for (var i = 0; i < 20; i++) perFrame.Elapse(1);
        var expected = 0;
        while (perStep.State.Step < perFrame.State.Step)
        {
            perStep.Runner.Elapse(1_000_000 / perStep.State.Settings.StepsPerSecond);
            expected += perStep.State.Shots.Count;
        }

        Assert.Equal(perFrame.State.Step, perStep.State.Step);
        Assert.True(expected > 0);
        Assert.Equal(expected, perFrame.Tracers.Taken);
    }

    [Fact]
    public void CMD_028_the_state_hash_is_the_same_whether_or_not_the_shots_are_drawn()
    {
        var drawn = Load();
        var plain = Load();
        for (var i = 0; i < 20 * 20; i++)
        {
            drawn.Elapse(0.05);
            drawn.Tracers.Shown(drawn.State);
            plain.Runner.Elapse(50_000);
        }

        Assert.Equal(plain.State.Step, drawn.State.Step);
        Assert.Equal(plain.State.ComputeHash(), drawn.State.ComputeHash());
    }

    [Fact]
    public void CMD_028_the_shooting_screenshot_position_has_a_tracer_and_a_marker_to_draw()
    {
        var session = SkirmishSession.Load(SkirmishSession.Shooting);

        var shown = session.Tracers.Shown(session.State);
        Assert.Contains(shown, t => t.LineShown && t.MarkerShown);
    }

    [Fact]
    public void CMD_028_Elapse_in_many_small_frames_and_in_one_long_frame_give_the_same_state_hash()
    {
        var small = Load();
        var long_ = Load();
        for (var i = 0; i < 100; i++) small.Elapse(0.05);
        long_.Elapse(5);

        Assert.Equal(small.State.Step, long_.State.Step);
        Assert.Equal(small.State.ComputeHash(), long_.State.ComputeHash());
    }

    [Fact]
    public void CMD_028_a_negative_or_NaN_time_is_refused_as_the_runner_did()
    {
        var session = Load();

        Assert.Throws<ArgumentOutOfRangeException>(() => session.Elapse(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Elapse(double.NaN));
    }

    [Fact]
    public void CMD_028_a_frame_covering_more_steps_than_a_tracer_lasts_still_shows_each_shot_once()
    {
        var session = Load();
        // Ten seconds is far longer than a tracer or a marker lasts.
        session.Elapse(10);

        var shown = session.Tracers.Shown(session.State);
        Assert.Equal(session.Tracers.Taken, shown.Count);
        Assert.True(shown.Count > 0);
        Assert.All(shown, t => Assert.True(t.LineShown));
        // Drawn once, they go when their time is up, unless new shots come.
        for (var i = 0; i < StepsOf(ShotTracers.MarkerSeconds, session); i++) session.State.Advance();
        Assert.DoesNotContain(session.Tracers.Shown(session.State), t => shown.Contains(t));
    }
}
