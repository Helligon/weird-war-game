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
        Assert.False(s.Battle!.Restart);
        Assert.NotNull(s.ResultForm);
        Assert.Equal("BOTH PLAYERS: SET THE LOSSES AND PICK WHO WON", s.BottomLine);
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

    // The "contact" attack with a second west Brigade beside the attacked hex, which then reinforces.
    private static (CampaignSession Session, (int Column, int Row) Joined) Reinforced()
    {
        var s = Attacked();
        var battle = ViewOf(s, "west").Battles[0];
        var friend = s.State.Brigades.First(b => b.Faction == "west" && b.Position != battle.DefenderPosition);
        friend.Position = battle.DefenderPosition.Neighbours()
            .First(h => s.State.TerrainCostFactor(h) != null && s.State.Brigades.All(b => b.Position != h));
        Assert.True(s.Fight());
        Assert.Equal(2, s.Battle!.Reinforcements.Count);
        Assert.True(s.Reinforce(0));
        return (s, friend.Position.ToOffset());
    }

    [Fact]
    public void FOW_016_before_the_defender_chooses_only_the_attackers_hex_is_marked_besides_the_attacked_one()
    {
        var s = Attacked();
        var battle = ViewOf(s, "west").Battles[0];

        Assert.Equal(new[] { battle.AttackerPosition.ToOffset() }, s.BattleHexes);
        Assert.Equal(battle.DefenderPosition.ToOffset(), s.SelectedHex);
        Assert.DoesNotContain(s.Battle!.Lines, l => l.Contains("CHOSE") || l.Contains("JOINED"));
    }

    [Fact]
    public void FOW_016_the_attacker_is_told_the_defender_chose_to_fight_and_that_a_Brigade_joined_at_a_marked_hex()
    {
        var (s, joined) = Reinforced();

        Assert.Equal("east", s.Viewer);
        Assert.Contains("WEST CHOSE TO FIGHT", s.Battle!.Lines);
        Assert.Contains("AN ENEMY BRIGADE JOINED", s.Battle.Lines);
        Assert.Contains(joined, s.BattleHexes);
        var (x, y) = HexLayout.Centre(joined.Column, joined.Row);
        var painted = MapPainter.Paint(s.Map(), s.SelectedHex, null, null, s.BattleHexes);
        Assert.Equal(MapPainter.TargetRed, painted.At(x - 17 * MapPainter.Block, y - 20 * MapPainter.Block));

        // Still said once every choice is made.
        Assert.True(s.Reinforce(s.Battle.Reinforcements.Count - 1));
        Assert.Contains("WEST CHOSE TO FIGHT", s.Battle!.Lines);
        Assert.Contains("AN ENEMY BRIGADE JOINED", s.Battle.Lines);
        Assert.Contains(joined, s.BattleHexes);
    }

    [Fact]
    public void FOW_016_with_no_enemy_reinforcement_none_is_said_to_have_joined()
    {
        var s = Attacked();
        s.Fight();
        s.Reinforce(s.Battle!.Reinforcements.Count - 1);

        Assert.Contains("WEST CHOSE TO FIGHT", s.Battle!.Lines);
        Assert.DoesNotContain("AN ENEMY BRIGADE JOINED", s.Battle.Lines);
        Assert.Single(s.BattleHexes);
    }

    [Fact]
    public void SCR_007_an_offer_made_outside_the_screen_shows_no_dead_button()
    {
        var s = Attacked();
        var id = s.State.Battles[0].AttackerId;
        Assert.True(s.Send(new ChooseBattleCommand("west", id, DefenderChoice.OfferAutoResolve)));
        Assert.True(s.Reinforce(s.Battle!.Reinforcements.Count - 1));
        Assert.Equal(BattleStep.AnswerOffer, BattleChoices.Next(s.State)!.Step);

        var panel = s.Battle!;
        Assert.Empty(panel.Reinforcements);
        Assert.Null(panel.FightText);
        Assert.Null(panel.RetreatText);
        Assert.True(panel.Restart);
        Assert.DoesNotContain("AUTO", string.Join(" ", panel.Lines) + s.BottomLine);
    }

    [Fact]
    public void BIN_005_SCR_007_a_defender_that_cannot_retreat_is_told_why_and_offered_only_fight()
    {
        var s = Attacked();
        var battle = ViewOf(s, "west").Battles[0];
        s.State.Brigades.Single(b => b.Position == battle.DefenderPosition).SP = 0;

        var panel = s.Battle!;
        Assert.Contains("NO RETREAT:", panel.Lines);
        Assert.Contains(panel.Lines, l => l.StartsWith("A RETREAT COSTS", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("FIGHT", panel.FightText);
        Assert.Null(panel.RetreatText);
        Assert.Equal("YOU ARE ATTACKED: PRESS FIGHT", s.BottomLine);
        s.PickRetreat();
        Assert.Empty(s.TargetHexes);
    }

    [Fact]
    public void SCR_014_SCR_008_the_reveal_key_stays_as_set_across_a_switch_and_back()
    {
        var s = Contact();
        s.ToggleReveal();
        var own = ViewOf(s, "east").OwnBrigades.First(b => Reach.Of(s.State, "east", b.Id).Attacks.Count > 0);
        Click(s, own.Position.ToOffset());
        Click(s, s.TargetHexes[0]);

        Assert.Equal("west", s.Viewer);
        Assert.True(s.Reveal);
        Assert.All(s.Map().Hexes, h => Assert.False(h.Fogged));
        s.ToggleReveal();
        AssertSeesOnly(s, "west");

        s.PickRetreat();
        Click(s, s.TargetHexes[0]);

        Assert.Equal("east", s.Viewer);
        Assert.False(s.Reveal);
        AssertSeesOnly(s, "east");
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

    private static CampaignSession Fought()
    {
        var (s, _) = Reinforced();
        Assert.True(s.Reinforce(s.Battle!.Reinforcements.Count - 1));
        return s;
    }

    [Fact]
    public void SCR_007_the_result_form_lists_every_Section_of_every_Brigade_on_both_sides()
    {
        var s = Attacked();
        Assert.Null(s.ResultForm);
        s = Fought();
        var battle = s.State.Battles[0];

        var form = s.ResultForm!;

        Assert.Equal("EAST ATTACKED WEST", form.Subtitle);
        Assert.Equal(new[] { "EAST WINS", "WEST WINS", "DRAW" }, form.Outcomes);
        Assert.Equal(new[] { "EAST ATTACKER", "WEST DEFENDER", "WEST JOINED" }, form.Columns.Select(c => c.Heading));
        Assert.Equal(new[] { 0, 2, 3 }, form.Columns.Select(c => c.Slot));
        Assert.Equal(new[] { battle.AttackerId, battle.DefenderId, battle.DefenderReinforcementId!.Value }, form.Columns.Select(c => c.BrigadeId));
        foreach (var column in form.Columns)
        {
            var brigade = s.State.Brigades.Single(b => b.Id == column.BrigadeId);
            Assert.Equal(brigade.Sections.Select(x => x.Health), column.Sections.Select(x => x.Health));
            Assert.Equal(brigade.Sections.Select(x => x.TypeId.Replace('-', ' ').ToUpperInvariant()), column.Sections.Select(x => x.Name));
        }
    }

    [Fact]
    public void SCR_007_a_confirmed_form_sends_the_result_command_and_clears_the_battle()
    {
        var s = Fought();
        var column = s.ResultForm!.Columns[1];
        var (id, health) = (column.BrigadeId, column.Sections[0].Health);
        var commands = s.State.Log.Count;
        Assert.False(s.ResultForm.Ready);
        Assert.False(s.ConfirmResult());
        Assert.Equal(commands, s.State.Log.Count);

        s.ChangeLoss(id, 0, 3);
        s.ChangeLoss(id, 0, -1);
        s.ChangeLoss(id, 1, -1);
        s.PickOutcome((int)BattleOutcome.DefenderWins);
        Assert.Equal(2, s.ResultForm!.Columns[1].Sections[0].Loss);
        Assert.Equal(0, s.ResultForm.Columns[1].Sections[1].Loss);
        Assert.Equal("BOTH PLAYERS: CHECK THE LOSSES AND PRESS CONFIRM", s.BottomLine);
        Assert.True(s.ConfirmResult());

        var sent = Assert.IsType<BattleResultCommand>(s.State.Log.Entries.Last().Command);
        Assert.Equal(BattleOutcome.DefenderWins, sent.Outcome);
        Assert.Equal(new[] { new SectionLoss(id, 0, 2) }, sent.Losses);
        Assert.Equal(health - 2, s.State.Brigades.Single(b => b.Id == id).Sections[0].Health);
        Assert.Empty(s.State.Battles);
        Assert.Null(s.ResultForm);
        Assert.Null(s.Battle);
    }

    [Fact]
    public void SCR_007_a_loss_stops_at_the_Sections_health()
    {
        var s = Fought();
        var column = s.ResultForm!.Columns[0];

        s.ChangeLoss(column.BrigadeId, 0, 1000);

        Assert.Equal(column.Sections[0].Health, s.ResultForm!.Columns[0].Sections[0].Loss);
    }

    [Fact]
    public void SCR_007_SCR_012_a_refused_result_keeps_the_form_and_the_bottom_bar_says_why()
    {
        var s = Fought();
        var attacker = s.State.Battles[0].AttackerId;
        s.PickOutcome((int)BattleOutcome.Draw);

        Assert.False(s.Send(new BattleResultCommand("east", attacker, BattleOutcome.Draw, new[] { new SectionLoss(attacker, 99, 1) })));

        Assert.Equal((int)BattleOutcome.Draw, s.ResultForm!.Outcome);
        Assert.EndsWith("has no Section 99", s.BottomLine);
        Assert.Single(s.State.Battles);
    }

    [Fact]
    public void SCR_008_once_the_form_is_done_the_view_is_that_of_the_side_whose_turn_it_is()
    {
        var s = Fought();
        s.PickOutcome((int)BattleOutcome.Draw);

        Assert.True(s.ConfirmResult());

        AssertSeesOnly(s, "east");
        Assert.Equal(s.State.ActiveFaction, s.Viewer);
        Assert.Null(s.Banner);
    }

    [Fact]
    public void SCR_007_a_click_on_the_result_form_is_not_a_click_on_the_map_under_it()
    {
        var s = Fought();

        s.PointerDown(300, 160);

        Assert.False(s.PointerUp(300, 160));
    }
}
