using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

/// <summary>CS3-479 (SCR-024, SCR-025).</summary>
public class SpPictureTests
{
    [Fact]
    public void SCR_024_the_heading_shows_the_count_out_of_the_limit()
    {
        Assert.Equal("CARDS 5/8", HandLayout.Heading(5, 8, false));
        Assert.Equal("CARDS 9/8: DISCARD ONE", HandLayout.Heading(9, 8, true));
    }

    [Fact]
    public void SCR_025_the_picture_lists_income_then_upkeep_by_brigade_then_the_net_change()
    {
        var state = Situations.Build("desertion");
        var view = state.FogOfWar!.ViewFor(state, state.ActiveFaction);

        var lines = SpPictureText.Lines(view, state.BrigadeTitles!).ToList();

        var upkeep = lines.IndexOf("UPKEEP");
        var net = view.Income.Sum(i => i.Sp) - view.Upkeep.TotalSp;
        var netAt = lines.IndexOf("NET CHANGE, ALL SP " + (net > 0 ? "+" : "") + net);
        Assert.Equal("NEXT INCOME", lines[0]);
        Assert.StartsWith("  HQ +", lines[1]);
        Assert.Equal(view.Income.Count, upkeep - 1);
        Assert.Equal(view.OwnBrigades.Count, netAt - upkeep - 1);
        Assert.Equal("UPKEEP COMES OUT OF EACH BRIGADE'S OWN SP, NOT THE RESERVE.", string.Join(" ", lines.Skip(netAt + 1)));
    }
}
