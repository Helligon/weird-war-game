using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CS3-479: the hand limit and the SP breakdown in the Faction view (SCR-024, SCR-025).</summary>
public class SpBreakdownTests
{
    [Fact]
    public void SCR_024_the_view_gives_the_hand_limit_from_the_parameters()
    {
        var g = DemoGame.Start();

        Assert.Equal(ParameterTable.LoadShippedDemo().GetInt("P-CRD-03"), g.FogOfWar!.ViewFor(g, "west").HandLimit);
    }

    [Fact]
    public void SCR_025_the_view_lists_income_by_source_adding_up_to_the_income()
    {
        var g = DemoGame.Start();

        var view = g.FogOfWar!.ViewFor(g, "west");

        Assert.Equal(g.IncomeRules!.Calculate(g, "west").Sp, view.Income.Sum(i => i.Sp));
        Assert.Equal("hq-west", view.Income[0].LocationId);
        Assert.All(view.Income, i => Assert.Equal("west", g.Locations.Single(l => l.Id == i.LocationId).Owner));
    }

    [Fact]
    public void SCR_025_FOW_001_upkeep_is_listed_for_each_own_brigade_only()
    {
        var g = DemoGame.Start();

        var view = g.FogOfWar!.ViewFor(g, "west");

        Assert.Equal(view.OwnBrigades.Select(b => b.Id), view.Upkeep.ByBrigade.Select(b => b.BrigadeId));
        Assert.Equal(view.Upkeep.TotalSp, view.Upkeep.ByBrigade.Sum(b => b.Sp));
    }
}
