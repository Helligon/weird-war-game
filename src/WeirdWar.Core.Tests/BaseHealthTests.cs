using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>HQ and FOB health and recovery (MAP-032, MAP-038, MAP-012, TRN-005). Nothing damages a base until BB1, so tests set health directly (interim).</summary>
public class BaseHealthTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":4,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[5,1]}," +
        "{\"id\":\"supply-3\",\"type\":\"supply\",\"at\":[7,1]}," +
        "{\"id\":\"supply-4\",\"type\":\"supply\",\"at\":[0,0]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,3]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[7,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=2 cpStep=3\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame(string parameters = Params, bool withMapFob = false)
    {
        var map = MapImporter.Parse(MapJson);
        if (withMapFob)
        {
            // A map file cannot hold an FOB (the importer has no such type), so the map is built here to check MAP-032 for an FOB present at the start.
            var locations = map.Locations.Concat(new[] { new Location("fob-start", LocationType.Fob, At(4, 2), null) }).OrderBy(l => l.Id, StringComparer.Ordinal).ToList();
            map = new HexMap(map.Width, map.Height, new TerrainType[map.Width * map.Height], map.Factions, locations, map.Setup);
        }
        return StartedGame.New(7, map, SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));
    }

    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static string Other(string f) => f == "east" ? "west" : "east";
    private static string Hq(string f) => "hq-" + f;
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    /// <summary>An FOB owned by the Faction, made by the upgrade command (so it has the FOB maximum health).</summary>
    private static LocationState MakeFob(GameState g, string faction, string id = "supply-1")
    {
        var l = Loc(g, id);
        l.Owner = faction;
        var f = g.Factions.Single(x => x.Id == faction);
        f.Reserve = 50; f.Cp = 20;
        var active = g.ActiveFaction;
        g.ActiveFaction = faction;
        Assert.True(g.ApplyCommand(new UpgradeFobCommand(faction, id)).Accepted);
        g.ActiveFaction = active;
        return l;
    }

    [Fact]
    public void MAP_032_a_new_game_gives_each_hq_and_each_fob_its_maximum_health_and_other_locations_none()
    {
        var g = NewGame(withMapFob: true);
        Assert.Equal(40, Loc(g, "hq-east").Health);
        Assert.Equal(40, Loc(g, "hq-west").Health);
        Assert.Equal(20, Loc(g, "fob-start").Health);
        foreach (var id in new[] { "supply-1", "supply-2", "command-1", "major-1" }) Assert.Equal(0, Loc(g, id).Health);
    }

    [Fact]
    public void MAP_032_the_maximum_comes_from_P_MAP_09()
    {
        var g = NewGame(Params.Replace("hq=40 fob=20", "hq=33 fob=11"), withMapFob: true);
        Assert.Equal(33, Loc(g, "hq-east").Health);
        Assert.Equal(11, Loc(g, "fob-start").Health);
    }

    [Theory]
    [InlineData("P-MAP-09 = hq=40 fob=20\n", "", typeof(MissingParameterException))]
    [InlineData("P-MAP-11 = 0.10\n", "", typeof(MissingParameterException))]
    [InlineData("P-MAP-09 = hq=40 fob=20", "P-MAP-09 = hq=40", typeof(ParameterFormatException))]
    [InlineData("P-MAP-11 = 0.10", "P-MAP-11 = 0", typeof(ParameterFormatException))]
    [InlineData("P-MAP-11 = 0.10", "P-MAP-11 = 1.5", typeof(ParameterFormatException))]
    public void DLV_014_a_missing_or_bad_P_MAP_09_or_P_MAP_11_fails_at_game_start(string from, string to, Type expected)
    {
        Assert.True(Params.Contains(from));
        var ex = Record.Exception(() => NewGame(Params.Replace(from, to)));
        Assert.NotNull(ex);
        Assert.Equal(expected, ex!.GetType());
    }

    [Fact]
    public void MAP_012_an_upgraded_supply_st_has_the_fob_maximum_health()
    {
        var g = NewGame();
        Assert.Equal(0, Loc(g, "supply-1").Health);
        var fob = MakeFob(g, "east");
        Assert.Equal(LocationType.Fob, fob.Type);
        Assert.Equal(20, fob.Health);
    }

    [Fact]
    public void MAP_032_TEC_019_two_states_differing_only_in_an_hq_health_hash_differently_and_health_is_an_integer()
    {
        var a = NewGame();
        var b = NewGame();
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        Loc(b, "hq-east").Health = 39;
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
        Assert.Contains("location=hq-east owner=east health=39\n", b.CanonicalText());
        Assert.DoesNotContain("health=", a.CanonicalText());
    }

    [Fact]
    public void MAP_032_a_base_at_full_health_adds_nothing_to_the_hash_text()
    {
        var g = NewGame();
        MakeFob(g, "east");
        Assert.DoesNotContain("health=", g.CanonicalText());
    }

    [Fact]
    public void MAP_038_a_base_below_maximum_gains_P_MAP_11_of_its_maximum_when_its_owners_turn_begins()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        Loc(g, Hq(o)).Health = 10;           // the next turn is o's: 10% of 40 = 4
        var fob = MakeFob(g, o, "supply-2");
        fob.Health = 5;                       // 10% of 20 = 2
        EndTurn(g);
        Assert.Equal(o, g.ActiveFaction);
        Assert.Equal(14, Loc(g, Hq(o)).Health);
        Assert.Equal(7, fob.Health);
    }

    [Fact]
    public void MAP_038_the_gain_is_rounded_up()
    {
        var g = NewGame(Params.Replace("hq=40 fob=20", "hq=45 fob=20"));
        var o = Other(g.ActiveFaction!);
        Loc(g, Hq(o)).Health = 1;             // 10% of 45 = 4.5, rounded up to 5
        EndTurn(g);
        Assert.Equal(6, Loc(g, Hq(o)).Health);
    }

    [Fact]
    public void MAP_038_the_gain_is_at_least_1()
    {
        var g = NewGame(Params.Replace("P-MAP-11 = 0.10", "P-MAP-11 = 0.01"));
        var o = Other(g.ActiveFaction!);
        Loc(g, Hq(o)).Health = 7;             // 1% of 40 = 0.4, so 1
        EndTurn(g);
        Assert.Equal(8, Loc(g, Hq(o)).Health);
    }

    [Fact]
    public void MAP_038_a_base_closer_to_maximum_than_the_gain_ends_at_maximum_never_above()
    {
        var g = NewGame();
        var o = Other(g.ActiveFaction!);
        Loc(g, Hq(o)).Health = 38;            // gain 4, one short of full by 2
        EndTurn(g);
        Assert.Equal(40, Loc(g, Hq(o)).Health);
    }

    [Fact]
    public void MAP_038_a_base_at_maximum_is_unchanged()
    {
        var g = NewGame();
        var o = Other(g.ActiveFaction!);
        var fob = MakeFob(g, o);
        var before = g.ComputeHash();
        Loc(g, Hq(o)).Health = 40;
        Assert.Equal(before, g.ComputeHash());
        EndTurn(g);
        Assert.Equal(40, Loc(g, Hq(o)).Health);
        Assert.Equal(20, fob.Health);
    }

    [Fact]
    public void MAP_038_TRN_005_a_base_of_the_faction_not_taking_its_turn_does_not_recover()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        Loc(g, Hq(f)).Health = 10;
        Loc(g, Hq(o)).Health = 10;
        EndTurn(g);                            // o's turn begins: o recovers, f does not
        Assert.Equal(14, Loc(g, Hq(o)).Health);
        Assert.Equal(10, Loc(g, Hq(f)).Health);
        EndTurn(g);                            // f's turn begins
        Assert.Equal(14, Loc(g, Hq(f)).Health);
        Assert.Equal(14, Loc(g, Hq(o)).Health);
    }

    [Fact]
    public void MAP_038_TRN_005_recovery_runs_after_captures_at_the_start_of_the_turn()
    {
        // Forced state: the FOB belongs to the other Faction but has a capture mark that completes this turn. That cannot arise in play (MAP-010)
        // but it shows the order: captures first, then recovery for what the Faction then owns.
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f, "supply-2");      // owned by f, who is not about to take a turn
        fob.Health = 5;
        fob.Capturing = o;
        var starter = g.Brigades.First(b => b.Faction == o);
        starter.Position = fob.Position;
        fob.CapturingBrigade = starter.Id;
        EndTurn(g);                            // o's turn begins
        Assert.Null(fob.Capturing);
        Assert.Equal(o, fob.Owner);
        Assert.Equal(7, fob.Health);
    }

    [Fact]
    public void MAP_038_DLV_014_a_changed_P_MAP_11_changes_the_recovery()
    {
        var g = NewGame(Params.Replace("P-MAP-11 = 0.10", "P-MAP-11 = 0.25"));
        var o = Other(g.ActiveFaction!);
        Loc(g, Hq(o)).Health = 10;
        EndTurn(g);
        Assert.Equal(20, Loc(g, Hq(o)).Health);
    }

    [Fact]
    public void TEC_008_the_same_seed_and_commands_end_in_the_same_hash_with_recovery_in_play()
    {
        string Run()
        {
            var g = NewGame();
            Loc(g, "hq-east").Health = 3; Loc(g, "hq-west").Health = 9;
            for (var i = 0; i < 4; i++) EndTurn(g);
            return g.ComputeHash();
        }
        Assert.Equal(Run(), Run());
    }
}
