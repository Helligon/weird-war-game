using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>What the screen asks the core before and after a roll (SCR-006, SCR-001).</summary>
public class FormingQueryTests
{
    [Fact]
    public void BRG_035_the_counts_offered_are_those_a_roll_accepts_at_an_own_hq_only()
    {
        var g = DemoGame.Start();

        Assert.Equal(new[] { 3, 4, 5 }, Forming.Counts(g, "east", "hq-east"));
        Assert.Empty(Forming.Counts(g, "east", "hq-west"));
        Assert.Empty(Forming.Counts(g, "west", "hq-west"));
        Assert.Null(Forming.Pending(g, "east"));
    }

    [Fact]
    public void BRG_037_a_pending_roll_reports_its_sections_costs_and_officers_and_changes_nothing()
    {
        var g = DemoGame.Start();
        Assert.True(g.ApplyCommand(new RollBrigadeCommand("east", "hq-east", 4)).Accepted);
        var hash = g.ComputeHash();

        var roll = Forming.Pending(g, "east")!;

        Assert.Equal("hq-east", roll.LocationId);
        Assert.Equal(g.Factions.Single(f => f.Id == "east").PendingRoll!.SectionTypeIds, roll.Sections.Select(s => s.TypeId));
        Assert.Equal(roll.Sections.Sum(s => g.SectionTypes!.Get(s.TypeId).SpCost), roll.SpCost);
        Assert.Equal(g.BrigadeRules!.RerollCp(0), roll.RerollCp);
        Assert.Equal(0, roll.FreeRerolls);
        Assert.Equal(new[] { Officer.Generic }, roll.Officers);
        Assert.Empty(Forming.Counts(g, "east", "hq-east"));
        Assert.Null(Forming.Pending(g, "west"));
        Assert.Equal(hash, g.ComputeHash());
    }
}
