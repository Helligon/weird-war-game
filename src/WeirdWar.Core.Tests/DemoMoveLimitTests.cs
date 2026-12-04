using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>DM1-444: the demo's per-turn movement limit (DEM-008, P-DEM-04), counted as the Slow cap is (SUP-025).</summary>
public class DemoMoveLimitTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":20,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[19,0],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);

    private static GameState NewGame(ParameterTable parameters)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), parameters, CardTable.LoadShipped());
        g.ActiveFaction = "west";
        West(g).Position = At(1);
        West(g).SP = 90;
        g.Brigades.Single(b => b.Faction == "east").Position = At(19, 2);
        return g;
    }

    private static Brigade West(GameState g) => g.Brigades.Single(b => b.Faction == "west");

    /// <summary>A move along row 1 from the Brigade's column.</summary>
    private static MoveBrigadeCommand East(GameState g, int hexes)
    {
        var from = West(g).Position.ToOffset().Column;
        return new MoveBrigadeCommand("west", West(g).Id, Enumerable.Range(from + 1, hexes).Select(c => At(c)).ToArray());
    }

    private static void Accept(GameState g, ICommand c)
    {
        var r = g.ApplyCommand(c);
        Assert.True(r.Accepted, r.Reason);
    }

    private static void Refused(GameState g, ICommand c)
    {
        var hash = g.ComputeHash();
        var r = g.ApplyCommand(c);
        Assert.False(r.Accepted);
        Assert.Contains("6 hexes a turn", r.Reason);
        Assert.Contains("P-DEM-04", r.Reason);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void DEM_008_one_move_of_more_than_6_hexes_is_refused()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Refused(g, East(g, 7));
        Accept(g, East(g, 6));
    }

    [Fact]
    public void DEM_008_split_moves_count_in_total()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Accept(g, East(g, 4));
        Refused(g, East(g, 3));
        Accept(g, East(g, 2));
        Refused(g, East(g, 1));
    }

    [Fact]
    public void DEM_008_a_Brigade_can_move_6_again_on_its_next_turn()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Accept(g, East(g, 6));
        Accept(g, new EndTurnCommand("west"));
        Accept(g, new EndTurnCommand("east"));
        West(g).SP = 90;
        Accept(g, East(g, 6));
    }

    [Fact]
    public void DEM_008_SUP_025_the_whole_ordered_path_is_checked_even_when_an_unseen_enemy_would_cut_it_short()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        g.Brigades.Single(b => b.Faction == "east").Position = At(7);
        Assert.True(g.IsHidden("west", At(7)));
        Refused(g, East(g, 7));
    }

    [Fact]
    public void DEM_008_TRN_039_the_limp_hex_counts()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        West(g).SP = 0;
        Accept(g, East(g, 1));
        West(g).SP = 90;
        Refused(g, East(g, 6));
        Accept(g, East(g, 5));
    }

    [Fact]
    public void DEM_008_a_Forced_March_is_on_top()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Accept(g, East(g, 6));
        var west = g.Factions.Single(f => f.Id == "west");
        west._hand.Add("forcedMarch");
        west.Cp = 20;
        Accept(g, new PlayCardCommand("west", "forcedMarch", West(g).Id + " 8,1 9,1"));
        Assert.Equal(At(9), West(g).Position);
        Assert.Equal(6, West(g).HexesMovedIn(g.TurnNumber));
    }

    [Fact]
    public void DEM_008_Reach_shows_only_hexes_within_what_is_left()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        int Furthest() => Reach.Of(g, "west", West(g).Id).Moves.Max(m => m.Hex.DistanceTo(West(g).Position));
        Assert.Equal(6, Furthest());
        Accept(g, East(g, 4));
        Assert.Equal(2, Furthest());
        Accept(g, East(g, 2));
        Assert.Empty(Reach.Of(g, "west", West(g).Id).Moves);
    }

    [Fact]
    public void DEM_008_the_games_own_values_have_no_limit()
    {
        var g = NewGame(ParameterTable.LoadShipped());
        Assert.Null(g.MovementRules!.TurnCap);
        Accept(g, East(g, 10));
    }

    [Fact]
    public void DEM_008_off_is_no_limit_and_below_1_is_an_error()
    {
        static ParameterTable With(string value) => ParameterTable.Parse("P-SUP-10 = 2\nP-TRN-02 = 1\nP-DEM-04 = " + value);
        Assert.Null(new MovementRules(With("off")).TurnCap);
        Assert.Equal(6, new MovementRules(With("6")).TurnCap);
        Assert.Throws<ParameterFormatException>(() => new MovementRules(With("0")));
    }
}
