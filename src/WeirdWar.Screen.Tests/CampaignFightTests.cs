using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>Fighting a campaign battle from the screen. East attacks in the "contact" position.</summary>
public class CampaignFightTests
{
    private static CampaignSession Attacked(GameState? state = null)
    {
        var s = new CampaignSession(state ?? Situations.Build("contact"));
        var attack = s.State.Brigades.Where(b => b.Faction == "east")
            .SelectMany(b => Reach.Of(s.State, "east", b.Id).Attacks.Select(a => (b.Id, a.Path))).First();
        Assert.True(s.Send(new MoveBrigadeCommand("east", attack.Id, attack.Path)));
        return s;
    }

    private static void Reinforcements(CampaignSession s)
    {
        while (s.Battle?.Reinforcements.Count > 0) Assert.True(s.Reinforce(s.Battle.Reinforcements.Count - 1));
    }

    private static CampaignSession Chosen(GameState? state = null)
    {
        var s = Attacked(state);
        Assert.True(s.Fight());
        Reinforcements(s);
        return s;
    }

    private static void Deploy(SkirmishSession battle) =>
        Assert.True(battle.State.ApplyCommand(new FinishDeployingCommand(battle.OwnSide)).Accepted);

    private static void AssertAsksWhichSide(CampaignSession s)
    {
        Assert.Null(s.ResultForm);
        Assert.Null(s.Fighting);
        Assert.Equal("EAST ATTACKED WEST", s.SideChoice!.Subtitle);
        Assert.Equal(new[] { "PLAY EAST (ATTACKER)", "PLAY WEST (DEFENDER)" }, s.SideChoice.Sides);
        Assert.Equal("BOTH PLAYERS: PICK THE SIDE TO PLAY", s.BottomLine);
    }

    [Fact]
    public void SCR_007_BIN_005_a_defender_who_chose_fight_gets_the_battle_and_not_the_result_form()
    {
        var s = Chosen();

        AssertAsksWhichSide(s);
        Assert.True(s.PlaySide(1));

        Assert.NotNull(s.Fighting);
        Assert.Null(s.ResultForm);
        Assert.Null(s.SideChoice);
    }

    [Fact]
    public void BIN_004_an_attacker_who_insists_on_fighting_gets_the_battle()
    {
        var s = Attacked();
        Assert.True(s.OfferAutoResolve());
        Reinforcements(s); // the defender's, named before the answer
        Assert.True(s.AnswerOffer(false));
        Reinforcements(s);

        AssertAsksWhichSide(s);
        Assert.True(s.PlaySide(0));
        Assert.NotNull(s.Fighting);
    }

