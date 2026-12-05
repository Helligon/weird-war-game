using System.Linq;
using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;
using WeirdWar.Screen;
using Xunit;

namespace WeirdWar.Screen.Tests;

public class ReinforcementViewTests
{
    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static BrigadeSetup Brigade(int x, int y) => new(
        new[] { new SectionSetup("riflemen", 10, At(x, y), FixedAngle.FromDegrees(0)) },
        new BattleOfficerSetup("generic", At(x, y + 2), FixedAngle.FromDegrees(0)));

    [Fact]
    public void DEP_004_a_reinforcement_is_shown_and_named_once_it_arrives()
    {
        var parameters = ParameterTable.LoadShipped();
        var setup = new BattleSetup(new SideSetup("west", new[] { Brigade(10, 10) }, false, Brigade(0, 200)),
            new SideSetup("east", new[] { Brigade(390, 390) }),
            new BattleMap(At(0, 0), At(400, 400), BattleEdge.West, BattleEdge.East));
        var settings = BattleSettings.LoadShipped();
        var state = new BattleState(settings, 5, setup, SectionTypeTable.LoadShipped(), new HitRules(parameters), new BattleRules(parameters));
        var session = new SkirmishSession(new BattleRunner(state, new BattleAi(1, false)), 0);
        Assert.DoesNotContain(session.Labels, l => l.Text == "Riflemen 2");

        for (var i = 0; i < settings.ReinforcementSeconds(SupplyState.Supplied) * settings.StepsPerSecond; i++) state.Advance();

        Assert.Contains(session.Labels, l => l.Own && l.Text == "Riflemen 2");
        Assert.Contains(session.Labels, l => l.Own && l.Text == "Officer 2");
        Assert.Equal(session.Labels.Count, session.Labels.Select(l => l.Key).Distinct().Count());
    }
}
