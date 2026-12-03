using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The valid targets for bombardment and base attacks (SCR-005, SCR-004). Shipped Section types and parameters.</summary>
public class TargetsTests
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

    private static GameState NewGame(ParameterTable? parameters = null)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), parameters ?? ParameterTable.LoadShipped());
        g.ActiveFaction = "west";
        return g;
    }

    private static GameState Ready(int enemy = 3)
    {
        var g = NewGame();
        Of(g, "east").Position = At(enemy);
        Of(g, "west").SP = 20;
        g.Factions.Single(f => f.Id == "west").Reserve = 20;
        g.AddReconReveal("west", At(enemy));
        return g;
    }

    private static void Fob(GameState g)
    {
        var st = Loc(g, "supply-1");
        st.Owner = "west";
        st.Upgraded = true;
    }

    private static IReadOnlyList<HexCoord> HqTargets(GameState g, string id = "hq-west") => Targets.Bombardment(g, "west", id);
    private static IReadOnlyList<HexCoord> GunTargets(GameState g) => Targets.Bombardment(g, "west", Of(g, "west").Id);

    // Every map hex whose command the state accepts, judged without applying it.
    private static List<HexCoord> Accepted(GameState g, Func<HexCoord, BombardCommand> command) =>
        (from c in Enumerable.Range(0, 14)
         from r in Enumerable.Range(0, 3)
         let h = At(c, r)
         where g.CheckTurn(command(h)) == null && command(h).Validate(g) == null
         orderby h.Q, h.R
         select h).ToList();

    [Fact]
    public void BOM_007_BOM_013_BOM_029_an_HQs_targets_are_exactly_the_accepted_hexes()
    {
        var g = Ready();
        var targets = HqTargets(g);
        Assert.Equal(new[] { At(3) }, targets);
        Assert.Equal(Accepted(g, h => new BombardCommand("west", "hq-west", h)), targets);
        Assert.True(g.ApplyCommand(new BombardCommand("west", "hq-west", targets[0])).Accepted);
    }

    [Fact]
    public void BOM_007_BOM_013_BOM_029_a_field_gun_Brigades_targets_are_exactly_the_accepted_hexes()
    {
        var g = Ready(5);
        var id = Of(g, "west").Id;
        var targets = GunTargets(g);
        Assert.Equal(new[] { At(5) }, targets);
        Assert.Equal(Accepted(g, h => new BombardCommand("west", null, h, id)), targets);
        Assert.True(g.ApplyCommand(new BombardCommand("west", null, targets[0], id)).Accepted);
    }

    [Fact]
    public void BOM_013_enemy_HQs_and_FOBs_with_no_Brigade_are_candidates_and_a_bare_enemy_ST_is_not()
    {
        // The enemy HQ at the far end, with the guns in range of it and no Brigade on it.
        var atHq = Ready(6);
        Of(atHq, "west").Position = At(10);
        atHq.AddReconReveal("west", At(13));
        Assert.Contains(At(13), GunTargets(atHq));

        var g = Ready(12);
        var st = Loc(g, "supply-1");
        st.Owner = "east";
        g.AddReconReveal("west", st.Position);
        Assert.DoesNotContain(st.Position, HqTargets(g));
        st.Upgraded = true; // now an FOB
        st.Health = 10;
        Assert.Contains(st.Position, HqTargets(g));
    }

    [Fact]
    public void BOM_029_a_hex_holding_your_own_Brigade_is_not_a_target()
    {
        var g = Ready();
        Of(g, "west").Position = At(3);
        Assert.Empty(HqTargets(g));
    }

    [Fact]
    public void BOM_007_an_enemy_in_range_but_out_of_view_is_not_a_target()
    {
        var g = Ready(5);
        var unseen = NewGame();
        Of(unseen, "west").SP = 20;
        Of(unseen, "east").Position = At(5);
        Assert.NotEmpty(GunTargets(g));
        Assert.Empty(GunTargets(unseen));
    }

    [Fact]
    public void SCR_005_BOM_003_BOM_008_no_Artillery_Section_or_a_FOB_has_no_bombardment()
    {
        var g = Ready();
        Fob(g);
        Assert.Empty(HqTargets(g, "supply-1"));
        g.ActiveFaction = "east";
        Of(g, "east").SP = 20;
        g.AddReconReveal("east", At(0));
        Assert.Empty(Targets.Bombardment(g, "east", Of(g, "east").Id));
    }

    [Fact]
    public void BOM_023_BOM_033_BOM_024_a_shooter_that_cannot_shoot_has_no_targets()
    {
        var used = Ready();
        Of(used, "west").BombardedTurn = used.TurnNumber; // used, and so reloading until Continuous Shelling
        Assert.Empty(GunTargets(used));

        var reloading = Ready();
        Loc(reloading, "hq-west").BombardReadyTurn = reloading.TurnNumber + 1;
        Assert.Empty(HqTargets(reloading));

        var fought = Ready();
        Of(fought, "west").FoughtTurn = fought.TurnNumber;
        Assert.Empty(GunTargets(fought));

        var poor = Ready();
        Of(poor, "west").SP = 0;
        poor.Factions.Single(f => f.Id == "west").Reserve = 0;
        Assert.Empty(GunTargets(poor));
        Assert.Empty(HqTargets(poor));
    }

    [Theory]
    [InlineData("hq-west")]
    [InlineData("supply-1")]
    public void MAP_036_MAP_043_each_adjacent_enemy_Brigade_is_returned_and_its_attack_is_accepted(string from)
    {
        var g = Ready();
        Fob(g);
        // Two hexes next to each base.
        var hexes = from == "hq-west" ? new[] { At(0, 0), At(1) } : new[] { At(2, 0), At(4, 0) };
        Of(g, "east").Position = hexes[0];
        g.AddBrigade(new Brigade(g.TakeBrigadeId(), "east", 0, hexes[1], new List<Section> { new Section("riflemen", 10) }));

        var targets = Targets.BaseAttack(g, "west", from);

        var expected = g.Brigades.Where(b => b.Faction == "east").OrderBy(b => b.Position.Q).ThenBy(b => b.Position.R).ToList();
        Assert.Equal(expected.Select(b => b.Position), targets.Select(t => t.Hex));
        Assert.Equal(expected.Select(b => new BaseAttackCommand("west", from, b.Id)), targets.Select(t => t.Command));
        foreach (var t in targets)
        {
            Assert.Null(g.CheckTurn(t.Command));
            Assert.Null(t.Command.Validate(g));
        }
        Assert.True(g.ApplyCommand(targets[0].Command).Accepted);
    }

    [Fact]
    public void MAP_036_a_distant_enemy_is_not_returned()
    {
        Assert.Empty(Targets.BaseAttack(Ready(2), "west", "hq-west"));
    }

    [Fact]
    public void FOW_003_an_adjacent_enemy_out_of_view_is_not_returned()
    {
        // The shipped sight always covers adjacent hexes, so the HQ's sight is set to 0 here and the own Brigade moved away.
        var shipped = File.ReadAllText(Path.Combine(
            Path.GetDirectoryName(typeof(ParameterTable).Assembly.Location)!, "Data", "parameters.txt"));
        var blind = System.Text.RegularExpressions.Regex.Replace(shipped, "(?m)^(P-FOW-03 = )hq=\\d+", "${1}hq=0");
        Assert.NotEqual(shipped, blind);
        var g = NewGame(ParameterTable.Parse(blind));
        Of(g, "west").Position = At(9);
        Of(g, "east").Position = At(1);
        Assert.Empty(Targets.BaseAttack(g, "west", "hq-west"));
    }

    [Fact]
    public void MAP_044_a_base_that_has_attacked_this_turn_has_no_targets()
    {
        var g = Ready(1);
        Assert.NotEmpty(Targets.BaseAttack(g, "west", "hq-west"));
        Loc(g, "hq-west").AttackedTurn = g.TurnNumber;
        Assert.Empty(Targets.BaseAttack(g, "west", "hq-west"));
    }

    [Fact]
    public void SCR_004_a_location_the_Faction_does_not_own_has_no_targets()
    {
        var g = Ready(12);
        Of(g, "west").Position = At(12, 0);
        Assert.Empty(HqTargets(g, "hq-east"));
        Assert.Empty(Targets.BaseAttack(g, "west", "hq-east"));
        Assert.Empty(HqTargets(g, "nowhere"));
        Assert.Empty(Targets.BaseAttack(g, "east", "hq-east")); // not the east's turn
    }

    [Fact]
    public void DLV_013_TEC_008_the_queries_change_nothing_and_draw_nothing()
    {
        var g = Ready(1);
        var hash = g.ComputeHash();
        var position = g.Random.Position;
        var log = g.Log.Count;
        HqTargets(g);
        GunTargets(g);
        Targets.BaseAttack(g, "west", "hq-west");
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(position, g.Random.Position);
        Assert.Equal(log, g.Log.Count);
    }
}
