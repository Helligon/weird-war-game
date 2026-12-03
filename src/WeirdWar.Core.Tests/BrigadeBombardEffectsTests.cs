using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// AR1-380: what a Brigade's bombardment does to Brigades and bases. Shipped values: two field gun Sections do 8 damage
/// (P-BOM-02), a quarter off on an ST (P-BOM-05) and a further quarter off on a Major ST (P-MAP-07), morale falls by 10.
/// </summary>
public class BrigadeBombardEffectsTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[3,0]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,1]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[3,2]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"field-gun\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static int Health(Brigade b) => b.Sections.Sum(s => s.Health);

    private static GameState NewGame(ParameterTable? parameters = null)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), parameters ?? ParameterTable.LoadShipped());
        g.ActiveFaction = "west";
        Of(g, "west").SP = 10;
        return g;
    }

    private static void Fire(GameState g, HexCoord target)
    {
        g.AddReconReveal("west", target);
        var r = g.ApplyCommand(new BombardCommand("west", null, target, Of(g, "west").Id));
        Assert.True(r.Accepted, r.Reason);
    }

    /// <summary>Fires on the enemy Brigade at <paramref name="target"/> and returns the health it lost.</summary>
    private static int Lost(HexCoord target, bool trenches = false, ParameterTable? parameters = null)
    {
        var g = NewGame(parameters);
        var east = Of(g, "east");
        east.Position = target;
        if (trenches) g.AddTrenches(target);
        var before = Health(east);
        Fire(g, target);
        return before - Health(east);
    }

    private static LocationState EnemyFob(GameState g)
    {
        var fob = Loc(g, "supply-1");
        fob.Owner = "east";
        fob.Upgraded = true;
        fob.Health = 20;
        return fob;
    }

    /// <summary>The guns moved to 4 hexes from the enemy HQ.</summary>
    private static LocationState EnemyHq(GameState g)
    {
        Of(g, "west").Position = At(9);
        return Loc(g, "hq-east");
    }

    [Theory]
    [InlineData(4, 1, 8)]   // open
    [InlineData(3, 0, 6)]   // Supply ST
    [InlineData(3, 1, 6)]   // Command ST
    [InlineData(3, 2, 4)]   // Major ST: 4.5 rounded down
    public void BOM_014_BOM_030_MAP_029_a_Brigade_on_an_ST_takes_less_and_on_a_Major_ST_less_still(int column, int row, int lost) =>
        Assert.Equal(lost, Lost(At(column, row)));

    [Theory]
    [InlineData(3, 3)]  // two guns of 3: 6 x 0.75 x 0.75 = 3.375, so 3. Rounding each gun on its own would give 2.
    [InlineData(9, 10)] // two guns of 9: 18 x 0.75 x 0.75 = 10.125, so 10
    public void BOM_030_the_reductions_multiply_on_the_whole_shot_and_are_rounded_down_once(int perGun, int lost)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "parameters.txt"));
        Assert.Contains("fieldgun=4", text);
        Assert.Equal(lost, Lost(At(3, 2), parameters: ParameterTable.Parse(text.Replace("fieldgun=4", "fieldgun=" + perGun))));
    }

    [Theory]
    [InlineData(4, 1, 6)]   // open: the ordinary ST share
    [InlineData(3, 1, 6)]   // ST: not added to it
    [InlineData(3, 2, 4)]   // Major ST: not added to it
    public void BOM_028_a_trenched_Brigade_takes_the_ordinary_ST_reduction_once(int column, int row, int lost) =>
        Assert.Equal(lost, Lost(At(column, row), trenches: true));

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 1)]
    [InlineData(3, 2)]
    public void BOM_015_BOM_027_BRG_041_health_is_spread_over_the_Sections_and_10_morale_is_lost_anywhere(int column, int row)
    {
        var g = NewGame();
        var east = Of(g, "east");
        east.Position = At(column, row);
        var morale = g.MoraleOf(east);
        var before = east.Sections.Select(s => s.Health).ToList();
        Fire(g, At(column, row));
        var lost = east.Sections.Select((s, i) => before[i] - s.Health).ToList();
        Assert.All(lost, l => Assert.InRange(l, lost.Max() - 1, lost.Max()));
        Assert.All(lost, l => Assert.True(l > 0));
        Assert.Equal(morale - 10, g.MoraleOf(east));
    }

    [Theory]
    [InlineData(false)]   // FOB
    [InlineData(true)]    // HQ
    public void BOM_019_BOM_026_BOM_025_BOM_027_TAG_012_one_shot_hits_the_base_in_full_and_the_Brigade_on_it_reduced(bool hq)
    {
        var g = NewGame();
        var target = hq ? EnemyHq(g) : EnemyFob(g);
        var east = Of(g, "east");
        east.Position = target.Position;
        var (health, brigade, morale, count) = (target.Health, Health(east), g.MoraleOf(east), g.Log.Count);
        Fire(g, target.Position);
        Assert.Equal(health - 8, target.Health);
        Assert.Equal(brigade - 6, Health(east));
        Assert.Equal(morale - 10, g.MoraleOf(east));
        Assert.Equal(count + 1, g.Log.Count);
    }

    [Fact]
    public void BOM_016_MAP_010_an_FOB_shelled_to_0_is_levelled()
    {
        var g = NewGame();
        var fob = EnemyFob(g);
        fob.Health = 8;
        Fire(g, fob.Position);
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Owner);
    }

    [Fact]
    public void BOM_016_MAP_004_an_HQ_shelled_to_0_loses_its_owner_the_game()
    {
        var g = NewGame();
        var hq = EnemyHq(g);
        hq.Health = 8;
        Of(g, "east").Position = At(6);
        Fire(g, hq.Position);
        Assert.Equal(0, hq.Health);
        Assert.Equal("west", g.Winner);
        Assert.True(g.IsGameOver);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void BOM_017_damage_of_at_least_the_total_health_wipes_the_Brigade_out(int total, bool wiped)
    {
        var g = NewGame();
        var east = Of(g, "east");
        east.Position = At(4);
        east.Sections[0].Health = total - 5;
        east.Sections[1].Health = 3;
        east.Sections[2].Health = 2;
        Fire(g, At(4));
        Assert.Equal(wiped, g.Brigades.All(b => b.Id != east.Id));
    }

    [Fact]
    public void BOM_020_neither_the_shooter_nor_the_target_is_recorded_as_having_fought()
    {
        var g = NewGame();
        Of(g, "east").Position = At(4);
        Fire(g, At(4));
        Assert.Empty(g.Battles);
        Assert.False(Of(g, "west").HasFoughtIn(g.TurnNumber));
        Assert.False(Of(g, "east").HasFoughtIn(g.TurnNumber));
        Assert.DoesNotContain("fought=", g.CanonicalText());
    }
}
