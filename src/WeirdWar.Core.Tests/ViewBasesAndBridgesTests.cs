using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>Base health, lost locations and bridges in a Faction's view (SCR-004, FOW-022, FOW-002, MAP-057).</summary>
public class ViewBasesAndBridgesTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // West HQ (0,0), east HQ (19,0), supply-1 (9,2), cmd-1 (10,2). Rivers at (9,5) and, bridged by the map, (15,3).
    private const string Map =
        "{\"version\":1,\"width\":20,\"height\":6,\"terrain\":{\"river\":[[15,3],[9,5]]},\"bridges\":[[15,3]],\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[19,0],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[9,2]}," +
        "{\"id\":\"cmd-1\",\"type\":\"command\",\"at\":[10,2]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=2 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame() => StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
    private static HexCoord Hex(int c, int r) => HexCoord.FromOffset(c, r);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static FactionView View(GameState g, string f) => g.FogOfWar!.ViewFor(g, f);
    private static ViewLocation Seen(GameState g, string f, string id) => View(g, f).Locations.Single(l => l.Id == id);
    private static string Other(string f) => f == "east" ? "west" : "east";
    private static Brigade Of(GameState g, string f) => g.Brigades.Single(b => b.Faction == f);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction!)).Accepted);

    private static LocationState OwnFob(GameState g, string faction, int health = 20)
    {
        var l = Loc(g, "supply-1");
        l.Owner = faction;
        l.Upgraded = true;
        l.Health = health;
        return l;
    }

    [Fact]
    public void SCR_004_an_own_HQ_and_FOB_show_health_and_maximum_health()
    {
        var g = NewGame();
        var fob = OwnFob(g, "west", 13);

        var shown = Seen(g, "west", "supply-1");
        var hq = Seen(g, "west", "hq-west");

        Assert.Equal((13, 20), (shown.Health!.Value, shown.MaxHealth!.Value));
        Assert.Equal((40, 40), (hq.Health!.Value, hq.MaxHealth!.Value));
        Assert.Equal(13, fob.Health);
    }

    [Fact]
    public void SCR_004_a_location_with_no_health_shows_none()
    {
        var g = NewGame();
        Loc(g, "supply-1").Owner = "west";

        var st = Seen(g, "west", "supply-1");

        Assert.Null(st.Health);
        Assert.Null(st.MaxHealth);
    }

    [Fact]
    public void SCR_004_a_seen_enemy_base_shows_health_and_a_remembered_one_shows_none()
    {
        var g = NewGame();
        OwnFob(g, "east", 7);
        var scout = Of(g, "west");
        var home = scout.Position;
        scout.Position = Hex(8, 2);
        EndTurn(g);

        var seen = Seen(g, "west", "supply-1");
        Assert.True(seen.InSightNow);
        Assert.Equal((Loc(g, "supply-1").Health, 20), (seen.Health!.Value, seen.MaxHealth!.Value));

        scout.Position = home;
        EndTurn(g);

        var remembered = Seen(g, "west", "supply-1");
        Assert.False(remembered.InSightNow);
        Assert.Null(remembered.Health);
        Assert.Null(remembered.MaxHealth);
    }

    [Fact]
    public void FOW_022_an_own_ST_captured_out_of_sight_shows_the_new_owner_and_reveals_nothing_else()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        Loc(g, "supply-1").Owner = o;
        Of(g, f).Position = Loc(g, "supply-1").Position;
        EndTurn(g);                  // f ends on the ST: the capture starts
        Loc(g, "cmd-1").Owner = f;   // a change next door, made as o loses its sight of it
        EndTurn(g);                  // o ends; the capture completes at the start of f's turn
        Assert.Equal(f, Loc(g, "supply-1").Owner);

        var lost = Seen(g, o, "supply-1");

        Assert.Equal(f, lost.Owner);
        Assert.False(lost.InSightNow);
        Assert.Null(Seen(g, o, "cmd-1").Owner); // still as o last saw it
        Assert.DoesNotContain(lost.Position, g.FogOfWar!.VisibleHexes(g, o));
        Assert.DoesNotContain(View(g, o).EnemyBrigades, b => b.InIdentifyingRange);
    }

    [Fact]
    public void FOW_022_an_own_FOB_levelled_out_of_sight_shows_as_a_neutral_Supply_ST()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = OwnFob(g, o);
        EndTurn(g);
        Assert.Equal(o, Seen(g, o, "supply-1").Owner);
        var attacker = View(g, f).Locations.Select(l => (l.Id, l.Owner, l.Type)).ToList();
        var known = g.Factions.Single(x => x.Id == o).KnownLocations["cmd-1"];

        g.BaseRules!.ReduceHealth(g, fob, 99, f);

        var lost = Seen(g, o, "supply-1");
        Assert.Null(lost.Owner);
        Assert.Equal(LocationType.Supply, lost.Type);
        Assert.False(lost.InSightNow);
        Assert.Null(lost.Health);
        Assert.Same(known, g.Factions.Single(x => x.Id == o).KnownLocations["cmd-1"]);
        Assert.Equal(attacker, View(g, f).Locations.Select(l => (l.Id, l.Owner, l.Type))); //the attacker learns nothing from this
    }

    [Fact]
    public void FOW_002_MAP_057_every_bridge_is_in_the_view_and_an_unspotted_builder_is_hidden()
    {
        var g = NewGame();
        g.AddBridge(Hex(9, 5), "east");
        EndTurn(g);

        var bridges = View(g, "west").Bridges;

        Assert.Equal(new[] { Hex(9, 5), Hex(15, 3) }, bridges.Select(b => b.Position));
        Assert.All(bridges, b => Assert.Null(b.Builder));
        Assert.Equal("east", View(g, "east").Bridges.Single(b => b.Position == Hex(9, 5)).Builder);
    }

    [Fact]
    public void MAP_057_FOW_009_a_spotted_builder_stays_shown_after_the_bridge_leaves_sight()
    {
        var g = NewGame();
        g.AddBridge(Hex(9, 5), "east");
        var scout = Of(g, "west");
        var home = scout.Position;
        scout.Position = Hex(9, 4);
        EndTurn(g);

        scout.Position = home;
        EndTurn(g);

        Assert.DoesNotContain(Hex(9, 5), g.FogOfWar!.VisibleHexes(g, "west"));
        Assert.Equal("east", View(g, "west").Bridges.Single(b => b.Position == Hex(9, 5)).Builder);
        Assert.Contains("knownbridge=west 9,5\n", g.CanonicalText());
    }
}
