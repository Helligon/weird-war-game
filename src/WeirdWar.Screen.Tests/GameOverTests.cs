using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class GameOverTests
{
    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static ViewOwnBrigade Own(CampaignSession s, int number) =>
        s.State.FogOfWar!.ViewFor(s.State, "east").OwnBrigades.Single(b => b.Number == number);

    private static void Move(CampaignSession s, int number, (int Column, int Row) to)
    {
        Click(s, Own(s, number).Position.ToOffset());
        Click(s, to);
        Assert.Equal(to, Own(s, number).Position.ToOffset());
    }

    private static void DiscardDown(CampaignSession s)
    {
        while (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
    }

    private static void Round(CampaignSession s)
    {
        for (var side = 0; side < 2; side++)
        {
            DiscardDown(s);
            Assert.True(s.EndTurn());
        }
    }

    private static void Shell(CampaignSession s)
    {
        DiscardDown(s);
        Click(s, Own(s, 2).Position.ToOffset());
        s.Bombard();
        Assert.Contains((17, 5), s.TargetHexes);
        Click(s, (17, 5));
    }

    /// <summary>East shells west's HQ to 0 health with screen actions alone, the map revealed.</summary>
    private static CampaignSession Won()
    {
        var s = new CampaignSession(DemoGame.Start(), reveal: true);
        Move(s, 1, (10, 3));
        Move(s, 2, (8, 2));
        Round(s);
        Move(s, 1, (14, 4));
        Move(s, 2, (13, 3));
        Round(s);
        Shell(s);
        Round(s);
        Shell(s);
        Round(s);
        Assert.Null(s.GameOver);
        Shell(s);
        return s;
    }

    [Fact]
    public void SCR_009_a_game_with_a_winner_says_who_won_and_what_to_do()
    {
        var s = Won();

        Assert.Equal("east", s.State.Winner);
        Assert.Equal("EAST WINS", s.GameOver);
        Assert.Equal("THE GAME IS OVER: PRESS RESTART", s.BottomLine);
        Assert.Null(s.SelectedHex);
        Assert.False(s.CanBombard);
    }

    [Fact]
    public void SCR_009_the_finished_map_takes_no_clicks()
    {
        var s = Won();
        var hash = s.State.ComputeHash();

        Click(s, Own(s, 1).Position.ToOffset());

        Assert.Null(s.SelectedHex);
        Assert.Equal(hash, s.State.ComputeHash());
    }

    [Fact]
    public void SCR_009_SCR_012_end_turn_after_the_win_changes_nothing_and_the_way_on_stays_shown()
    {
        var s = Won();
        var hash = s.State.ComputeHash();

        Assert.False(s.EndTurn());

        Assert.Equal(hash, s.State.ComputeHash());
        Assert.Equal("THE GAME IS OVER: PRESS RESTART", s.BottomLine);
    }

    [Theory]
    [InlineData("east", false, "EAST WINS")]
    [InlineData("west", false, "WEST WINS")]
    [InlineData(null, true, "IT IS A DRAW")]
    [InlineData(null, false, null)]
    public void SCR_009_DEC_136_the_winner_screens_words_come_from_what_the_view_reports(string? winner, bool draw, string? words)
    {
        Assert.Equal(words, GameOverText.For(winner, draw));
    }

    [Fact]
    public void SCR_009_restart_gives_the_demos_starting_position_with_nothing_left_of_the_last_game()
    {
        var finished = Won();
        finished.Arrows(1, 1, 1f);

        var s = finished.Restart();

        var fresh = new CampaignSession(DemoGame.Start());
        Assert.Equal(DemoGame.Start().ComputeHash(), s.State.ComputeHash());
        Assert.Equal(fresh.State.Log.Count, s.State.Log.Count);
        Assert.Null(s.GameOver);
        Assert.Null(s.SelectedHex);
        Assert.False(s.Targeting);
        Assert.False(s.Reveal);
        Assert.Equal((fresh.Scroll.X, fresh.Scroll.Y), (s.Scroll.X, s.Scroll.Y));
        Assert.Equal(fresh.Log(284), s.Log(284));
        Assert.Equal(fresh.BottomLine, s.BottomLine);
    }

    [Fact]
    public void SCR_009_the_won_situation_has_a_winner()
    {
        Assert.Equal("EAST WINS", new CampaignSession(Situations.Build("won")).GameOver);
    }
}
