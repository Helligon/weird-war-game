using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// DM1-413: the demo's own parameter values (DEM-004) and no base recovery in the demo (DEM-006). Along row 1, the column is the
/// distance from column 0, where the west HQ stands; the east HQ is at column 13.
/// </summary>
public class DemoValuesTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[3,0]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"field-gun\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);

    private static GameState NewGame(ParameterTable parameters)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), parameters);

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static void PassToWest(GameState g)
    {
        do EndTurn(g); while (g.ActiveFaction != "west");
    }

    [Fact]
    public void DEM_004_a_demo_game_starts_with_HQs_at_P_DEM_01_health()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Assert.Equal(12, Loc(g, "hq-east").Health);
        Assert.Equal(12, Loc(g, "hq-west").Health);
        Assert.Equal(12, g.BaseRules!.MaxHealth(LocationType.Hq));
    }

    [Fact]
    public void DEM_004_a_demo_FOB_health_is_P_DEM_03_8()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Assert.Equal(8, g.BaseRules!.MaxHealth(LocationType.Fob));
        Assert.Equal(20, NewGame(ParameterTable.LoadShipped()).BaseRules!.MaxHealth(LocationType.Fob));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void DEM_004_the_demo_HQ_bombardment_range_is_4(int column, bool accepted)
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        Assert.Equal(4, g.BombardRules!.HqRange);
        g.ActiveFaction = "west";
        g.Factions.Single(f => f.Id == "west").Reserve = 10;
        Of(g, "east").Position = At(column);
        g.AddReconReveal("west", At(column));
        Assert.Equal(accepted, g.ApplyCommand(new BombardCommand("west", "hq-west", At(column))).Accepted);
    }

    [Fact]
    public void DEM_004_loading_the_demo_values_leaves_the_games_own_unchanged()
    {
        var game = ParameterTable.LoadShipped();
        var digest = game.Digest();
        var demo = ParameterTable.ForDemo(game, ParameterTable.Parse(DemoText()));
        Assert.Equal(digest, game.Digest());
        Assert.Equal(digest, ParameterTable.LoadShipped().Digest());
        Assert.Equal("hq=40 fob=20", game.Get("P-MAP-09"));
        Assert.Equal("0.10", game.Get("P-MAP-11"));
        Assert.DoesNotContain("P-DEM-04", game.Ids); // DEM-008
        Assert.DoesNotContain("P-DEM-05", game.Ids); // DEM-009
        Assert.Equal(game.Ids.Append("P-DEM-04").Append("P-DEM-05").OrderBy(i => i), demo.Ids.OrderBy(i => i));
        foreach (var id in game.Ids.Except(new[] { "P-MAP-09", "P-MAP-11" }))
            Assert.Equal(game.Get(id), demo.Get(id));
        foreach (var id in new[] { "P-MAP-09", "P-MAP-11", "P-BOM-06", "P-DEM-04", "P-DEM-05" })
            Assert.True(demo.IsPlaceholder(id));
    }

    private static string DemoText() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-parameters.txt"));

    [Theory]
    [InlineData("P-MAP-09")]
    [InlineData("P-MAP-11")]
    [InlineData("P-BOM-06")]
    [InlineData("P-DEM-04")]
    [InlineData("P-DEM-05")]
    public void DEM_004_DLV_014_a_missing_demo_value_is_an_error_not_the_games_value(string id)
    {
        var demo = string.Join("\n", DemoText().Split('\n').Where(l => !l.StartsWith(id)));
        var ex = Assert.Throws<MissingParameterException>(
            () => ParameterTable.ForDemo(ParameterTable.LoadShipped(), ParameterTable.Parse(demo)));
        Assert.Equal(id, ex.ParameterId);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    public void DEM_004_a_full_health_HQ_falls_to_three_shots_from_one_gun_Section_or_two_from_two(int guns, int shots)
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        g.ActiveFaction = "west";
        if (guns == 1) g.RemoveSectionFromBrigade(Of(g, "west"), 1);
        Of(g, "west").Position = At(9);
        for (var shot = 1; shot <= shots; shot++)
        {
            if (shot > 1) PassToWest(g);
            Of(g, "west").SP = 10;
            g.AddReconReveal("west", At(13));
            var r = g.ApplyCommand(new BombardCommand("west", null, At(13), Of(g, "west").Id));
            Assert.True(r.Accepted, r.Reason);
            Assert.Equal(Math.Max(0, 12 - shot * guns * 4), Loc(g, "hq-east").Health);
            Assert.Equal(shot == shots, Loc(g, "hq-east").Health == 0);
        }
    }

    [Fact]
    public void DEM_004_BOM_007_an_enemy_HQ_in_gun_range_but_not_in_view_cannot_be_bombarded()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        g.ActiveFaction = "west";
        Of(g, "west").Position = At(9);
        Of(g, "west").SP = 10;
        var r = g.ApplyCommand(new BombardCommand("west", null, At(13), Of(g, "west").Id));
        Assert.False(r.Accepted);
        Assert.Contains("BOM-007", r.Reason);
        Assert.Equal(12, Loc(g, "hq-east").Health);
    }

    /// <summary>An FOB of the Faction at supply-1, made by the upgrade command, then damaged to 5.</summary>
    private static LocationState DamagedFob(GameState g, string faction)
    {
        var l = Loc(g, "supply-1");
        l.Owner = faction;
        var f = g.Factions.Single(x => x.Id == faction);
        f.Reserve = 50;
        f.Cp = 20;
        var active = g.ActiveFaction;
        g.ActiveFaction = faction;
        Assert.True(g.ApplyCommand(new UpgradeFobCommand(faction, l.Id)).Accepted);
        g.ActiveFaction = active;
        l.Health = 5;
        return l;
    }

    [Fact]
    public void DEM_006_a_damaged_HQ_or_FOB_does_not_recover_in_the_demo()
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        g.ActiveFaction = "east";
        var fob = DamagedFob(g, "west");
        Loc(g, "hq-west").Health = 5;
        EndTurn(g);
        Assert.Equal("west", g.ActiveFaction);
        Assert.Equal(5, Loc(g, "hq-west").Health);
        Assert.Equal(5, fob.Health);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DEM_006_MAP_039_a_damaged_Brigade_still_heals_on_a_demo_base(bool onFob)
    {
        var g = NewGame(ParameterTable.LoadShippedDemo());
        g.ActiveFaction = "east";
        var home = onFob ? DamagedFob(g, "west") : Loc(g, "hq-west");
        home.Health = 5;
        var b = Of(g, "west");
        b.Position = home.Position;
        foreach (var s in b.Sections) s.Health = 1;
        EndTurn(g);
        Assert.True(b.Sections.Sum(s => s.Health) > b.Sections.Count);
        Assert.Equal(5, home.Health);
    }

    [Fact]
    public void DEM_006_MAP_038_a_game_on_the_games_own_values_still_recovers_its_bases()
    {
        var g = NewGame(ParameterTable.LoadShipped());
        g.ActiveFaction = "east";
        var fob = DamagedFob(g, "west");
        Loc(g, "hq-west").Health = 5;
        EndTurn(g);
        Assert.Equal(9, Loc(g, "hq-west").Health);
        Assert.Equal(7, fob.Health);
    }
}
