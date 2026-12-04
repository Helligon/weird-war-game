using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// AR1-379: an Artillery Brigade bombards. Shipped Section types and parameters: field gun range 5 (P-BOM-01),
/// 4 damage per gun Section (P-BOM-02), 2 SP from the Brigade (P-BOM-03). Along row 1, the column is the distance from column 0.
/// </summary>
public class BrigadeBombardTests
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
    private static FactionState Side(GameState g, string id) => g.Factions.Single(f => f.Id == id);

    private static GameState NewGame(ParameterTable? parameters = null)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), parameters ?? ParameterTable.LoadShipped());

    /// <summary>The west guns at column 0, the enemy Brigade at <paramref name="enemy"/> and in view through Recon.</summary>
    private static GameState Ready(int enemy = 5)
    {
        var g = NewGame();
        g.ActiveFaction = "west";
        Of(g, "east").Position = At(enemy);
        Of(g, "west").SP = 10;
        g.AddReconReveal("west", At(enemy));
        return g;
    }

    private static CommandResult Fire(GameState g, HexCoord target, int? shooter = null) =>
        g.ApplyCommand(new BombardCommand(g.ActiveFaction, null, target, shooter ?? Of(g, g.ActiveFaction!).Id));

    private static string Rejected(GameState g, HexCoord target, string mentions, int? shooter = null)
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = Fire(g, target, shooter);
        Assert.False(r.Accepted);
        Assert.Contains(mentions, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
        return r.Reason!;
    }

    private static int Health(Brigade b) => b.Sections.Sum(s => s.Health);

    [Fact]
    public void BOM_001_BOM_006_BOM_002_it_resolves_at_once_with_no_battle_and_no_damage_to_the_shooter()
    {
        var g = Ready();
        var west = Health(Of(g, "west"));
        var east = Health(Of(g, "east"));
        var r = Fire(g, At(5));
        Assert.True(r.Accepted, r.Reason);
        Assert.Empty(g.Battles);
        Assert.True(Health(Of(g, "east")) < east);
        Assert.Equal(west, Health(Of(g, "west")));
        Assert.Equal(At(0), Of(g, "west").Position);
    }

    [Fact]
    public void BOM_003_BOM_009_a_field_gun_shoots_5_hexes_and_not_6()
    {
        var g = Ready(6);
        Rejected(g, At(6), "BOM-009");
        Assert.True(Fire(Ready(5), At(5)).Accepted);
    }

    [Fact]
    public void BOM_007_a_hex_out_of_view_is_rejected_without_telling_what_is_there_and_Recon_reveals_it()
    {
        var g = NewGame();
        g.ActiveFaction = "west";
        Of(g, "west").SP = 10;
        Of(g, "east").Position = At(5);
        var occupied = Rejected(g, At(5), "BOM-007");
        Of(g, "east").Position = At(9);
        Assert.Equal(occupied, Rejected(g, At(5), "BOM-007"));
        Of(g, "east").Position = At(5);
        g.AddReconReveal("west", At(5));
        Assert.True(Fire(g, At(5)).Accepted);
    }

    [Fact]
    public void BOM_008_a_Brigade_with_no_Artillery_Section_is_rejected()
    {
        var g = Ready();
        g.ActiveFaction = "east";
        Rejected(g, At(0), "BOM-008");
    }

    [Fact]
    public void BOM_008_two_field_gun_Sections_do_more_damage_than_one()
    {
        var two = Ready();
        var one = Ready();
        one.RemoveSectionFromBrigade(Of(one, "west"), 1);
        var full = Health(Of(two, "east"));
        Assert.True(Fire(two, At(5)).Accepted);
        Assert.True(Fire(one, At(5)).Accepted);
        Assert.Equal(full - 8, Health(Of(two, "east")));
        Assert.Equal(full - 4, Health(Of(one, "east")));
    }

    [Fact]
    public void BOM_032_a_badly_damaged_gun_Section_deals_full_damage_and_the_shot_costs_2_SP()
    {
        var g = Ready();
        Of(g, "west").Sections[1].Health = 1;
        var full = Health(Of(g, "east"));
        Assert.True(Fire(g, At(5)).Accepted);
        Assert.Equal(full - 8, Health(Of(g, "east")));
        Assert.Equal(8, Of(g, "west").SP);
    }

    [Fact]
    public void BOM_010_BOM_024_the_Brigade_pays_from_its_own_SP_and_not_the_reserve()
    {
        var g = Ready();
        var reserve = Side(g, "west").Reserve;
        Of(g, "west").SP = 1;
        Rejected(g, At(5), "BOM-024");
        Of(g, "west").SP = 2;
        Assert.True(Fire(g, At(5)).Accepted);
        Assert.Equal(0, Of(g, "west").SP);
        Assert.Equal(reserve, Side(g, "west").Reserve);
    }

    [Theory]
    [InlineData(4, 1)]  // empty hex
    [InlineData(3, 0)]  // empty enemy Supply ST
    public void BOM_013_a_visible_hex_with_no_enemy_Brigade_HQ_or_FOB_is_rejected(int column, int row)
    {
        var g = Ready();
        g.Locations.Single(l => l.Id == "supply-1").Owner = "east";
        g.AddReconReveal("west", At(column, row));
        Rejected(g, At(column, row), "BOM-013");
    }

    [Theory]
    [InlineData(0, 1)]  // the shooter's own hex (and own HQ)
    [InlineData(3, 0)]  // an own empty ST
    public void BOM_029_a_hex_holding_anything_of_the_Factions_own_is_rejected(int column, int row)
    {
        var g = Ready();
        g.Locations.Single(l => l.Id == "supply-1").Owner = "west";
        g.AddReconReveal("west", At(column, row));
        Rejected(g, At(column, row), "BOM-029");
    }

    [Fact]
    public void BOM_029_the_shooters_own_hex_away_from_any_base_is_rejected()
    {
        var g = Ready();
        Of(g, "west").Position = At(2);
        Rejected(g, At(2), "BOM-029");
    }

    [Fact]
    public void FOW_021_an_enemy_shooter_is_rejected_like_an_unknown_one()
    {
        var g = Ready();
        var enemy = Of(g, "east").Id;
        var asEnemy = Rejected(g, At(5), "no Brigade", enemy);
        var asUnknown = Rejected(g, At(5), "no Brigade", 999);
        Assert.Equal(asUnknown.Replace("999", enemy.ToString()), asEnemy);
    }

    [Fact]
    public void BOM_003_HQ_bombardment_keeps_its_range_damage_and_reserve_cost()
    {
        var g = Ready(3);
        Side(g, "west").Reserve = 10;
        var east = Health(Of(g, "east"));
        Assert.True(g.ApplyCommand(new BombardCommand("west", "hq-west", At(3))).Accepted);
        Assert.Equal(east - 6, Health(Of(g, "east")));
        Assert.Equal(8, Side(g, "west").Reserve);
        Assert.Equal(10, Of(g, "west").SP);
    }

    [Fact]
    public void DLV_013_a_command_naming_both_an_HQ_and_a_Brigade_is_rejected()
    {
        var g = Ready();
        var before = g.ComputeHash();
        var r = g.ApplyCommand(new BombardCommand("west", "hq-west", At(5), Of(g, "west").Id));
        Assert.False(r.Accepted);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(0, g.Log.Count);
    }

    [Fact]
    public void TEC_008_both_command_shapes_round_trip_and_the_HQ_shape_is_unchanged()
    {
        var registry = CommandRegistry.CreateDefault();
        var brigade = new BombardCommand("west", null, At(5), 2);
        Assert.Equal(brigade, registry.ReadCommand(registry.WriteCommand(brigade)));
        Assert.NotEqual(brigade, new BombardCommand("west", null, At(5), 3));
        var hq = new BombardCommand("west", "hq-west", At(5));
        Assert.Equal(hq, registry.ReadCommand(registry.WriteCommand(hq)));
        Assert.False(hq.ToJson().ContainsKey("brigade"));
        Assert.False(brigade.ToJson().ContainsKey("location"));
    }

    [Theory]
    [InlineData("P-BOM-01", "fieldgun=0")]
    [InlineData("P-BOM-01", "5")]
    [InlineData("P-BOM-02", "damage=6 morale=10 fieldgun=0")]
    [InlineData("P-BOM-02", "damage=6 morale=10")]
    [InlineData("P-BOM-03", "hq=2 fieldgun=0")]
    [InlineData("P-BOM-03", "2")]
    public void DLV_014_TEC_017_a_bad_field_gun_value_fails_at_game_start(string id, string value)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "parameters.txt"));
        text = System.Text.RegularExpressions.Regex.Replace(text, "(?m)^" + id + " = [^#\n]*", id + " = " + value + " ");
        Assert.Throws<ParameterFormatException>(() => NewGame(ParameterTable.Parse(text)));
    }

    [Theory]
    [InlineData("P-BOM-01")]
    [InlineData("P-BOM-02")]
    [InlineData("P-BOM-03")]
    public void DLV_014_the_shipped_field_gun_values_are_placeholders(string id) =>
        Assert.True(ParameterTable.LoadShipped().IsPlaceholder(id));
}
