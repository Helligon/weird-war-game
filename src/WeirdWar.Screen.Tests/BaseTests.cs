using WeirdWar.Core;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class BaseTests
{
    private static readonly (int Column, int Row) EastHq = (2, 6);
    private static readonly (int Column, int Row) WestHq = (17, 5);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static string Brigade(string faction, (int Column, int Row) at) =>
        "{\"faction\":\"" + faction + "\",\"at\":[" + at.Column + "," + at.Row
        + "],\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}";

    /// <summary>The demo map with the given Brigades, east to move.</summary>
    private static CampaignSession Custom(params string[] brigades)
    {
        var parameters = ParameterTable.LoadShippedDemo();
        var map = MapImporter.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-map.json")), parameters);
        var scenario = Scenario.Parse("{\"version\":1,\"brigades\":[" + string.Join(",", brigades) + "]}");
        return new CampaignSession(scenario.Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), parameters,
            cards: CardTable.LoadShipped()));
    }

    /// <summary>Two west Brigades next to east's HQ.</summary>
    private static CampaignSession AtTheGates() =>
        Custom(Brigade("east", (6, 6)), Brigade("west", (3, 6)), Brigade("west", (1, 6)));

    private static Brigade At(CampaignSession s, (int Column, int Row) hex) =>
        s.State.Brigades.Single(b => b.Position == HexCoord.FromOffset(hex.Column, hex.Row));

    private static int Health(Brigade b) => b.Sections.Sum(x => x.Health);

    private static ViewLocation Location(CampaignSession s, string id) =>
        s.State.FogOfWar!.ViewFor(s.State, s.State.ActiveFaction!).Locations.Single(l => l.Id == id);

    private static void EndTurn(CampaignSession s)
    {
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "newFob").Id));
        Assert.True(s.EndTurn());
    }

    [Fact]
    public void SCR_004_the_own_hq_has_its_own_panel_with_its_health()
    {
        var s = new CampaignSession(DemoGame.Start());
        Assert.Null(s.Base);

        Click(s, EastHq);

        var view = Location(s, "hq-east");
        Assert.Equal("HQ", s.Base!.Title);
        Assert.True(s.Base.Own);
        Assert.Equal(view.Health, s.Base.Health);
        Assert.Equal(view.MaxHealth, s.Base.MaxHealth);
        Assert.Equal("HEALTH " + view.Health + "/" + view.MaxHealth, s.Base.HealthText);
        Assert.False(s.CanAttack);
        Assert.Equal("YOUR HQ: PRESS BOMBARD, OR CLICK A BRIGADE", s.BottomLine);
    }

    [Fact]
    public void SCR_004_a_seen_enemy_hq_shows_its_health_and_offers_nothing_and_none_once_out_of_sight()
    {
        var s = Custom(Brigade("east", (16, 5)), Brigade("west", (11, 5)));
        Click(s, WestHq);

        var view = Location(s, "hq-west");
        Assert.True(view.InSightNow);
        Assert.Equal("ENEMY HQ", s.Base!.Title);
        Assert.False(s.Base.Own);
        Assert.Equal("HEALTH " + view.Health + "/" + view.MaxHealth, s.Base.HealthText);
        Assert.Equal(WestHq, s.SelectedHex);
        Assert.False(s.HqSelected);
        Assert.False(s.CanBombard);
        Assert.False(s.CanAttack);
        Assert.Empty(s.TargetHexes);
        Assert.Empty(s.MoveHexes);
        Assert.Equal("ENEMY HQ: CLICK ONE OF YOUR BRIGADES TO SELECT IT", s.BottomLine);

        var brigade = s.State.Brigades.Single(b => b.Faction == "east");
        var away = Reach.Of(s.State, "east", brigade.Id).Moves
            .OrderByDescending(m => m.Hex.DistanceTo(view.Position)).First();
        Assert.True(s.Send(new MoveBrigadeCommand("east", brigade.Id, away.Path)));
        Click(s, WestHq);

        Assert.False(Location(s, "hq-west").InSightNow);
        Assert.Equal("ENEMY HQ", s.Base!.Title);
        Assert.Null(s.Base.Health);
        Assert.Null(s.Base.MaxHealth);
        Assert.Equal("HEALTH NOT IN SIGHT", s.Base.HealthText);
    }

    [Fact]
    public void SCR_004_attack_marks_the_cores_targets_and_sends_the_command_for_the_chosen_enemy()
    {
        var s = AtTheGates();
        Click(s, EastHq);
        Assert.True(s.CanAttack);
        Assert.Equal("YOUR HQ: PRESS BOMBARD OR ATTACK, OR CLICK A BRIGADE", s.BottomLine);

        s.Attack();

        Assert.True(s.Attacking);
        Assert.Equal(Targets.BaseAttack(s.State, "east", "hq-east").Select(t => t.Hex.ToOffset()).ToHashSet(),
            s.TargetHexes.ToHashSet());
        Assert.Equal(2, s.TargetHexes.Count);
        Assert.Equal("CLICK A RED HEX TO ATTACK IT, OR PRESS CANCEL", s.BottomLine);

        var chosen = At(s, (1, 6));
        var other = At(s, (3, 6));
        var (before, otherBefore) = (Health(chosen), Health(other));
        Click(s, (1, 6));

        Assert.Equal(new BaseAttackCommand("east", "hq-east", chosen.Id), s.State.Log.Entries.Last().Command);
        Assert.True(Health(chosen) < before);
        Assert.Equal(otherBefore, Health(other));
        Assert.True(s.HqSelected);
        Assert.False(s.Attacking);
        Assert.Empty(s.TargetHexes);
        // MAP-044 is the core's: it offers nothing more this turn.
        Assert.False(s.CanAttack);
    }

    [Theory]
    [InlineData("button")]
    [InlineData("key")]
    [InlineData("click")]
    public void SCR_004_backing_out_of_an_attack_sends_nothing(string how)
    {
        var s = AtTheGates();
        Click(s, EastHq);
        s.Attack();
        var hash = s.State.ComputeHash();

        if (how == "button") s.Attack();
        else if (how == "key") s.CancelTargeting();
        else Click(s, (6, 6));

        Assert.False(s.Attacking);
        Assert.True(s.HqSelected);
        Assert.Equal(hash, s.State.ComputeHash());
    }

    [Fact]
    public void SCR_004_bombard_and_attack_replace_each_others_targeting()
    {
        var s = AtTheGates();
        Click(s, EastHq);
        s.Attack();

        s.Bombard();
        Assert.True(s.Targeting);
        Assert.False(s.Attacking);

        s.Attack();
        Assert.True(s.Attacking);
        Assert.False(s.Targeting);
    }

    [Fact]
    public void MAP_043_no_base_attack_happens_unless_the_player_triggers_it()
    {
        var s = AtTheGates();
        var enemy = At(s, (3, 6));
        var before = Health(enemy);

        Click(s, EastHq);
        // Pressing the button alone sends nothing.
        s.Attack();
        EndTurn(s);
        EndTurn(s);

        Assert.DoesNotContain(s.State.Log.Entries, e => e.Command is BaseAttackCommand);
        Assert.Equal(before, Health(enemy));
        Assert.False(s.Attacking);
    }

    [Fact]
    public void MAP_043_an_hq_on_cooldown_after_bombarding_still_offers_its_attack()
    {
        var s = AtTheGates();
        Click(s, EastHq);
        s.Bombard();
        Click(s, (3, 6));
        Assert.IsType<BombardCommand>(s.State.Log.Entries.Last().Command);
        Assert.NotNull(new BombardCommand("east", "hq-east", default).ShooterRefusal(s.State));

        Assert.True(s.CanAttack);
        s.Attack();
        Click(s, (1, 6));

        Assert.IsType<BaseAttackCommand>(s.State.Log.Entries.Last().Command);
    }

    [Fact]
    public void SCR_004_an_own_fob_has_a_panel_with_its_health_and_its_attack()
    {
        var s = new CampaignSession(DemoGame.Start());
        // East takes a Command territory for CP, then turns pass until it can place a New FOB Card.
        var east = s.State.Brigades.Single(b => b.Faction == "east" && b.Number == 1);
        var toCommand = Reach.Of(s.State, "east", east.Id).Moves.Single(m => m.Hex == HexCoord.FromOffset(6, 2));
        Assert.True(s.Send(new MoveBrigadeCommand("east", east.Id, toCommand.Path)));
        CardTarget? place = null;
        for (var turn = 0; turn < 200 && place == null; turn++)
        {
            // Over the hand limit the core offers no Card targets.
            while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "newFob").Id));
            if (s.State.ActiveFaction == "east" && s.Hand.Any(c => c.Id == "newFob"))
                place = CardTargets.Of(s.State, "east", "newFob").Targets.FirstOrDefault();
            if (place == null) EndTurn(s);
        }
        Assert.NotNull(place);
        Assert.True(s.Send(place!.Command));
        var fob = s.State.Locations.Single(l => l.Type == LocationType.Fob && l.Owner == "east");

        Click(s, fob.Position.ToOffset());

        Assert.Equal("FOB", s.Base!.Title);
        Assert.Equal(Location(s, fob.Id).Health, s.Base.Health);
        Assert.NotNull(s.Base.Health);
        Assert.False(s.CanBombard);
        Assert.False(s.CanAttack);
        Assert.Equal("YOUR FOB: CLICK A BRIGADE", s.BottomLine);

        // West's nearest Brigade marches up to it.
        var west = s.State.Brigades.Where(b => b.Faction == "west").OrderBy(b => b.Position.DistanceTo(fob.Position)).First();
        for (var turn = 0; turn < 20 && west.Position.DistanceTo(fob.Position) != 1; turn++)
        {
            EndTurn(s);
            if (s.State.ActiveFaction != "west") continue;
            // The core refuses a move while over the hand limit.
            while (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
            var move = Reach.Of(s.State, "west", west.Id).Moves.OrderBy(m => Math.Abs(m.Hex.DistanceTo(fob.Position) - 1)).First();
            Assert.True(s.Send(new MoveBrigadeCommand("west", west.Id, move.Path)));
        }
        Assert.Equal(1, west.Position.DistanceTo(fob.Position));
        while (s.State.ActiveFaction != "east") EndTurn(s);
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
        Click(s, fob.Position.ToOffset());

        Assert.True(s.CanAttack);
        Assert.Equal("YOUR FOB: PRESS ATTACK, OR CLICK A BRIGADE", s.BottomLine);
        s.Attack();
        Click(s, west.Position.ToOffset());

        Assert.Equal(new BaseAttackCommand("east", fob.Id, west.Id), s.State.Log.Entries.Last().Command);
    }
}
