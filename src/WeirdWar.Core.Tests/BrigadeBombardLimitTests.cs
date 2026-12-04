using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>AR1-381: one Brigade shot a turn, which ends its movement, and none after a battle (BOM-011, BOM-023, BOM-033).
/// AR1-382: Continuous Shelling gives another shot (BOM-022, BOM-023, BOM-024, BOM-031).</summary>
public class BrigadeBombardLimitTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"field-gun\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);

    private static GameState Ready(int enemy = 5)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        Of(g, "east").Position = At(enemy);
        Of(g, "west").SP = 20;
        return g;
    }

    private static CommandResult Fire(GameState g)
    {
        var target = Of(g, "east").Position;
        g.AddReconReveal("west", target);
        return g.ApplyCommand(new BombardCommand("west", null, target, Of(g, "west").Id));
    }

    private static CommandResult Move(GameState g, HexCoord to) =>
        g.ApplyCommand(new MoveBrigadeCommand("west", Of(g, "west").Id, new[] { to }));

    private static void Rejected(GameState g, Func<CommandResult> order, string rule)
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = order();
        Assert.False(r.Accepted);
        Assert.Contains(rule, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    /// <summary>Ends turns until the west is active again.</summary>
    private static void NextWestTurn(GameState g)
    {
        do
        {
            var r = g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            Assert.True(r.Accepted, r.Reason);
        } while (g.ActiveFaction != "west");
    }

    [Fact]
    public void BOM_011_a_Brigade_that_moved_may_bombard_from_its_new_hex()
    {
        var g = Ready(6); // out of range (5) until it moves
        Assert.True(Move(g, At(1)).Accepted);
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Theory]
    [InlineData(20)] // normal move
    [InlineData(0)]  // 0 SP limp: the shot takes the last SP
    public void BOM_011_after_bombarding_a_move_or_limp_is_rejected(int spLeft)
    {
        var g = Ready();
        Of(g, "west").SP = spLeft + 2;
        Assert.True(Fire(g).Accepted);
        Assert.Equal(spLeft, Of(g, "west").SP);
        Rejected(g, () => Move(g, At(1)), "BOM-011");
    }

    [Fact]
    public void BOM_011_after_bombarding_an_attack_order_is_rejected()
    {
        var g = Ready(1);
        Assert.True(Fire(g).Accepted);
        g.AddReconReveal("west", At(1));
        Rejected(g, () => Move(g, At(1)), "BOM-011");
    }

    [Fact]
    public void BOM_011_after_bombarding_a_Forced_march_is_rejected_and_nothing_is_spent()
    {
        var g = Ready();
        var west = g.Factions.Single(f => f.Id == "west");
        west.Cp = 10;
        west._hand.Clear();
        west._hand.Add("forcedMarch");
        Assert.True(Fire(g).Accepted);
        Rejected(g, () => g.ApplyCommand(new PlayCardCommand("west", "forcedMarch", Of(g, "west").Id + " 1,1")), "BOM-011");
        Assert.Equal(10, west.Cp);
        Assert.Contains("forcedMarch", west.Hand);
    }

    [Fact]
    public void BOM_011_after_bombarding_a_Forced_march_continuation_is_rejected()
    {
        var g = Ready();
        var b = Of(g, "west");
        ForcedMarchCard.KeepUnspent(g, b, 2);
        Assert.True(Fire(g).Accepted);
        Rejected(g, () => g.ApplyCommand(new ForcedMarchContinueCommand("west", b.Id, new[] { At(1) })), "BOM-011");
    }

    [Fact]
    public void BOM_011_on_its_owners_next_turn_it_may_move_again()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        NextWestTurn(g);
        var r = Move(g, At(1));
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void BOM_023_a_second_shot_in_the_turn_is_rejected_with_nothing_spent()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        g.AddReconReveal("west", At(5));
        var sp = Of(g, "west").SP;
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, At(5), Of(g, "west").Id)), "BOM-023");
        Assert.Equal(sp, Of(g, "west").SP);
    }

    [Fact]
    public void BOM_023_on_its_owners_next_turn_it_may_bombard_again()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        NextWestTurn(g);
        Of(g, "west").SP = 20;
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void BOM_033_a_Brigade_that_fought_this_turn_cannot_bombard_until_the_next()
    {
        var g = Ready();
        Of(g, "west").FoughtTurn = g.TurnNumber;
        g.AddReconReveal("west", At(5));
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, At(5), Of(g, "west").Id)), "BOM-033");
        NextWestTurn(g);
        Of(g, "west").SP = 20;
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void BOM_033_a_reinforcement_in_a_real_battle_cannot_bombard_afterwards()
    {
        var g = Ready(4);
        var guns = Guns(g);
        guns.Position = At(5); // next to the attacked hex, so it can reinforce (BIN-010, BIN-018)
        var attacker = new Brigade(9, "west", 20, At(3),
            new List<Section> { new Section("riflemen", 10), new Section("riflemen", 10), new Section("riflemen", 10) });
        ((List<Brigade>)g.Brigades).Add(attacker);
        var east = Of(g, "east").Id;
        Accepted(g.ApplyCommand(new MoveBrigadeCommand("west", attacker.Id, new[] { At(4) })));
        Accepted(g.ApplyCommand(new ChooseBattleCommand("east", attacker.Id, DefenderChoice.Fight)));
        Accepted(g.ApplyCommand(new ReinforceCommand("east", attacker.Id, null)));
        Accepted(g.ApplyCommand(new ReinforceCommand("west", attacker.Id, guns.Id)));
        Accepted(g.ApplyCommand(new BattleResultCommand("west", attacker.Id, BattleOutcome.Draw, Array.Empty<SectionLoss>())));
        Assert.Equal(At(4), g.Brigades.Single(b => b.Id == east).Position);
        g.AddReconReveal("west", At(4));
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, At(4), guns.Id)), "BOM-033");
    }

    private const string Card = "continuousShelling";
    private static Brigade Guns(GameState g) => g.Brigades.First(b => b.Faction == "west");
    private static FactionState West(GameState g) => g.Factions.Single(f => f.Id == "west");
    private static void Accepted(CommandResult r) => Assert.True(r.Accepted, r.Reason);

    private static CommandResult Play(GameState g) => g.ApplyCommand(new PlayCardCommand("west", Card, Guns(g).Id.ToString()));

    /// <summary>The west holds three Continuous Shellings and 10 CP.</summary>
    private static GameState WithCards()
    {
        var g = Ready();
        West(g).Cp = 10;
        West(g)._hand.Clear();
        West(g)._hand.AddRange(new[] { Card, Card, Card });
        return g;
    }

    /// <summary>Fires again, after putting back the health the last shot took.</summary>
    private static CommandResult FireAgain(GameState g)
    {
        foreach (var s in Of(g, "east").Sections) s.Health = 10;
        return Fire(g);
    }

    /// <summary>A further shot is rejected; the setup is done first, so only the command is checked for changes.</summary>
    private static void FireRejected(GameState g, string rule)
    {
        foreach (var s in Of(g, "east").Sections) s.Health = 10;
        var target = Of(g, "east").Position;
        g.AddReconReveal("west", target);
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, target, Guns(g).Id)), rule);
    }

    // The target does not matter to this query.
    private static string? Refusal(GameState g) => new BombardCommand("west", null, default, Guns(g).Id).ShooterRefusal(g);

    [Fact]
    public void BOM_023_BOM_024_BOM_033_a_shooter_that_cannot_fire_says_why_whatever_the_target()
    {
        var g = Ready();
        Assert.Null(Refusal(g));

        Of(g, "west").SP = 1;
        Assert.Contains("BOM-024", Refusal(g));

        Of(g, "west").SP = 20;
        Of(g, "west").FoughtTurn = g.TurnNumber;
        Assert.Contains("BOM-033", Refusal(g));

        Of(g, "west").FoughtTurn = 0;
        Assert.True(Fire(g).Accepted);
        var before = g.ComputeHash();
        Assert.Contains("BOM-023", Refusal(g));
        Assert.Equal(before, g.ComputeHash());
    }

    private static void CardRejected(GameState g, string reason)
    {
        var cp = West(g).Cp;
        var hand = West(g).Hand.Count;
        Rejected(g, () => Play(g), reason);
        Assert.Equal(cp, West(g).Cp);
        Assert.Equal(hand, West(g).Hand.Count);
    }

    [Fact]
    public void BOM_022_BOM_023_BOM_024_each_Continuous_Shelling_gives_another_shot_for_2_SP()
    {
        var g = WithCards();
        Accepted(Fire(g));
        for (var shot = 2; shot <= 4; shot++) // DEC-153: no limit of two
        {
            Accepted(Play(g));
            var sp = Guns(g).SP;
            Accepted(FireAgain(g));
            Assert.Equal(sp - 2, Guns(g).SP);
            FireRejected(g, "BOM-023");
        }
        Assert.Equal(7, West(g).Cp);
    }

    [Fact]
    public void BOM_024_the_second_shot_is_rejected_if_the_Brigade_cannot_pay()
    {
        var g = WithCards();
        Guns(g).SP = 3;
        Accepted(Fire(g));
        Accepted(Play(g));
        FireRejected(g, "BOM-024");
    }

    [Fact]
    public void BOM_011_a_reloaded_Brigade_still_cannot_move()
    {
        var g = WithCards();
        Accepted(Fire(g));
        Accepted(Play(g));
        Rejected(g, () => Move(g, At(1)), "BOM-011");
        Accepted(FireAgain(g));
        Rejected(g, () => Move(g, At(1)), "BOM-011");
    }

    [Fact]
    public void BOM_031_a_Brigade_that_has_not_fired_rejects_the_Card_with_a_reason()
    {
        var g = WithCards();
        CardRejected(g, "has not bombarded this turn");
    }

    [Fact]
    public void BOM_031_last_turns_shot_does_not_count()
    {
        var g = WithCards();
        Accepted(Fire(g));
        NextWestTurn(g);
        Rejected(g, () => Play(g), "BOM-031");
    }

    [Fact]
    public void BOM_031_a_Brigade_already_reloaded_rejects_a_second_Card()
    {
        var g = WithCards();
        Accepted(Fire(g));
        Accepted(Play(g));
        CardRejected(g, "BOM-031");
    }

    [Fact]
    public void BOM_033_a_Brigade_that_fired_and_then_fought_rejects_the_Card()
    {
        var g = WithCards();
        Accepted(Fire(g));
        Guns(g).FoughtTurn = g.TurnNumber;
        CardRejected(g, "BOM-033");
    }

    [Fact]
    public void BOM_022_a_Brigade_with_no_Artillery_Section_rejects_the_Card()
    {
        var g = WithCards();
        Accepted(Fire(g));
        var guns = Guns(g);
        for (var i = guns.Sections.Count - 1; i >= 0; i--)
            if (guns.Sections[i].TypeId == "field-gun") g.RemoveSectionFromBrigade(guns, i, wipedOut: true);
        CardRejected(g, "BOM-022");
    }

    [Fact]
    public void FOW_021_an_enemy_Brigade_gets_the_same_reason_as_an_unknown_one()
    {
        var g = WithCards();
        var hash = g.ComputeHash();
        var enemy = g.ApplyCommand(new PlayCardCommand("west", Card, Of(g, "east").Id.ToString()));
        var unknown = g.ApplyCommand(new PlayCardCommand("west", Card, "99"));
        Assert.False(enemy.Accepted);
        Assert.False(unknown.Accepted);
        Assert.Equal(unknown.Reason, enemy.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void TEC_008_the_reload_is_part_of_the_hashed_state()
    {
        var g = WithCards();
        Accepted(Fire(g));
        Assert.DoesNotContain(" reloaded=", g.CanonicalText());
        Accepted(Play(g));
        Assert.Contains(" reloaded=" + g.TurnNumber, g.CanonicalText());
        Accepted(FireAgain(g));
        Assert.DoesNotContain(" reloaded=", g.CanonicalText());
    }

    [Fact]
    public void TEC_008_the_bombarded_turn_is_part_of_the_hashed_state()
    {
        var g = Ready();
        Assert.DoesNotContain(" bombarded=", g.CanonicalText());
        Assert.True(Fire(g).Accepted);
        Assert.Contains(" bombarded=" + g.TurnNumber, g.CanonicalText());
    }
}