    [Theory]
    [InlineData(0, "east")]
    [InlineData(1, "west")]
    public void BIN_029_the_players_pick_the_side_they_play_and_the_AI_commands_the_other(int pick, string faction)
    {
        var s = Chosen();

        Assert.True(s.PlaySide(pick));

        var battle = s.Fighting!;
        Assert.Equal(pick, battle.OwnSide);
        Assert.Equal(faction, battle.State.Sides[battle.OwnSide].FactionId);
        Assert.Equal(1 - pick, battle.Runner.AiSide);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DEP_001_a_campaign_battle_waits_for_the_players_to_deploy_and_then_runs(int pick)
    {
        var s = Chosen();
        s.PlaySide(pick);
        var battle = s.Fighting!;
        Assert.True(battle.State.Sides[1 - pick].HasDeployed);
        battle.Runner.Elapse(1_000_000);
        Assert.Equal(0, battle.State.Step);

        Deploy(battle);
        battle.Runner.Elapse(1_000_000);

        Assert.True(battle.State.Step > 0);
    }

    [Fact]
    public void BIN_029_no_side_is_played_until_every_choice_is_made()
    {
        var s = Attacked();

        Assert.Null(s.SideChoice);
        Assert.False(s.PlaySide(0));
        Assert.Null(s.Fighting);
        Assert.False(Chosen().PlaySide(2));
    }

    // A Brigade's side has one Officer until reinforcements are placed, so the core takes it without asking.
    [Fact]
    public void PCH_002_the_battle_opens_with_the_players_on_an_Officer_of_the_chosen_side()
    {
        var s = Chosen();
        s.PlaySide(1);
        var battle = s.Fighting!;

        Assert.Equal(0, battle.State.Step);
        Assert.True(Assert.Single(battle.State.Sides[1].Brigades).Officer.IsPlayerControlled);
        Assert.DoesNotContain(battle.State.Sides[0].Brigades, b => b.Officer.IsPlayerControlled);
        Assert.Empty(battle.Choices);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SCR_007_an_ended_battle_returns_to_the_campaign_with_the_result_applied(int pick)
    {
        var s = Chosen();
        s.PlaySide(pick);
        var battle = s.Fighting!;
        Deploy(battle);
        Assert.False(s.FinishBattle()); // not decided yet
        Assert.Single(s.State.Battles);

        battle.Charge();

        Assert.True(s.FinishBattle());
        Assert.Null(s.Fighting);
        Assert.Null(s.SideChoice);
        Assert.Null(s.Battle);
        Assert.Empty(s.State.Battles);
        Assert.IsType<BattleResultCommand>(s.State.Log.Entries.Last().Command);
    }

    [Fact]
    public void BMP_007_a_battle_at_an_ST_has_the_ST_just_off_the_battlefield()
    {
        var state = Situations.Build("contact");
        var s = Attacked(state);
        var defender = s.State.Brigades.First(b => b.Id == s.State.Battles[0].DefenderId);
        var station = s.State.Locations.First(l => l.Type == LocationType.Supply);
        defender.Position = station.Position; // moved there for the test
        Assert.True(s.Fight());
        Reinforcements(s);

        Assert.True(s.PlaySide(1));

        Assert.Equal("SUPPLY ST", s.Fighting!.Backdrop);
    }

    [Fact]
    public void BMP_007_a_battle_at_a_FOB_has_the_FOB_just_off_the_battlefield_and_not_in_it()
    {
        // The same battle with no FOB or ST on the defender's hex: no defence bonus.
        var plain = Attacked(Situations.Build("contact"));
        Assert.True(plain.Fight());
        Reinforcements(plain);
        Assert.True(plain.PlaySide(1));
        Assert.Equal(0, plain.Fighting!.State.Sides[1].Brigades[0].DefenderBonus.DefencePoints);

        var s = Attacked(Situations.Build("contact"));
        var defender = s.State.Brigades.First(b => b.Id == s.State.Battles[0].DefenderId);
        var fob = s.State.Locations.First(l => l.Type == LocationType.Supply);
        fob.Upgraded = true; // made a FOB for the test (MAP-012)
        defender.Position = fob.Position;
        Assert.True(s.Fight());
        Reinforcements(s);

        Assert.True(s.PlaySide(1));

        Assert.Equal("FOB", s.Fighting!.Backdrop);
        // The battle is still built from the FOB's hex, so the defence comes from the FOB (the plain battle above has none) (MAP-030, P-MAP-08)...
        Assert.True(s.Fighting.State.Sides[1].Brigades[0].DefenderBonus.DefencePoints > 0);
        // ...and the map is the same 100 by 100 as with no FOB (DEP-007).
        var ground = GroundRect.Between(s.Fighting.State.Map.Min, s.Fighting.State.Map.Max);
        Assert.Equal(100 * 100, ground.Width * ground.Depth, 1);
    }

    [Fact]
    public void BMP_007_a_battle_at_an_HQ_has_the_HQ_just_off_the_battlefield_and_not_in_it()
    {
        var s = Attacked(Situations.Build("contact"));
        var defender = s.State.Brigades.First(b => b.Id == s.State.Battles[0].DefenderId);
        var hq = s.State.Locations.First(l => l.Type == LocationType.Hq);
        defender.Position = hq.Position; // moved there for the test
        Assert.True(s.Fight());
        Reinforcements(s);

        Assert.True(s.PlaySide(1));

        Assert.Equal("HQ", s.Fighting!.Backdrop);
    }

    [Fact]
    public void BMP_006_a_battle_at_an_HQ_still_has_its_fortifications_on_the_map()
    {
        var plain = Attacked(Situations.Build("contact"));
        var other = Attacked(Situations.Build("contact"));
        var defender = other.State.Brigades.First(b => b.Id == other.State.Battles[0].DefenderId);
        defender.Position = other.State.Locations.First(l => l.Type == LocationType.Hq).Position; // moved there for the test
        Assert.True(plain.Fight());
        Assert.True(other.Fight());
        Reinforcements(plain);
        Reinforcements(other);
        Assert.True(plain.PlaySide(1));
        Assert.True(other.PlaySide(1));

        // Wire, trenches and bunkers add cover and trench areas that a battle on plain ground lacks.
        Assert.True(other.Fighting!.State.Map.Cover.Count > plain.Fighting!.State.Map.Cover.Count);
        Assert.Null(plain.Fighting.Backdrop);
    }

    [Fact]
    public void BMP_007_a_battle_away_from_any_ST_has_no_backdrop()
    {
        var s = Chosen();
        s.PlaySide(1);

        Assert.Null(s.Fighting!.Backdrop);
    }

    [Theory]
    [InlineData(BattleEdge.West, BattleEdge.East)]
    [InlineData(BattleEdge.South, BattleEdge.North)]
    public void BMP_007_the_backdrop_is_off_the_map_clear_of_both_edges_and_in_the_whole_map_views(BattleEdge a, BattleEdge b)
    {
        // The map is 100 by 100 whichever way the attack comes (DEP-007).
        var sideways = a == BattleEdge.West;
        var max = new FixedVector2(Fixed.FromInt(50), Fixed.FromInt(50));
        var map = new BattleMap(new FixedVector2(-max.X, -max.Y), max, a, b);
        var ground = GroundRect.Between(map.Min, map.Max);

        var at = BattleView.Backdrop(map);

        // North of an east to west battle, east of a north to south one.
        Assert.True(sideways ? at.Y - at.Depth / 2 > ground.Depth / 2 : at.X - at.Width / 2 > ground.Width / 2);
        Assert.True(BattleView.CameraHalfHeight(map, 16f / 9, true) >= BattleView.CameraHalfHeight(map, 16f / 9));
        var reach = sideways ? (at.Y + at.Depth / 2) * 0.866f : (at.X + at.Width / 2) / (16f / 9);
        Assert.True(BattleView.CameraHalfHeight(map, 16f / 9, true) > reach);
    }
}
