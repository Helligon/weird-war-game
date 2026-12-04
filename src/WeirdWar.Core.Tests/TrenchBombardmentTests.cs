using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// CD2-326: trenches against bombardment (BOM-028, CRD-028, BOM-014, BOM-025, BOM-030, P-BOM-05, DLV-014, TEC-008, TEC-019).
/// Test values: 6 damage, a quarter off on an ST and another quarter off on a Major ST.
/// </summary>
public class TrenchBombardmentTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string Setup =
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[2,0]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[2,2]}]," + Setup;

    /// <summary>The two HQs are 3 apart, so each sees the other: used for replay, where the state is only changed by commands.</summary>
    private const string NearMapJson =
        "{\"version\":1,\"width\":4,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," + Setup;

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{\"digIn\":{\"name\":\"Dig in\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":20}}}";

    private const string CardParams = Params + "\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static string Healths(Brigade b) => string.Join(",", b.Sections.Select(s => s.Health));
    private static string With(string id, string value) =>
        System.Text.RegularExpressions.Regex.Replace(Params, id + " = [^\n]*", id + " = " + value);

    // The west HQ bombards the east Brigade on the hex, which is within range and in the HQ's sight.
    private static GameState Bombarded(HexCoord hex, bool trenches, string parameters = Params)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));
        g.ActiveFaction = "west";
        Of(g, "east").Position = hex;
        if (trenches) g.AddTrenches(hex);
        var result = g.ApplyCommand(new BombardCommand("west", "hq-west", hex));
        Assert.True(result.Accepted, result.Reason);
        return g;
    }

    [Fact]
    public void BOM_028_CRD_028_a_trenched_Brigade_takes_less_than_the_same_Brigade_without_trenches()
    {
        Assert.Equal("8,8,8", Healths(Of(Bombarded(At(3), false), "east")));
        Assert.Equal("8,9,9", Healths(Of(Bombarded(At(3), true), "east")));
    }

    [Theory]
    [InlineData("0.25", "8,9,9")]     // 4.5, rounded down to 4
    [InlineData("0.5", "9,9,9")]      // 3
    [InlineData("0.9", "10,10,10")]   // 0.6, rounded down to 0
    public void BOM_028_P_BOM_05_DLV_014_the_trench_reduction_is_the_ordinary_ST_share_from_the_data(string share, string expected)
    {
        var parameters = With("P-BOM-05", share);
        Assert.Equal(expected, Healths(Of(Bombarded(At(3), true, parameters), "east")));
        Assert.Equal(expected, Healths(Of(Bombarded(At(2), false, parameters), "east")));   // the Supply ST
    }

    [Fact]
    public void BOM_028_P_MAP_07_trenches_in_the_open_take_no_Major_ST_share()
        => Assert.Equal("8,9,9", Healths(Of(Bombarded(At(3), true, With("P-MAP-07", "0.9")), "east")));

    [Theory]
    [InlineData(2, 1)]     // Supply ST
    [InlineData(2, 0)]     // Command ST
    [InlineData(2, 2)]     // Major ST
    public void BOM_028_BOM_014_BOM_030_trenches_add_nothing_on_an_ST_or_Major_ST(int column, int row)
        => Assert.Equal(Healths(Of(Bombarded(At(column, row), false), "east")), Healths(Of(Bombarded(At(column, row), true), "east")));

    [Theory]
    [InlineData(false)]   // FOB
    [InlineData(true)]    // HQ
    public void BOM_028_BOM_025_trenches_add_nothing_on_an_HQ_or_FOB(bool hq)
    {
        string Run(bool trenches)
        {
            var g = StartedGame.New(7, MapImporter.Parse(hq ? NearMapJson : MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
            g.ActiveFaction = "west";
            var target = Loc(g, hq ? "hq-east" : "supply-1");
            if (!hq) { target.Owner = "east"; target.Upgraded = true; target.Health = 20; }
            Of(g, "east").Position = target.Position;
            if (trenches) g.AddTrenches(target.Position);
            var result = g.ApplyCommand(new BombardCommand("west", "hq-west", target.Position));
            Assert.True(result.Accepted, result.Reason);
            return Healths(Of(g, "east")) + " base=" + target.Health;
        }
        Assert.Equal(Run(false), Run(true));
        Assert.Equal(hq ? "8,9,9 base=34" : "8,9,9 base=14", Run(true));
    }

    [Fact]
    public void BOM_028_BOM_027_trenches_do_not_reduce_the_morale_drop()
    {
        var open = Of(Bombarded(At(3), false), "east");
        var dug = Of(Bombarded(At(3), true), "east");
        Assert.Equal(40, dug.ChangedMorale);
        Assert.Equal(open.ChangedMorale, dug.ChangedMorale);
    }

    [Fact]
    public void BOM_028_TEC_008_TEC_019_a_Dig_in_then_a_bombardment_leaves_whole_health_and_replays_to_the_same_hash()
    {
        var map = MapImporter.Parse(NearMapJson);
        var types = SectionTypeTable.Parse(TypesJson);
        var parameters = ParameterTable.Parse(CardParams);
        var cards = CardTable.Parse(CardsJson);
        var g = StartedGame.New(7, map, types, parameters, cards);
        if (g.ActiveFaction != "east") Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        var brigade = Of(g, "east");
        var hex = At(2);
        var moved = g.ApplyCommand(new MoveBrigadeCommand("east", brigade.Id, new[] { hex }));
        Assert.True(moved.Accepted, moved.Reason);
        var dug = g.ApplyCommand(new PlayCardCommand("east", "digIn", "2,1"));
        Assert.True(dug.Accepted, dug.Reason);
        Assert.True(g.ApplyCommand(new EndTurnCommand("east")).Accepted);
        var shot = g.ApplyCommand(new BombardCommand("west", "hq-west", hex));
        Assert.True(shot.Accepted, shot.Reason);
        Assert.Equal("8,9,9", Healths(Of(g, "east")));

        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(7, g.Log)).Log;
        var replayed = StartedGame.Replay(7, log, map, types, parameters, cards);
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
        Assert.Equal("8,9,9", Healths(Of(replayed, "east")));
    }
}
