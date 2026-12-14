using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class ReadyIndicatorTests
{
    private static (SkirmishSession Session, BattleOfficer Officer) Start(string? officerRate = null)
    {
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var skirmish = Skirmish.LoadShipped(types);
        var json = File.ReadAllText(ParameterTable.ShippedPath("battle.json"));
        if (officerRate != null) json = json.Replace("\"officer-rifle\": 15 }", "\"officer-rifle\": " + officerRate + " }");
        var runner = skirmish.Start(BattleSettings.Parse(json), types, new HitRules(parameters), new BattleRules(parameters));
        var session = new SkirmishSession(runner, 1 - skirmish.AiSide);
        var officer = session.State.Sides[session.OwnSide].Brigades[0].Officer;
        Assert.True(session.Choose(officer.Id));
        return (session, officer);
    }

    private static ReadyIndicator Read(SkirmishSession s, BattleOfficer o) => ReadyIndicator.Of(s.State, o);

    private static void Fire(SkirmishSession s, BattleOfficer o) => Assert.True(s.State.ApplyCommand(new OfficerFireCommand(o.Id)).Accepted);

    private static void Steps(SkirmishSession s, int steps)
    {
        for (var i = 0; i < steps; i++) s.State.Advance();
    }

    [Fact]
    public void CMD_029_an_Officer_who_has_not_fired_shows_ready()
    {
        var (session, officer) = Start();
        Assert.Equal(WeaponState.Ready, Read(session, officer).State);
        Assert.Equal("READY", Read(session, officer).Text);
    }

    [Fact]
    public void CMD_029_just_after_a_shot_the_indicator_shows_waiting_until_the_interval_has_passed()
    {
        var (session, officer) = Start();
        Fire(session, officer);

        var waiting = Read(session, officer);
        Assert.Equal(WeaponState.Waiting, waiting.State);
        Assert.Equal(0f, waiting.Charged, 3);
        Assert.Equal(officer.FiringInterval / (float)session.State.Settings.StepsPerSecond, waiting.SecondsLeft, 3);

        Steps(session, officer.FiringInterval - 1);
        Assert.Equal(WeaponState.Waiting, Read(session, officer).State);
        Assert.InRange(Read(session, officer).Charged, 0.5f, 0.999f);

        Steps(session, 1);
        Assert.Equal(WeaponState.Ready, Read(session, officer).State);
    }

    [Fact]
    public void CMD_029_the_indicator_agrees_with_whether_the_battle_accepts_a_shot()
    {
        var (session, officer) = Start();
        Fire(session, officer);
        for (var i = 0; i < officer.FiringInterval + 2; i++)
        {
            var ready = Read(session, officer).State == WeaponState.Ready;
            var accepted = session.State.ApplyCommand(new OfficerFireCommand(officer.Id)).Accepted;
            Assert.Equal(accepted, ready);
            if (accepted) return;
            session.State.Advance();
        }
        Assert.Fail("the Officer never became ready");
    }

    [Fact]
    public void CMD_029_the_indicator_follows_the_rate_of_fire_in_data()
    {
        var (slow, slowOfficer) = Start("6");
        var (fast, fastOfficer) = Start("60");
        Fire(slow, slowOfficer);
        Fire(fast, fastOfficer);

        Assert.Equal(10f, Read(slow, slowOfficer).SecondsLeft, 2);
        Assert.Equal(1f, Read(fast, fastOfficer).SecondsLeft, 2);
        Steps(fast, fast.State.Settings.StepsPerSecond);
        Assert.Equal(WeaponState.Ready, Read(fast, fastOfficer).State);
        Assert.Equal(WeaponState.Waiting, Read(slow, slowOfficer).State);
    }

    [Fact]
    public void CMD_025_a_sprinting_Officer_shows_not_ready_even_when_the_interval_has_passed()
    {
        var (session, officer) = Start();
        Assert.True(session.State.ApplyCommand(new OfficerMoveCommand(officer.Id, officer.Facing, true)).Accepted);

        Assert.True(officer.IsSprinting);
        Assert.Equal(WeaponState.NotReady, Read(session, officer).State);
        Assert.Equal("NOT READY", Read(session, officer).Text);
    }

    [Fact]
    public void CMD_029_a_walking_Officer_is_ready()
    {
        var (session, officer) = Start();
        Assert.True(session.State.ApplyCommand(new OfficerMoveCommand(officer.Id, officer.Facing, false)).Accepted);
        Assert.Equal(WeaponState.Ready, Read(session, officer).State);
    }

    [Fact]
    public void CMD_029_before_the_battle_has_started_the_indicator_shows_not_ready()
    {
        // An Officer not yet chosen: the battle waits for the choice.
        var parameters = ParameterTable.LoadShipped();
        var types = SectionTypeTable.LoadShipped();
        var skirmish = Skirmish.LoadShipped(types);
        var waiting = new SkirmishSession(
            skirmish.Start(BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)),
            1 - skirmish.AiSide);
        Assert.True(waiting.State.AwaitsOfficerChoice);
        Assert.Equal(WeaponState.NotReady,
            ReadyIndicator.Of(waiting.State, waiting.State.Sides[waiting.OwnSide].Brigades[0].Officer).State);
    }

    [Fact]
    public void CMD_029_reading_the_indicator_changes_nothing_in_the_battle()
    {
        var (session, officer) = Start();
        Fire(session, officer);
        var hash = session.State.ComputeHash();
        Read(session, officer);
        Assert.Equal(hash, session.State.ComputeHash());
    }
}
