using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// An FOB at 0 health becomes a Levelled FOB, a neutral Supply ST, and pays the FOB-loss bonus (MAP-009, MAP-010, MAP-014, MAP-041).
/// Nothing damages a base until BB1, so tests call the internal reduce-health method directly (interim, shared with the HQ Story).
/// </summary>
public class LevelledFobTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":4,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[5,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame(string parameters = Params, bool withMapFob = false)
    {
        var map = MapImporter.Parse(MapJson);
        if (withMapFob)
        {
            // A map file cannot hold an FOB, so the map is built here to stand for an FOB a Card placed on a hex with no ST (MAP-041).
            var locations = map.Locations.Concat(new[] { new Location("fob-start", LocationType.Fob, HexCoord.FromOffset(4, 2), null) }).OrderBy(l => l.Id, StringComparer.Ordinal).ToList();
            map = new HexMap(map.Width, map.Height, new TerrainType[map.Width * map.Height], map.Factions, locations, map.Setup);
        }
        return StartedGame.New(7, map, SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));
    }

    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static FactionState Fac(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static string Other(string f) => f == "east" ? "west" : "east";
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    /// <summary>An FOB owned by the Faction, made by the upgrade command.</summary>
    private static LocationState MakeFob(GameState g, string faction, string id = "supply-1")
    {
        var l = Loc(g, id);
        l.Owner = faction;
        var f = Fac(g, faction);
        f.Reserve = 50; f.Cp = 20;
        var active = g.ActiveFaction;
        g.ActiveFaction = faction;
        Assert.True(g.ApplyCommand(new UpgradeFobCommand(faction, id)).Accepted);
        g.ActiveFaction = active;
        return l;
    }

    private static void Hit(GameState g, LocationState l, int amount, string? source) => g.BaseRules!.ReduceHealth(g, l, amount, source);

    [Fact]
    public void MAP_010_an_owned_FOB_whose_health_reaches_0_becomes_a_neutral_Supply_ST()
    {
        var g = NewGame();
        var o = Other(g.ActiveFaction!);
        var fob = MakeFob(g, g.ActiveFaction!);
        Hit(g, fob, 20, o);
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Owner);
        Assert.False(fob.Upgraded);
        Assert.Equal(0, fob.Health);
    }

    [Fact]
    public void MAP_014_a_Levelled_FOB_stays_on_the_map_at_the_same_hex_with_the_same_id()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var fob = MakeFob(g, f);
        var at = fob.Position;
        Hit(g, fob, 25, Other(f));        // more than its health: it stops at 0
        var after = Loc(g, "supply-1");
        Assert.Same(fob, after);
        Assert.Equal(at, after.Position);
        Assert.Equal(4, g.Locations.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MAP_010_MAP_014_DEC_134_Brigades_on_the_hex_stay_of_either_Faction(bool ownersBrigade)
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var fob = MakeFob(g, f);
        var b = g.Brigades.First(x => x.Faction == (ownersBrigade ? f : Other(f)));
        b.Position = fob.Position;
        var before = g.Brigades.Count;
        Hit(g, fob, 20, Other(f));
        Assert.Equal(before, g.Brigades.Count);
        Assert.Equal(fob.Position, b.Position);
    }

    [Fact]
    public void MAP_010_MAP_041_DEC_134_a_capture_in_progress_on_the_FOB_hex_is_cleared()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var starter = g.Brigades.First(b => b.Faction == o);
        starter.Position = fob.Position;
        fob.Capturing = o; fob.CapturingBrigade = starter.Id;      // forced: an FOB cannot be marked in play (MAP-010)
        Hit(g, fob, 20, o);
        Assert.Null(fob.Capturing);
        Assert.Null(fob.CapturingBrigade);
        Assert.DoesNotContain("capturing=", g.CanonicalText());
    }

    [Fact]
    public void MAP_010_a_Levelled_FOB_is_captured_as_a_normal_Supply_ST_by_a_Brigade_that_stays_a_turn()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        g.Brigades.First(b => b.Faction == o).Position = fob.Position;
        Hit(g, fob, 20, o);
        EndTurn(g);                      // f ends, o begins
        EndTurn(g);                      // o ends on the neutral Supply ST: a capture starts (TRN-009)
        Assert.Equal(o, fob.Capturing);
        Assert.Null(fob.Owner);
        EndTurn(g);                      // f ends, o's turn begins and the capture completes
        Assert.Equal(o, fob.Owner);
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Capturing);
    }

    [Fact]
    public void MAP_010_an_FOB_that_is_not_levelled_is_never_captured_by_an_enemy_Brigade_on_it()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        g.Brigades.First(b => b.Faction == o).Position = fob.Position;
        Hit(g, fob, 19, o);              // 1 health left
        for (var i = 0; i < 4; i++) { EndTurn(g); Assert.Null(fob.Capturing); }
        Assert.Equal(f, fob.Owner);
        Assert.Equal(LocationType.Fob, fob.Type);
    }

    [Fact]
    public void MAP_041_an_FOB_placed_on_a_hex_with_no_ST_becomes_a_neutral_Supply_ST_there_at_0_health()
    {
        var g = NewGame(withMapFob: true);
        var f = g.ActiveFaction!;
        var fob = Loc(g, "fob-start");
        fob.Owner = f;
        Assert.Equal(LocationType.Fob, fob.Type);
        Hit(g, fob, 20, Other(f));
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Owner);
        Assert.Equal(HexCoord.FromOffset(4, 2), fob.Position);
        Assert.Contains("location=fob-start owner=-\n", g.CanonicalText());
    }

    [Fact]
    public void MAP_041_income_from_a_Levelled_FOB_follows_the_Supply_ST_rules_once_captured()
    {
        var a = NewGame();
        var fob = MakeFob(a, "east");
        var withFob = a.IncomeRules!.Calculate(a, "east");
        Hit(a, fob, 20, "west");
        // The former owner loses the FOB's income (P-MAP-14 = 7) and gets nothing from a neutral location.
        Assert.Equal(7, withFob.Sp - a.IncomeRules.Calculate(a, "east").Sp);
        fob.Owner = "west";                      // as a capture would leave it
        var plain = NewGame();
        Loc(plain, "supply-1").Owner = "west";
        Assert.Equal(plain.IncomeRules!.Calculate(plain, "west"), a.IncomeRules.Calculate(a, "west"));
    }

    [Fact]
    public void MAP_009_the_Faction_that_does_not_own_the_FOB_is_paid_half_the_first_upgrade_cost_rounded_up_in_SP_and_CP_when_it_reaches_0()
    {
        var g = NewGame();                              // P-MAP-03 sp=5 cp=1: half is 2.5 SP and 0.5 CP, so 3 and 1
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var (oReserve, oCp, fReserve, fCp) = (Fac(g, o).Reserve, Fac(g, o).Cp, Fac(g, f).Reserve, Fac(g, f).Cp);
        Hit(g, fob, 20, o);
        Assert.Equal(oReserve + 3, Fac(g, o).Reserve);
        Assert.Equal(oCp + 1, Fac(g, o).Cp);
        Assert.Equal((fReserve, fCp), (Fac(g, f).Reserve, Fac(g, f).Cp));
    }

    [Fact]
    public void MAP_009_the_bonus_is_the_same_however_many_upgrades_have_been_made()
    {
        var g = NewGame(Params.Replace("sp=5 cp=1 cpStep=1", "sp=5 cp=1 cpStep=4"));
        var f = g.ActiveFaction!;
        var o = Other(f);
        Fac(g, f).FobUpgrades = 0;
        var fob = MakeFob(g, f);
        Fac(g, f).FobUpgrades = 6;                      // the next upgrade would cost 25 CP
        var (oReserve, oCp) = (Fac(g, o).Reserve, Fac(g, o).Cp);
        Hit(g, fob, 20, o);
        Assert.Equal((oReserve + 3, oCp + 1), (Fac(g, o).Reserve, Fac(g, o).Cp));
    }

    [Fact]
    public void MAP_009_the_FOB_owners_own_damage_still_pays_the_other_Faction()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var (oReserve, fReserve) = (Fac(g, o).Reserve, Fac(g, f).Reserve);
        Hit(g, fob, 20, f);
        Assert.Equal(oReserve + 3, Fac(g, o).Reserve);
        Assert.Equal(fReserve, Fac(g, f).Reserve);
    }

    [Fact]
    public void MAP_009_a_neutral_faction_taking_the_FOB_pays_nobody_but_the_FOB_is_still_levelled()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var fob = MakeFob(g, f);
        var before = g.Factions.Select(x => (x.Reserve, x.Cp)).ToList();
        Hit(g, fob, 20, null);
        Assert.Equal(before, g.Factions.Select(x => (x.Reserve, x.Cp)).ToList());
        Assert.Equal(LocationType.Supply, fob.Type);
        Assert.Null(fob.Owner);
    }

    [Fact]
    public void MAP_009_an_FOB_left_above_0_health_pays_no_bonus_and_stays_an_FOB()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var before = g.Factions.Select(x => (x.Reserve, x.Cp)).ToList();
        Hit(g, fob, 19, o);
        Assert.Equal(1, fob.Health);
        Assert.Equal(before, g.Factions.Select(x => (x.Reserve, x.Cp)).ToList());
        Assert.Equal(f, fob.Owner);
        Assert.Equal(LocationType.Fob, fob.Type);
    }

    [Fact]
    public void MAP_009_the_bonus_is_paid_once_only_and_a_later_capture_of_the_hex_pays_nothing()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        Hit(g, fob, 20, o);
        Assert.Throws<InvalidOperationException>(() => Hit(g, fob, 1, o));    // a Supply ST has no health, so it cannot be levelled again
        var reserve = Fac(g, o).Reserve;
        fob.Owner = o;                                                       // as a capture would leave it
        Assert.Equal(reserve, Fac(g, o).Reserve);
    }

    [Theory]
    [InlineData("1", 5, 1)]
    [InlineData("0.5", 3, 1)]
    [InlineData("0.25", 2, 1)]
    [InlineData("0.1", 1, 1)]
    public void MAP_009_DLV_014_the_bonus_follows_P_MAP_01_in_the_data(string value, int sp, int cp)
    {
        var g = NewGame(Params.Replace("P-MAP-01 = 0.5", "P-MAP-01 = " + value));
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var (oReserve, oCp) = (Fac(g, o).Reserve, Fac(g, o).Cp);
        Hit(g, fob, 20, o);
        Assert.Equal((oReserve + sp, oCp + cp), (Fac(g, o).Reserve, Fac(g, o).Cp));
    }

    [Fact]
    public void MAP_009_DLV_014_the_bonus_follows_the_base_of_P_MAP_03()
    {
        var g = NewGame(Params.Replace("sp=5 cp=1 cpStep=1", "sp=8 cp=5 cpStep=1"));   // 4 SP and 2.5 CP, so 3
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        var (oReserve, oCp) = (Fac(g, o).Reserve, Fac(g, o).Cp);
        Hit(g, fob, 20, o);
        Assert.Equal((oReserve + 4, oCp + 3), (Fac(g, o).Reserve, Fac(g, o).Cp));
    }

    [Theory]
    [InlineData("P-MAP-01 = 0.5\n", "", typeof(MissingParameterException))]
    [InlineData("P-MAP-01 = 0.5", "P-MAP-01 = 0", typeof(ParameterFormatException))]
    [InlineData("P-MAP-01 = 0.5", "P-MAP-01 = 1.5", typeof(ParameterFormatException))]
    [InlineData("P-MAP-01 = 0.5", "P-MAP-01 = half", typeof(ParameterFormatException))]
    public void DLV_014_a_missing_or_bad_P_MAP_01_fails_at_game_start(string from, string to, Type expected)
    {
        Assert.Contains(from, Params);
        var ex = Record.Exception(() => NewGame(Params.Replace(from, to)));
        Assert.NotNull(ex);
        Assert.Equal(expected, ex!.GetType());
    }

    [Fact]
    public void MAP_009_DLV_014_the_shipped_data_has_P_MAP_01_as_a_half()
        => Assert.Equal(0.5m, ParameterTable.LoadShipped().GetDecimal("P-MAP-01"));

    [Fact]
    public void CRD_024_DEC_135_a_sabotaged_FOB_that_is_levelled_is_no_longer_paused()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var fob = MakeFob(g, f);
        fob.IncomePaused = true;
        Hit(g, fob, 20, Other(f));
        Assert.False(fob.IncomePaused);
        Assert.DoesNotContain(" paused", g.CanonicalText());
    }

    [Fact]
    public void BRG_039_a_roll_made_at_an_FOB_that_is_then_levelled_is_dropped()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var fob = MakeFob(g, f);
        Fac(g, f).PendingRoll = new PendingRoll(fob.Id, new List<string> { "infantry", "infantry", "infantry" });
        Hit(g, fob, 20, Other(f));
        Assert.Null(Fac(g, f).PendingRoll);
    }

    [Fact]
    public void MAP_032_damage_to_an_HQ_lowers_its_health_to_at_most_0_and_pays_nothing()
    {
        var g = NewGame();
        var before = g.Factions.Select(x => (x.Reserve, x.Cp)).ToList();
        var hq = Loc(g, "hq-east");
        Hit(g, hq, 15, "west");
        Assert.Equal(25, hq.Health);
        Hit(g, hq, 99, "west");
        Assert.Equal(0, hq.Health);
        Assert.Equal(LocationType.Hq, hq.Type);
        Assert.Equal("east", hq.Owner);
        Assert.Equal(before, g.Factions.Select(x => (x.Reserve, x.Cp)).ToList());
    }

    [Fact]
    public void MAP_032_damage_must_be_at_least_1_and_a_location_with_no_health_cannot_be_damaged()
    {
        var g = NewGame();
        var hash = g.ComputeHash();
        Assert.Throws<ArgumentOutOfRangeException>(() => Hit(g, Loc(g, "hq-east"), 0, "west"));
        Assert.Throws<InvalidOperationException>(() => Hit(g, Loc(g, "supply-2"), 1, "west"));
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void TEC_008_TEC_019_the_same_seed_and_steps_end_in_the_same_hash_with_a_Levelled_FOB_and_whole_numbers()
    {
        string Run()
        {
            var g = NewGame();
            var f = g.ActiveFaction!;
            var fob = MakeFob(g, f);
            g.Brigades.First(b => b.Faction == Other(f)).Position = fob.Position;
            Hit(g, fob, 20, Other(f));
            for (var i = 0; i < 3; i++) EndTurn(g);
            return g.ComputeHash();
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void MAP_041_a_Levelled_FOB_hashes_like_a_Supply_ST_that_was_never_an_FOB_apart_from_what_the_Factions_were_paid()
    {
        var g = NewGame();
        var f = g.ActiveFaction!;
        var o = Other(f);
        var fob = MakeFob(g, f);
        Hit(g, fob, 20, null);                           // a neutral faction: no bonus, so the Factions are untouched by it
        var text = g.CanonicalText();
        Assert.Contains("location=supply-1 owner=-\n", text);
        Assert.DoesNotContain("location=supply-1 owner=- fob", text);
        Assert.DoesNotContain("health=", text);
        Assert.NotEqual(o, f);
    }

    // CRD-024 (DEC-130), TRN-009: carried from the review of the capture-ends-the-pause Story. A capture mark that resolves without the
    // capture completing must leave the pause alone: only a change of owner ends it.
    [Fact]
    public void CRD_024_TRN_009_a_capture_that_does_not_complete_leaves_a_sabotaged_location_paused()
    {
        var g = NewGame();
        var a = g.ActiveFaction!;
        var b = Other(a);
        EndTurn(g);                                      // a ends; b is active, so b's own Income phase has passed
        var st = Loc(g, "supply-1");
        st.Owner = b;
        st.IncomePaused = true;                          // forced: Sabotage by a, which is how a pause on b's ST arises
        var starter = g.Brigades.First(x => x.Faction == a);
        st.Capturing = a; st.CapturingBrigade = starter.Id;
        starter.Position = Loc(g, "supply-2").Position;  // the Brigade has left, so the capture will not complete
        EndTurn(g);                                      // b ends; a's turn begins and the mark resolves
        Assert.Null(st.Capturing);
        Assert.Equal(b, st.Owner);
        Assert.True(st.IncomePaused);
        Assert.Contains(" paused", g.CanonicalText());
    }
}
