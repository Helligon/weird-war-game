using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>Attacking and each side's battle choices on the screen (SCR-007, SCR-008). East attacks in the "contact" position.</summary>
public class BattleTests
{
    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static FactionView ViewOf(CampaignSession s, string faction) => s.State.FogOfWar!.ViewFor(s.State, faction);

    private static CampaignSession Contact() => new CampaignSession(Situations.Build("contact"));

    private static CampaignSession Attacked()
    {
        var s = Contact();
        var own = ViewOf(s, "east").OwnBrigades.First(b => Reach.Of(s.State, "east", b.Id).Attacks.Count > 0);
        Click(s, own.Position.ToOffset());
        Click(s, s.TargetHexes[0]);
        Assert.Single(s.State.Battles);
        return s;
    }

    private static void AssertSeesOnly(CampaignSession s, string faction)
    {
        var view = ViewOf(s, faction);
        Assert.Equal(faction, s.Viewer);
        Assert.Equal(view.Hand.Select(c => c.Id), s.Hand.Select(c => c.Id));
        Assert.Equal(LogText.Lines(view, 284, HandLayout.LogTextSize), s.Log(284));
        var expected = MapModel.For(s.State, false, faction);
        Assert.Equal(expected.Brigades.Select(b => (b.Column, b.Row, b.Name)), s.Map().Brigades.Select(b => (b.Column, b.Row, b.Name)));
        Assert.Equal(expected.Hexes.Select(h => h.Fogged), s.Map().Hexes.Select(h => h.Fogged));
        Assert.Equal(expected.Flags.Select(f => (f.Id, f.Owner)), s.Map().Flags.Select(f => (f.Id, f.Owner)));
        Assert.Null(s.Panel);
        Assert.Null(s.Base);
    }

    [Fact]
    public void SCR_007_ordering_an_attack_on_a_seen_enemy_starts_a_battle()
    {
        var s = Attacked();

        Assert.IsType<MoveBrigadeCommand>(s.State.Log.Entries.Last().Command);
        Assert.NotNull(s.Battle);
        Assert.Empty(s.MoveHexes);
    }

    [Fact]
    public void SCR_007_the_defender_is_asked_to_fight_or_retreat_and_no_auto_resolve_is_offered()
    {
        var s = Attacked();
        var panel = s.Battle!;

        Assert.Equal("FIGHT", panel.FightText);
        Assert.Equal("RETREAT", panel.RetreatText);
        Assert.Empty(panel.Reinforcements);
        Assert.Contains("RETREAT COSTS " + s.State.BattleRules!.RetreatSpCost + " SP AND " + s.State.BattleRules.MoraleChange + " MORALE", panel.Lines);
        Assert.DoesNotContain("AUTO", string.Join(" ", panel.Lines) + s.BottomLine);
    }

    [Fact]
    public void SCR_007_SCR_008_fight_then_each_side_names_a_reinforcement_or_none_in_the_cores_order()
    {
        var s = Attacked();
        Assert.True(s.Fight());

        Assert.Equal(BattleStep.DefenderReinforcement, BattleChoices.Next(s.State)!.Step);
        Assert.Equal("west", s.Viewer);
        Assert.Equal("NO REINFORCEMENT", s.Battle!.Reinforcements.Last());
        Assert.Null(s.Battle.FightText);
        Assert.True(s.Reinforce(s.Battle.Reinforcements.Count - 1));

        Assert.Equal(BattleStep.AttackerReinforcement, BattleChoices.Next(s.State)!.Step);
        AssertSeesOnly(s, "east");
        Assert.Equal("BACK TO EAST: EAST'S TURN", s.Banner);
        Assert.True(s.Reinforce(s.Battle!.Reinforcements.Count - 1));

        Assert.Equal(BattleStep.AwaitingResult, BattleChoices.Next(s.State)!.Step);
        Assert.True(s.Battle!.Restart);
        Assert.Equal("THE RESULT CANNOT BE ENTERED YET: PRESS RESTART", s.BottomLine);
        Assert.Equal("east", s.Viewer);
        Assert.Null(s.Restart().Battle);
    }

    [Fact]
    public void SCR_008_the_view_switches_to_the_side_that_must_choose_and_shows_only_what_it_may_see()
    {
        var s = Contact();
        Assert.Null(s.Banner);

        s = Attacked();

        Assert.Equal("SWITCHED TO WEST: WEST MUST CHOOSE", s.Banner);
        AssertSeesOnly(s, "west");
        Assert.Null(s.FormButton);
        Assert.False(s.MustDiscard);
        Assert.False(s.CanResupply);
        var hash = s.State.ComputeHash();
        s.ClickCard(s.Hand[0].Id);
        foreach (var b in ViewOf(s, "west").OwnBrigades) Click(s, b.Position.ToOffset());
        Assert.Equal(hash, s.State.ComputeHash());
        Assert.Null(s.Panel);
    }

    [Fact]
    public void SCR_007_SCR_008_the_defender_retreats_to_a_hex_the_core_offers_and_the_view_comes_back()
    {
        var s = Attacked();
        var valid = BattleChoices.Next(s.State)!.Retreats.Select(r => r.Hex.ToOffset()).ToList();

        s.PickRetreat();
        Assert.Equal(valid, s.TargetHexes);
        Assert.Equal("CANCEL", s.Battle!.RetreatText);
        s.CancelTargeting();
        Assert.Empty(s.TargetHexes);
        s.PickRetreat();
        Click(s, valid[0]);

        Assert.Empty(s.State.Battles);
        Assert.Null(s.Battle);
        Assert.Equal("BACK TO EAST: EAST'S TURN", s.Banner);
        AssertSeesOnly(s, "east");
        Assert.Contains(s.Log(1000), l => l.StartsWith("THE ENEMY RETREATED FROM "));

        Click(s, (0, 0));
        Assert.Null(s.Banner);
    }

    [Fact]
    public void SCR_007_a_forced_march_into_a_seen_enemy_starts_a_battle()
    {
        var state = Situations.Build("contact");
        var east = state.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.Add("forcedMarch");
        east.Cp = 10;
        // An enemy beside east's gun Brigade, so within a march of it.
        var guns = state.Brigades.Single(b => b.Id == 2);
        state.Brigades.Single(b => b.Id == 5).Position = guns.Position.Neighbours()
            .First(h => state.TerrainCostFactor(h) != null && state.Brigades.All(b => b.Position != h));
        var s = new CampaignSession(state);
        var attack = CardTargets.Of(state, "east", "forcedMarch").Targets.First(t => t.IsAttack && t.BrigadeId == guns.Id);

        s.ClickCard("forcedMarch");
        Click(s, guns.Position.ToOffset());
        Click(s, attack.Hex!.Value.ToOffset());

        Assert.Single(state.Battles);
        Assert.NotNull(s.Battle);
        Assert.NotEqual("east", s.Viewer);
        Assert.Null(s.Panel);
    }
}
