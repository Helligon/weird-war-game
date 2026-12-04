using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class UpkeepTests
{
    // 12 x 8. West HQ (0,0), east HQ (11,7), supply-1 (0,2), command-1 (7,4), major-1 (9,1).
    // With sight hq=3 supply=1 and minus=1, the HQ claims radius 2 and a Supply ST or an FOB (fob=2 here) claims radius 1.
    // Seed 7 gives west the first turn. Brigade 1 is east, brigade 2 is west (both start on their HQ, inside territory).
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"gun\":{\"class\":\"Artillery\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[0,2]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[7,4]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[9,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Upkeep = "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";
    private static string Params(string fob = "fob=2", string upkeep = Upkeep)
        => "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 " + fob +
           " major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\n" + upkeep;

    private static GameState NewGame(string? parameters = null, Action<TurnPhase, string>? observer = null)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters ?? Params()), observer);

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
    private static FactionState Faction(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);

    private static Brigade Add(GameState g, string faction, int id, int sp, HexCoord at, params string[] sections)
    {
        var b = new Brigade(id, faction, sp, at, sections.Select(t => new Section(t, 10)).ToList());
        ((List<Brigade>)g.Brigades).Add(b);
        return b;
    }

    private static Brigade WestInf(GameState g, int c, int r, int sp = 10) => Add(g, "west", 3, sp, At(c, r), "infantry", "infantry", "infantry");

    // ---- UPK-001, P-UPK-01

    [Fact]
    public void UPK_001_a_brigade_inside_its_territory_pays_nothing()
    {
        var game = NewGame();
        var b = WestInf(game, 0, 2); // inside the HQ's radius 2

        EndTurn(game);

        Assert.Equal(10, b.SP);
        Assert.Equal(90, game.Brigades.Single(x => x.Id == 2).SP);
    }

    [Fact]
    public void P_UPK_01_the_inside_amount_comes_from_the_data()
    {
        var game = NewGame(Params(upkeep: "P-UPK-01 = 2\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10"));
        var b = WestInf(game, 0, 2);

        EndTurn(game);

        Assert.Equal(8, b.SP);
    }

    // ---- UPK-002, UPK-011, P-UPK-02

    [Fact]
    public void UPK_002_an_Infantry_brigade_outside_territory_pays_the_infantry_amount()
    {
        var game = NewGame();
        var b = WestInf(game, 5, 5);

        EndTurn(game);

        Assert.Equal(9, b.SP);
    }

    [Fact]
    public void UPK_011_an_Artillery_brigade_outside_territory_pays_the_artillery_amount()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 10, At(5, 5), "gun", "gun", "gun");

        EndTurn(game);

        Assert.Equal(8, b.SP);
    }

    [Fact]
    public void P_UPK_02_the_amounts_come_from_the_data_not_the_code()
    {
        var game = NewGame(Params(upkeep: "P-UPK-01 = 0\nP-UPK-02 = infantry=4 artillery=6 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10"));
        var inf = WestInf(game, 5, 5);
        var gun = Add(game, "west", 4, 10, At(6, 5), "gun", "gun", "gun");

        EndTurn(game);

        Assert.Equal(6, inf.SP);
        Assert.Equal(4, gun.SP);
    }

    [Fact]
    public void UPK_011_a_title_with_no_value_fails_when_the_game_starts()
    {
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(upkeep: "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(upkeep: "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2")));
        Assert.Throws<MissingParameterException>(() => NewGame(Params(upkeep: "P-UPK-01 = 0")));
        Assert.Throws<MissingParameterException>(() => NewGame(Params(upkeep: "P-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(upkeep: "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=-2 heavy=3 support=1 strange=4 combined=2")));
    }

    [Fact]
    public void UPK_011_each_title_has_its_own_amount()
    {
        var rules = NewGame().UpkeepRules!;

        Assert.Equal(1, rules.UpkeepOf(BrigadeTitle.Infantry, false));
        Assert.Equal(2, rules.UpkeepOf(BrigadeTitle.Artillery, false));
        Assert.Equal(3, rules.UpkeepOf(BrigadeTitle.Heavy, false));
        Assert.Equal(1, rules.UpkeepOf(BrigadeTitle.Support, false));
        Assert.Equal(4, rules.UpkeepOf(BrigadeTitle.Strange, false));
        Assert.Equal(2, rules.UpkeepOf(BrigadeTitle.Combined, false));
        Assert.Equal(0, rules.UpkeepOf(BrigadeTitle.Combined, true));
    }

    [Fact]
    public void P_UPK_02_the_shipped_values_load_with_infantry_1_and_artillery_2_and_the_rest_placeholders()
    {
        var shipped = ParameterTable.LoadShipped();
        var rules = new UpkeepRules(shipped);

        Assert.Equal(1, rules.UpkeepOf(BrigadeTitle.Infantry, false));
        Assert.Equal(2, rules.UpkeepOf(BrigadeTitle.Artillery, false));
        Assert.Equal(0, shipped.GetInt("P-UPK-01"));
        Assert.True(shipped.IsPlaceholder("P-UPK-02"));
        Assert.False(shipped.IsPlaceholder("P-UPK-01"));
    }

    [Fact]
    public void BRG_030_the_title_is_built_at_game_start_so_a_missing_P_TAG_01_fails_then()
    {
        var withoutTag = Params().Replace("\nP-TAG-01 = 4", "");

        Assert.Throws<MissingParameterException>(() => NewGame(withoutTag));
        Assert.NotNull(NewGame().BrigadeTitles);
    }

    // ---- UPK-003

    [Fact]
    public void UPK_003_one_hex_outside_the_HQ_radius_pays_and_the_last_hex_inside_does_not()
    {
        var game = NewGame();
        var inside = WestInf(game, 0, 2);
        var outside = Add(game, "west", 4, 10, At(0, 3), "infantry", "infantry", "infantry"); // supply-1 is neutral: its radius does not count

        EndTurn(game);

        Assert.Equal(10, inside.SP);
        Assert.Equal(9, outside.SP);
    }

    [Fact]
    public void UPK_003_an_owned_Supply_ST_claims_its_radius_and_a_neutral_one_does_not()
    {
        var game = NewGame();
        Loc(game, "supply-1").Owner = "west";
        var inside = WestInf(game, 0, 3);                                                          // radius 1 around (0,2)
        var outside = Add(game, "west", 4, 10, At(0, 4), "infantry", "infantry", "infantry");     // one hex further

        EndTurn(game);

        Assert.Equal(10, inside.SP);
        Assert.Equal(9, outside.SP);
    }

    [Fact]
    public void UPK_003_an_FOB_claims_its_radius()
    {
        var game = NewGame(Params(fob: "fob=4")); // FOB radius 3
        var supply = Loc(game, "supply-1");
        supply.Owner = "west";
        supply.Upgraded = true;
        var inside = WestInf(game, 0, 5);                                                          // 3 hexes from the FOB
        var outside = Add(game, "west", 4, 10, At(0, 6), "infantry", "infantry", "infantry");     // 4 hexes

        EndTurn(game);

        Assert.Equal(LocationType.Fob, supply.Type);
        Assert.Equal(10, inside.SP);
        Assert.Equal(9, outside.SP);
    }

    [Fact]
    public void UPK_003_an_enemy_owned_location_does_not_make_the_hex_territory()
    {
        var game = NewGame();
        Loc(game, "supply-1").Owner = "east";
        var b = WestInf(game, 0, 3);

        EndTurn(game);

        Assert.Equal(9, b.SP);
    }

    // ---- UPK-007

    [Fact]
    public void UPK_007_upkeep_never_touches_the_reserve()
    {
        var game = NewGame();
        WestInf(game, 5, 5);
        var reserve = Faction(game, "west").Reserve;
        var cp = Faction(game, "west").Cp;

        EndTurn(game);

        Assert.Equal(reserve, Faction(game, "west").Reserve);
        Assert.Equal(cp, Faction(game, "west").Cp);
    }

    [Fact]
    public void UPK_007_a_brigade_with_0_SP_does_not_draw_from_the_reserve()
    {
        var game = NewGame();
        var b = WestInf(game, 5, 5, sp: 0);
        var reserve = Faction(game, "west").Reserve;

        EndTurn(game);

        Assert.Equal(0, b.SP);
        Assert.Equal(reserve, Faction(game, "west").Reserve);
    }

    // ---- UPK-008

    [Fact]
    public void UPK_008_only_the_active_faction_pays_and_the_other_pays_at_the_end_of_its_own_turn()
    {
        var game = NewGame();
        var west = WestInf(game, 5, 5);
        var east = Add(game, "east", 4, 10, At(6, 3), "infantry", "infantry", "infantry");

        EndTurn(game); // west ends
        Assert.Equal(9, west.SP);
        Assert.Equal(10, east.SP);

        EndTurn(game); // east ends
        Assert.Equal(9, west.SP);
        Assert.Equal(9, east.SP);
    }

    // ---- TRN-004, TRN-005

    [Fact]
    public void TRN_005_upkeep_is_taken_in_End_of_turn_after_Actions_and_not_at_Start_of_turn_or_Income()
    {
        var seen = new List<(TurnPhase Phase, string Faction, int Sp)>();
        Brigade? b = null;
        var game = NewGame(observer: (p, f) => seen.Add((p, f, b?.SP ?? -1)));
        b = WestInf(game, 5, 5);
        seen.Clear();

        EndTurn(game); // west's turn 1 ends: EndOfTurn is entered, then upkeep is taken
        EndTurn(game); // east's turn ends; west's turn 2 begins
        var westTurn2 = seen.Where(s => s.Faction == "west").Skip(1).ToList();

        Assert.Equal(TurnPhase.EndOfTurn, seen[0].Phase);
        Assert.Equal(10, seen[0].Sp);                                                     // not yet paid when End of turn is entered
        Assert.Equal(new[] { TurnPhase.StartOfTurn, TurnPhase.Income, TurnPhase.Draw, TurnPhase.Actions }, westTurn2.Select(s => s.Phase).ToArray());
        Assert.All(westTurn2, s => Assert.Equal(9, s.Sp));                                // paid once, at the end of turn 1; nothing at Start or Income
        Assert.Equal(9, b.SP);
    }

    [Fact]
    public void TRN_004_a_brigade_that_moves_inside_territory_during_Actions_does_not_pay()
    {
        var game = NewGame();
        var b = WestInf(game, 0, 3); // outside the HQ radius, neutral supply-1
        Assert.True(game.ApplyCommand(new MoveBrigadeCommand("west", b.Id, new[] { At(0, 2) })).Accepted);
        var sp = b.SP;

        EndTurn(game);

        Assert.Equal(sp, b.SP);
    }

    // ---- SUP-006

    [Fact]
    public void SUP_006_a_brigade_with_less_SP_than_the_upkeep_goes_to_0_not_below()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 1, At(5, 5), "gun", "gun", "gun"); // upkeep 2

        EndTurn(game);

        Assert.Equal(0, b.SP);
    }

    // ---- TEC-008

    [Fact]
    public void TEC_008_the_hash_after_an_upkeep_turn_is_pinned()
    {
        // First computed independently in Python from the canonical text format, not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = NewGame();
        WestInf(game, 5, 5, sp: 40);
        EndTurn(game);

        Assert.Contains("brigade=3 faction=west number=0 sp=39 sections=infantry:10,infantry:10,infantry:10 at=5,5\n", game.CanonicalText());
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("e107373cbc29ea2c9b6da1af74fa2fd3be5d0334db758e5ba340daad5ae60e8b", game.ComputeHash());
    }

    [Fact]
    public void TEC_008_replaying_the_same_command_log_gives_the_same_hash()
    {
        var game = NewGame();
        Assert.True(game.ApplyCommand(new MoveBrigadeCommand("west", 2, new[] { At(0, 1), At(0, 2), At(0, 3), At(0, 4) })).Accepted);
        EndTurn(game);
        EndTurn(game);
        EndTurn(game);
        Assert.Equal(90 - 4 * 3 - 2, game.Brigades.Single(b => b.Id == 2).SP); // two upkeeps of 1: the end of each of west's two turns

        var replayed = StartedGame.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params()));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    // ---- UPK-012

    [Fact]
    public void UPK_012_projected_total_equals_the_SP_the_End_phase_takes()
    {
        var game = NewGame();
        var inside = WestInf(game, 0, 2);
        var outside = Add(game, "west", 4, 10, At(5, 5), "infantry", "gun");
        var before = inside.SP + outside.SP;

        var projection = game.UpkeepRules!.Project(game, "west");
        EndTurn(game);

        Assert.Equal(2, projection.TotalSp); // a Combined brigade pays 2
        Assert.Equal(projection.TotalSp, before - (inside.SP + outside.SP));
    }

    [Fact]
    public void UPK_012_projected_total_equals_the_SP_the_End_phase_takes_when_P_UPK_01_is_2()
    {
        var game = NewGame(Params(upkeep: "P-UPK-01 = 2\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10"));
        var inside = WestInf(game, 0, 2);
        var outside = Add(game, "west", 4, 10, At(5, 5), "infantry", "gun");
        var hq = game.Brigades.Single(b => b.Id == 2);
        var before = hq.SP + inside.SP + outside.SP;

        var projection = game.UpkeepRules!.Project(game, "west");
        EndTurn(game);

        Assert.Equal(6, projection.TotalSp); // two inside Brigades pay 2 each, the Combined one outside pays 2
        Assert.Equal(projection.TotalSp, before - (hq.SP + inside.SP + outside.SP));
    }

    [Fact]
    public void UPK_012_a_brigade_that_will_reach_0_SP_is_listed_and_one_with_SP_left_is_not()
    {
        var game = NewGame();
        var last = Add(game, "west", 3, 1, At(5, 5), "infantry");
        var spare = Add(game, "west", 4, 2, At(6, 5), "infantry");

        var projection = game.UpkeepRules!.Project(game, "west");

        Assert.Contains(last.Id, projection.DesertingBrigades);
        Assert.DoesNotContain(spare.Id, projection.DesertingBrigades);
        Assert.Equal(2, projection.TotalSp);
    }

    [Fact]
    public void UPK_012_UPK_009_a_brigade_already_at_0_SP_inside_territory_is_listed()
    {
        var game = NewGame();
        var b = WestInf(game, 0, 2, sp: 0);

        var projection = game.UpkeepRules!.Project(game, "west");

        Assert.Equal(new[] { b.Id }, projection.DesertingBrigades);
        Assert.Equal(0, projection.TotalSp);
    }

    [Fact]
    public void UPK_012_reading_the_projection_leaves_the_state_hash_unchanged()
    {
        var game = NewGame();
        WestInf(game, 5, 5, sp: 1);
        var hash = game.ComputeHash();

        game.UpkeepRules!.Project(game, "west");

        Assert.Equal(hash, game.ComputeHash());
    }

    [Fact]
    public void UPK_012_the_projection_counts_only_the_given_factions_brigades()
    {
        var game = NewGame();
        WestInf(game, 5, 5);
        Add(game, "east", 4, 0, At(6, 5), "infantry");

        var west = game.UpkeepRules!.Project(game, "west");
        var east = game.UpkeepRules.Project(game, "east");

        Assert.Equal(1, west.TotalSp);
        Assert.Empty(west.DesertingBrigades);
        Assert.Equal(0, east.TotalSp);
        Assert.Equal(new[] { 4 }, east.DesertingBrigades);
    }
}
