using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The queries the screen uses for the Cards that make a Brigade (SCR-006, SCR-001).</summary>
public class CardFollowUpQueryTests
{
    private static GameState Game(int reserve, string card)
    {
        var g = DemoGame.Start();
        var east = g.Factions.Single(f => f.Id == "east");
        east._hand.Clear();
        east._hand.Add(card);
        east.Cp = 10;
        east.Reserve = reserve;
        return g;
    }

    [Fact]
    public void SCR_006_Big_Guns_next_Sections_leave_enough_reserve_for_the_rest()
    {
        var g = Game(36, "bigGuns");
        // Field gun (20) with two medics (16) is 36; a second 20 would not fit.
        var next = CardTargets.BigGunsNext(g, "east", 3, new[] { "field-gun" });
        Assert.Contains("medic", next);
        Assert.DoesNotContain("riflemen", next);
        Assert.DoesNotContain("field-gun", next);
        Assert.Empty(CardTargets.BigGunsNext(g, "east", 3, new[] { "medic", "medic", "medic" }));
        Assert.Empty(CardTargets.BigGunsNext(g, "east", 5, new string[0]));
    }

    [Fact]
    public void SCR_012_Big_Guns_refusal_gives_the_commands_reason()
        => Assert.StartsWith("The Sections cost", CardTargets.Refusal(Game(10, "bigGuns"), "east", "bigGuns"));

    [Fact]
    public void SCR_006_a_pending_draw_names_its_Card_and_SP_cost()
    {
        var g = Game(100, "randomBrigade");
        Assert.True(g.ApplyCommand(CardTargets.Of(g, "east", "randomBrigade").Targets[0].Command).Accepted);

        var draw = CardTargets.PendingRoll(g, "east")!;

        Assert.Equal("randomBrigade", draw.CardId);
        Assert.Equal(draw.Sections.Sum(s => s.SpCost), draw.SpCost);
    }
}
