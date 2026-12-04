using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The pending choice, retreat hexes and reinforcement candidates (SCR-001, SCR-007), and the retreat in the log (SCR-013).</summary>
public class BattleChoiceQueryTests
{
    // The demo game with a west Brigade beside an east one, which attacks it.
    private static GameState Battle(Action<GameState, Brigade>? arrange = null)
    {
        var game = DemoGame.Start();
        var attacker = game.Brigades.First(b => b.Faction == "east");
        var defender = game.Brigades.First(b => b.Faction == "west");
        defender.Position = attacker.Position.Neighbours()
            .First(h => game.TerrainCostFactor(h) != null && game.Brigades.All(b => b.Position != h));
        var move = new MoveBrigadeCommand("east", attacker.Id, new[] { defender.Position });
        var result = game.ApplyCommand(move);
        Assert.True(result.Accepted, result.Reason);
        arrange?.Invoke(game, defender);
        return game;
    }

    private static void Apply(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    [Fact]
    public void SCR_007_there_is_no_choice_without_a_battle()
        => Assert.Null(BattleChoices.Next(DemoGame.Start()));

    [Fact]
    public void BIN_005_TRN_017_the_defender_is_offered_fight_and_exactly_the_hexes_a_retreat_is_accepted_on()
    {
        var game = Battle();
        var hash = game.ComputeHash();

        var choice = BattleChoices.Next(game)!;

        Assert.Equal(BattleStep.DefenderChoice, choice.Step);
        Assert.Equal("west", choice.Faction);
        Assert.NotNull(choice.Fight);
        var defender = game.Brigades.First(b => b.Faction == "west");
        var id = game.Battles[0].AttackerId;
        Assert.Equal(defender.Position.Neighbours().Where(h => new RetreatCommand("west", id, h).Validate(game) == null),
            choice.Retreats.Select(r => r.Hex));
        Assert.NotEmpty(choice.Retreats);
        Assert.Null(choice.RetreatRefusal);
        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void BIN_004_BIN_005_the_offer_the_answers_and_the_resolve_command_come_from_the_query()
    {
        foreach (var accept in new[] { true, false })
        {
            var game = Battle();
            Assert.True(game.ApplyCommand(BattleChoices.Next(game)!.OfferAutoResolve!).Accepted);
            Assert.True(game.ApplyCommand(BattleChoices.Next(game)!.Decline!).Accepted);
            var answer = BattleChoices.Next(game)!;
            Assert.True(game.ApplyCommand(accept ? answer.Accept! : answer.Insist!).Accepted);
            Assert.True(game.ApplyCommand(BattleChoices.Next(game)!.Decline!).Accepted);

            var last = BattleChoices.Next(game)!;
            Assert.Equal(accept ? BattleStep.AwaitingAutoResolve : BattleStep.AwaitingResult, last.Step);
            if (accept) Assert.True(game.ApplyCommand(last.Resolve!).Accepted);
            else Assert.Null(last.Resolve);
        }
    }

    [Fact]
    public void BIN_005_a_defender_without_the_SP_is_told_why_it_cannot_retreat()
    {
        var game = Battle((_, defender) => defender.SP = 0);

        var choice = BattleChoices.Next(game)!;

        Assert.Empty(choice.Retreats);
        Assert.Contains("retreat costs", choice.RetreatRefusal);
    }

    [Fact]
    public void BIN_009_BIN_010_each_side_in_turn_is_offered_its_own_adjacent_Brigades_or_none()
    {
        var game = Battle();
        Apply(game, BattleChoices.Next(game)!.Fight!);

        foreach (var (step, faction) in new[] { (BattleStep.DefenderReinforcement, "west"), (BattleStep.AttackerReinforcement, "east") })
        {
            var choice = BattleChoices.Next(game)!;
            Assert.Equal(step, choice.Step);
            Assert.Equal(faction, choice.Faction);
            var id = game.Battles[0].AttackerId;
            Assert.Equal(game.Brigades.Where(b => b.Faction == faction && new ReinforceCommand(faction, id, b.Id).Validate(game) == null).Select(b => b.Id),
                choice.Reinforcements.Select(r => r.BrigadeId));
            Apply(game, choice.Decline!);
        }

        var last = BattleChoices.Next(game)!;
        Assert.Equal(BattleStep.AwaitingResult, last.Step);
        Assert.Null(last.Faction);
    }

    [Fact]
    public void SCR_013_BIN_016_a_retreat_is_in_both_sides_logs()
    {
        var game = Battle();
        var attackerId = game.Battles[0].AttackerId;

        Apply(game, BattleChoices.Next(game)!.Retreats[0].Command);

        var east = game.FogOfWar!.ViewFor(game, "east").Events.Last().Results;
        var west = game.FogOfWar.ViewFor(game, "west").Events.Last().Results;
        Assert.Equal(attackerId, Assert.Single(east, r => r.Kind == EventResultKind.EnemyRetreated).Brigade!.Id);
        Assert.DoesNotContain(east, r => r.Kind == EventResultKind.Retreated);
        Assert.Single(west, r => r.Kind == EventResultKind.Retreated);
        Assert.DoesNotContain(west, r => r.Kind == EventResultKind.EnemyRetreated);
    }
}
