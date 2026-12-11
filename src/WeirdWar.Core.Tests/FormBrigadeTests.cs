using System.Collections.Generic;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>FR1-122, FR1-123: forming a Brigade, roll, re-roll and confirm (BRG-003, BRG-005, BRG-007, BRG-025, BRG-026, BRG-031, BRG-034, BRG-035, BRG-037, OFF-022, RES-003, HIE-005).</summary>
public class FormBrigadeTests
{
    // Four types in id order: a-inf 3, b-hvy 7, c-sup 4, d-art 9 SP.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"b-hvy\":{\"class\":\"Heavy\",\"spCost\":7,\"healthPerUnit\":2,\"maxUnits\":4,\"health\":8,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"c-sup\":{\"class\":\"Support\",\"spCost\":4,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[6,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame(ulong seed = 7, OfficerSetup? officers = null, string parameters = Params)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters), officers);

    private static FactionState Faction(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static string Types(PendingRoll roll) => string.Join(",", roll.SectionTypeIds);

    private static void AssertRejected(GameState game, ICommand command, string? reasonPart = null)
    {
        var before = game.ComputeHash();
        var logged = game.Log.Count;
        var result = game.ApplyCommand(command);
        Assert.False(result.Accepted);
        if (reasonPart != null) Assert.Contains(reasonPart, result.Reason);
        Assert.Equal(before, game.ComputeHash());
        Assert.Equal(logged, game.Log.Count);
    }

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    // Seed 7 makes west the first player (TRN-033). Its seeded draws from the roster a-inf, b-hvy, c-sup, d-art (after the
    // first-player draw), worked out in Python from SplitMix64 and not from this code, are:
    // a-inf c-sup d-art c-sup b-hvy c-sup c-sup b-hvy b-hvy d-art a-inf c-sup
    private static GameState Seven()
    {
        var game = NewGame();
        Assert.Equal("west", game.ActiveFaction);
        return game;
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void BRG_035_the_player_picks_3_to_5_sections_and_that_many_are_rolled(int count)
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", count));

        Assert.Equal(count, Faction(game, "west").PendingRoll!.SectionTypeIds.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(0)]
    [InlineData(-3)]
    public void BRG_035_2_or_6_sections_is_rejected(int count)
    {
        var game = Seven();
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", count), "BRG-035");
        Assert.Null(Faction(game, "west").PendingRoll);
    }

    [Fact]
    public void BRG_035_the_upper_limit_follows_p_brg_01()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-01 = min=3 max=5", "P-BRG-01 = min=3 max=4"));
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 5), "BRG-035");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 4));
    }

    [Fact]
    public void BRG_035_the_lower_limit_follows_the_min_key_of_p_brg_01()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-01 = min=3 max=5", "P-BRG-01 = min=4 max=5"));
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 3), "4 to 5");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 4));
    }

    [Theory]
    [InlineData("P-BRG-01 = 5")]
    [InlineData("P-BRG-01 = max=5 min=3")]
    [InlineData("P-BRG-01 = min=3")]
    [InlineData("P-BRG-01 = min=x max=5")]
    [InlineData("P-BRG-01 = min=0 max=5")]
    [InlineData("P-BRG-01 = min=4 max=3")]
    public void DLV_014_a_malformed_p_brg_01_fails_at_game_start(string line)
    {
        Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-BRG-01 = min=3 max=5", line)));
    }

    [Fact]
    public void DLV_014_a_missing_p_brg_01_fails_at_game_start()
    {
        Assert.Throws<MissingParameterException>(() => NewGame(parameters: Params.Replace("P-BRG-01 = min=3 max=5\n", "")));
    }

    [Fact]
    public void BRG_039_a_roll_at_an_fob_the_faction_loses_is_dropped_and_a_new_roll_then_works()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        var withRoll = game.ComputeHash();
        Assert.Contains("roll=west at=supply-1", game.CanonicalText());

        // East's Brigade started a capture of the FOB on its last turn and is still there; it completes when east's turn starts.
        game.AddBrigade(new Brigade(game.TakeBrigadeId(), "east", 0, At(4, 3), new List<Section> { new Section("a-inf", 10) }));
        fob.Capturing = "east";
        fob.CapturingBrigade = game.Brigades.Last().Id;
        Accept(game, new EndTurnCommand("west"));

        Assert.Equal("east", fob.Owner);
        Assert.Null(Faction(game, "west").PendingRoll);
        Assert.DoesNotContain("roll=", game.CanonicalText());
        Assert.NotEqual(withRoll, game.ComputeHash());
        Accept(game, new EndTurnCommand("east"));

        Assert.Equal("west", game.ActiveFaction);
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "no rolled Brigade");
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "is not an HQ or FOB of west");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));
        Assert.Equal(4, game.Brigades.Count);
    }

    [Fact]
    public void BRG_039_a_capture_that_does_not_change_the_roll_location_leaves_the_roll_alone()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var fob = Loc(game, "supply-2");
        game.AddBrigade(new Brigade(game.TakeBrigadeId(), "east", 0, At(6, 3), new List<Section> { new Section("a-inf", 10) }));
        fob.Capturing = "east";
        fob.CapturingBrigade = game.Brigades.Last().Id;
        Accept(game, new EndTurnCommand("west"));

        Assert.Equal("east", fob.Owner);
        Assert.NotNull(Faction(game, "west").PendingRoll);
    }

    [Fact]
    public void BRG_037_a_roll_is_in_the_state_and_hash_and_creates_no_brigade_and_spends_no_sp()
    {
        var game = Seven();
        var before = game.ComputeHash();
        var reserve = Faction(game, "west").Reserve;
        var cp = Faction(game, "west").Cp;
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        Assert.Equal("a-inf,c-sup,d-art", Types(Faction(game, "west").PendingRoll!));
        Assert.Equal("hq-west", Faction(game, "west").PendingRoll!.LocationId);
        Assert.Contains("roll=west at=hq-west sections=a-inf,c-sup,d-art\n", game.CanonicalText());
        Assert.NotEqual(before, game.ComputeHash());
        Assert.Equal(2, game.Brigades.Count);
        Assert.Equal(reserve, Faction(game, "west").Reserve);
        Assert.Equal(cp, Faction(game, "west").Cp);
    }

    [Fact]
    public void BRG_037_a_roll_is_replayed_from_the_log_and_gives_the_same_hash()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 4));
        var registry = CommandRegistry.CreateDefault();
        var run = registry.ReadLog(registry.WriteLog(7, game.Log));
        var replayed = StartedGame.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(Types(Faction(game, "west").PendingRoll!), Types(Faction(replayed, "west").PendingRoll!));
    }

    [Fact]
    public void BRG_037_a_second_roll_is_rejected_while_one_is_waiting_so_it_cannot_dodge_the_re_roll_cost()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 3), "waiting");
    }

    [Fact]
    public void BRG_037_confirm_without_a_roll_is_rejected()
    {
        var game = Seven();
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "no rolled Brigade");
    }

    [Fact]
    public void BRG_031_each_section_is_a_roster_type_from_the_seeded_source_and_the_same_seed_gives_the_same_ones()
    {
        // Worked out in Python (SplitMix64, seed 7, rejection sampling over 4 types after the first-player draw).
        var one = Seven();
        Accept(one, new RollBrigadeCommand("west", "hq-west", 5));
        Assert.Equal("a-inf,c-sup,d-art,c-sup,b-hvy", Types(Faction(one, "west").PendingRoll!));

        var two = Seven();
        Accept(two, new RollBrigadeCommand("west", "hq-west", 5));
        Assert.Equal(Types(Faction(one, "west").PendingRoll!), Types(Faction(two, "west").PendingRoll!));

        // Another seed gives other Sections (seed 8: east first; draws b-hvy b-hvy a-inf).
        var other = NewGame(8);
        Assert.Equal("east", other.ActiveFaction);
        Accept(other, new RollBrigadeCommand("east", "hq-east", 3));
        Assert.Equal("b-hvy,b-hvy,a-inf", Types(Faction(other, "east").PendingRoll!));
    }

    [Fact]
    public void BRG_031_a_later_roll_continues_the_same_seeded_source()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 4));

        Assert.Equal("c-sup,b-hvy,c-sup,c-sup", Types(Faction(game, "west").PendingRoll!));
    }

    [Fact]
    public void BRG_005_the_hq_forms_a_brigade_on_roll_and_confirm()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(3, game.Brigades.Count);
        Assert.Null(Faction(game, "west").PendingRoll);
        Assert.DoesNotContain("roll=", game.CanonicalText());
    }

    [Fact]
    public void BRG_005_MAP_023_an_owned_fob_forms_a_brigade_on_its_hex()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(At(4, 3), game.Brigades.Last().Position);
    }

    [Fact]
    public void BRG_005_MAP_008_an_owned_supply_st_that_is_not_an_fob_does_not_form()
    {
        var game = Seven();
        Loc(game, "supply-1").Owner = "west";
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "is not an HQ or FOB of west");
    }

    [Fact]
    public void BRG_005_MAP_008_an_fob_not_owned_by_the_faction_does_not_form()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Upgraded = true;
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "is not an HQ or FOB of west");
        fob.Owner = "east";
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "is not an HQ or FOB of west");
        AssertRejected(game, new RollBrigadeCommand("west", "hq-east", 3), "is not an HQ or FOB of west");
        AssertRejected(game, new RollBrigadeCommand("west", "nowhere", 3), "is not an HQ or FOB of west");
    }

    [Fact]
    public void BRG_005_a_location_lost_before_confirm_stops_the_confirm()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        fob.Owner = "east";

        AssertRejected(game, new ConfirmBrigadeCommand("west"), "is not an HQ or FOB of west");
    }

    [Fact]
    public void BRG_034_BRG_035_confirm_takes_the_summed_sp_cost_of_the_rolled_sections_from_the_reserve()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));   // a-inf 3 + c-sup 4 + d-art 9
        var reserve = Faction(game, "west").Reserve;
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(reserve - 16, Faction(game, "west").Reserve);
    }

    [Fact]
    public void BRG_034_the_price_is_the_sum_for_a_bigger_brigade_too()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 5));   // 3 + 4 + 9 + 4 + 7
        var reserve = Faction(game, "west").Reserve;
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(reserve - 27, Faction(game, "west").Reserve);
    }

    [Fact]
    public void RES_003_a_reserve_below_the_cost_rejects_confirm_and_changes_nothing()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Faction(game, "west").Reserve = 15;

        AssertRejected(game, new ConfirmBrigadeCommand("west"), "RES-003");
        Assert.Equal(15, Faction(game, "west").Reserve);
        Assert.Equal(2, game.Brigades.Count);
        Assert.NotNull(Faction(game, "west").PendingRoll);

        Faction(game, "west").Reserve = 16;
        Accept(game, new ConfirmBrigadeCommand("west"));
        Assert.Equal(0, Faction(game, "west").Reserve);
    }

    [Fact]
    public void RES_003_rolling_costs_nothing_even_with_an_empty_reserve()
    {
        var game = Seven();
        Faction(game, "west").Reserve = 0;
        Accept(game, new RollBrigadeCommand("west", "hq-west", 5));
        Assert.Equal(0, Faction(game, "west").Reserve);
    }

    [Fact]
    public void BRG_025_P_BRG_07_a_new_brigade_starts_with_the_parameter_sp_and_it_is_not_taken_from_the_reserve()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var reserve = Faction(game, "west").Reserve;
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(7, game.Brigades.Last().SP);
        Assert.Equal(reserve - 16, Faction(game, "west").Reserve);
    }

    [Fact]
    public void BRG_025_the_starting_sp_of_a_new_brigade_is_the_p_brg_07_value_in_the_data()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-07 = 7", "P-BRG-07 = 13"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(13, game.Brigades.Last().SP);
        Assert.Equal(10, ParameterTable.LoadShipped().GetInt("P-BRG-07"));
        Assert.True(ParameterTable.LoadShipped().IsPlaceholder("P-BRG-07"));
    }

    [Fact]
    public void DLV_014_a_missing_or_negative_p_brg_07_fails_at_game_start()
    {
        Assert.Throws<MissingParameterException>(() => NewGame(parameters: Params.Replace("P-BRG-07 = 7\n", "")));
        Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-BRG-07 = 7", "P-BRG-07 = -1")));
    }

    [Fact]
    public void BRG_026_a_free_location_hex_holds_the_new_brigade()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(At(4, 3), game.Brigades.Last().Position);
    }

    [Fact]
    public void BRG_026_an_occupied_location_hex_puts_the_brigade_on_a_free_adjacent_hex()
    {
        var game = Seven();   // the starting Brigade stands on hq-west
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        var formed = game.Brigades.Last();
        Assert.Equal(1, formed.Position.DistanceTo(At(0, 2)));
        Assert.Single(game.Brigades, b => b.Position == formed.Position);
    }

    [Fact]
    public void BRG_026_an_impassable_adjacent_hex_is_skipped_for_the_next_free_passable_one()
    {
        var probe = Seven();
        var neighbours = probe.Map!.Neighbours(At(0, 2));
        var (c, r) = neighbours[0].ToOffset();
        var blocked = MapJson.Replace("\"terrain\":{}", "\"terrain\":{\"mountain\":[[" + c + "," + r + "]]}");
        var game = StartedGame.New(7, MapImporter.Parse(blocked), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.False(game.Map!.IsPassable(neighbours[0]));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(neighbours[1], game.Brigades.Last().Position);
    }

    [Fact]
    public void BRG_026_an_enemy_on_the_hex_also_makes_it_occupied()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        game.AddBrigade(new Brigade(game.TakeBrigadeId(), "east", 0, At(4, 3), new List<Section> { new Section("a-inf", 10) }));
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(1, game.Brigades.Last().Position.DistanceTo(At(4, 3)));
    }

    [Fact]
    public void BRG_026_with_no_free_hex_the_roll_and_the_confirm_are_rejected()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        var around = new List<HexCoord> { At(4, 3) };
        around.AddRange(game.Map!.Neighbours(At(4, 3)));
        Assert.Equal(7, around.Count);
        foreach (var hex in around)
            game.AddBrigade(new Brigade(game.TakeBrigadeId(), "west", 0, hex, new List<Section> { new Section("a-inf", 10) }));
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "BRG-026");
        Assert.Null(Faction(game, "west").PendingRoll);
    }

    [Fact]
    public void BRG_026_a_hex_filled_after_the_roll_makes_the_confirm_fail_and_the_roll_stays()
    {
        var game = Seven();
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        var around = new List<HexCoord> { At(4, 3) };
        around.AddRange(game.Map!.Neighbours(At(4, 3)));
        foreach (var hex in around.Take(6))
            game.AddBrigade(new Brigade(game.TakeBrigadeId(), "west", 0, hex, new List<Section> { new Section("a-inf", 10) }));
        var spare = around[6];
        Accept(game, new RollBrigadeCommand("west", "supply-1", 3));
        game.AddBrigade(new Brigade(game.TakeBrigadeId(), "west", 0, spare, new List<Section> { new Section("a-inf", 10) }));
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "BRG-026");
        Assert.NotNull(Faction(game, "west").PendingRoll);
    }

    [Fact]
    public void BRG_028_BRG_029_BRG_009_no_cap_or_mix_rule_stops_many_brigades_of_any_mix()
    {
        var game = Seven();
        Faction(game, "west").Reserve = 1000;
        var fob = Loc(game, "supply-1");
        fob.Owner = "west";
        fob.Upgraded = true;
        Loc(game, "supply-2").Owner = "west";
        Loc(game, "supply-2").Upgraded = true;
        var seen = new HashSet<string>();
        for (var i = 0; i < 8; i++)
        {
            Accept(game, new RollBrigadeCommand("west", i % 2 == 0 ? "supply-2" : "supply-1", 3 + i % 3));
            foreach (var id in Faction(game, "west").PendingRoll!.SectionTypeIds) seen.Add(id);
            Accept(game, new ConfirmBrigadeCommand("west"));
        }

        Assert.Equal(2 + 8, game.Brigades.Count);
        Assert.Equal(4, seen.Count);
        Assert.Contains(game.Brigades, b => b.Sections.Select(s => s.TypeId).Distinct().Count() > 1);
    }

    [Fact]
    public void BRG_007_OFF_022_a_new_brigade_gets_a_generic_officer_which_is_always_available()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(Officer.Generic, game.Brigades[2].OfficerId);
        Assert.Equal(Officer.Generic, game.Brigades[3].OfficerId);
        Assert.Contains(game.Brigades, b => b.Id == 4);
    }

    [Fact]
    public void BRG_007_an_available_named_officer_chosen_at_confirm_leads_the_brigade_and_leaves_the_roster()
    {
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "moreau", "vance" } });
        var game = NewGame(officers: officers);
        Assert.Equal(new[] { "moreau", "vance" }, game.Officers.Available("west"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west", "moreau"));

        Assert.Equal("moreau", game.Brigades.Last().OfficerId);
        Assert.Equal(new[] { "vance" }, game.Officers.Available("west"));
        Assert.Contains(" officer=moreau", game.CanonicalText());
    }

    [Fact]
    public void BRG_007_an_officer_who_is_not_available_is_rejected_at_confirm_and_the_roll_stays()
    {
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "moreau" } });
        var game = NewGame(officers: officers);
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        AssertRejected(game, new ConfirmBrigadeCommand("west", "ghost"), "not available");
        AssertRejected(game, new ConfirmBrigadeCommand("west", ""), "not available");
        Accept(game, new ConfirmBrigadeCommand("west", "moreau"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        AssertRejected(game, new ConfirmBrigadeCommand("west", "moreau"), "not available");
    }

    [Fact]
    public void OFF_014_BRG_007_a_wounded_officer_is_rejected_at_confirm_and_the_roll_stays()
    {
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "moreau" } });
        var game = NewGame(officers: officers);
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west", "moreau"));
        var led = game.Brigades.Last();
        while (game.Brigades.Contains(led)) game.RemoveSectionFromBrigade(led, 0, wipedOut: true); // a wipe-out wounds the officer
        Assert.Equal(3 + 1, game.Officers.CooldownLeft("west", "moreau")); // in west's own turn, which is counted at its end too (OFF-017, DEC-177)
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        AssertRejected(game, new ConfirmBrigadeCommand("west", "moreau"), "not available");
        Assert.NotNull(Faction(game, "west").PendingRoll);
        AssertRejected(game, new ConfirmBrigadeCommand("west", "moreau"), "not available");
        Accept(game, new ConfirmBrigadeCommand("west", Officer.Generic));
    }

    [Fact]
    public void HIE_005_a_formed_brigade_has_3_to_5_sections_and_one_officer()
    {
        var game = Seven();
        Faction(game, "west").Reserve = 1000;
        foreach (var n in new[] { 3, 4, 5 })
        {
            Accept(game, new RollBrigadeCommand("west", "hq-west", n));
            Accept(game, new ConfirmBrigadeCommand("west"));
            var b = game.Brigades.Last();
            Assert.Equal(n, b.Sections.Count);
            Assert.False(string.IsNullOrEmpty(b.OfficerId));
            Assert.All(b.Sections, s => Assert.Equal(game.SectionTypes!.Get(s.TypeId).Health, s.Health));
        }
    }

    [Fact]
    public void DLV_013_an_out_of_turn_roll_or_confirm_is_rejected()
    {
        var game = Seven();
        AssertRejected(game, new RollBrigadeCommand("east", "hq-east", 3), "turn");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        AssertRejected(game, new ConfirmBrigadeCommand("east"), "turn");
        AssertRejected(game, new ConfirmBrigadeCommand(null), "turn");
    }

    [Fact]
    public void DLV_013_a_roll_or_confirm_outside_the_actions_phase_is_rejected()
    {
        var game = Seven();
        game.Phase = TurnPhase.Income;
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 3), "Actions");
        game.Phase = TurnPhase.Actions;
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        game.Phase = TurnPhase.Income;
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "Actions");
    }

    [Fact]
    public void BRG_037_a_roll_waits_over_the_turn_and_is_still_confirmed_on_the_next_turn_of_its_faction()
    {
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new EndTurnCommand("west"));
        Accept(game, new EndTurnCommand("east"));

        Assert.Equal("west", game.ActiveFaction);
        Accept(game, new ConfirmBrigadeCommand("west"));
        Assert.Equal(3, game.Brigades.Count);
    }

    [Fact]
    public void TEC_008_roll_and_confirm_round_trip_through_json_and_a_log_replays_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        foreach (var command in new ICommand[] { new RollBrigadeCommand("west", "hq-west", 4), new ConfirmBrigadeCommand("west", "moreau"), new ConfirmBrigadeCommand("west") })
        {
            var back = registry.ReadCommand(registry.WriteCommand(command));
            Assert.Equal(command, back);
            Assert.Equal(registry.WriteCommand(command), registry.WriteCommand(back));
        }
        Assert.Equal("{\"count\":4,\"faction\":\"west\",\"location\":\"hq-west\",\"type\":\"rollBrigade\"}", registry.WriteCommand(new RollBrigadeCommand("west", "hq-west", 4)));

        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 5));
        Accept(game, new ConfirmBrigadeCommand("west"));
        Accept(game, new EndTurnCommand("west"));
        var run = registry.ReadLog(registry.WriteLog(7, game.Log));
        var replayed = StartedGame.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(game.Brigades.Count, replayed.Brigades.Count);
    }

    [Fact]
    public void TEC_008_a_bad_roll_json_is_rejected_when_read()
    {
        var registry = CommandRegistry.CreateDefault();
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"rollBrigade\",\"location\":\"hq-west\"}"));
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"rollBrigade\",\"count\":3}"));
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"confirmBrigade\",\"officer\":3}"));
    }

    [Fact]
    public void BRG_037_a_pending_roll_can_be_re_rolled_later_by_replacing_entries_in_place()
    {
        // Shape for the re-roll Story (BRG-003, BRG-037): the pending roll keeps its place and order, and an entry can be replaced.
        var game = Seven();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var roll = Faction(game, "west").PendingRoll!;
        roll.Replace(1, "b-hvy");

        Assert.Equal("a-inf,b-hvy,d-art", Types(roll));
        Assert.Contains("roll=west at=hq-west sections=a-inf,b-hvy,d-art\n", game.CanonicalText());
    }

    // ---- FR1-123: re-roll with rising CP cost (BRG-003, BRG-037, P-BRG-03)
    // Seed 7 draws a-inf c-sup d-art c-sup b-hvy c-sup c-sup b-hvy b-hvy d-art a-inf c-sup (see Seven), worked out in Python.
    // roll 3: a-inf,c-sup,d-art. Hold 0: slots 1,2 get c-sup,b-hvy. Then hold 1: slots 0,2 get c-sup,c-sup. Then hold none: b-hvy,b-hvy,d-art.

    private const string Rich = "P-RES-02 = 100";
    private static GameState RichGame(string baseStep = "base=1 step=1")
        => NewGame(parameters: Params.Replace("P-RES-02 = 2", Rich).Replace("P-BRG-03 = base=1 step=1", "P-BRG-03 = " + baseStep));

    private static void Reroll(GameState g, params int[] held) => Accept(g, new RerollBrigadeCommand("west", held));

    [Fact]
    public void BRG_003_P_BRG_03_the_first_re_roll_costs_base_the_second_base_plus_step_the_third_base_plus_2_steps()
    {
        var game = RichGame("base=2 step=3");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Assert.Equal(100, Faction(game, "west").Cp);

        Reroll(game);
        Assert.Equal(98, Faction(game, "west").Cp);   // base 2
        Reroll(game);
        Assert.Equal(93, Faction(game, "west").Cp);   // base + step = 5
        Reroll(game);
        Assert.Equal(85, Faction(game, "west").Cp);   // base + 2 x step = 8
        Assert.Equal(3, Faction(game, "west").PendingRoll!.RerollCount);
    }

    [Fact]
    public void BRG_003_there_is_no_limit_on_re_rolls_only_lack_of_cp_rejects()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        for (var i = 0; i < 12; i++) Reroll(game, 0);          // costs 1 + 2 + ... + 12 = 78
        Assert.Equal(22, Faction(game, "west").Cp);
        Reroll(game, 0);                                         // the 13th costs 13
        Assert.Equal(9, Faction(game, "west").Cp);

        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 0 }), "BRG-003");  // the 14th costs 14
        Assert.Equal(13, Faction(game, "west").PendingRoll!.RerollCount);
    }

    [Fact]
    public void BRG_003_too_little_cp_rejects_the_re_roll_and_changes_nothing()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-03 = base=1 step=1", "P-BRG-03 = base=3 step=1")); // west holds 2 CP
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 0 }), "3 CP");
        Assert.Equal(2, Faction(game, "west").Cp);
        Assert.Equal("a-inf,c-sup,d-art", Types(Faction(game, "west").PendingRoll!));
    }

    [Fact]
    public void BRG_037_held_sections_are_unchanged_and_every_other_is_replaced_from_the_seeded_source()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var roll = Faction(game, "west").PendingRoll!;

        Reroll(game, 0);
        Assert.Equal("a-inf,c-sup,b-hvy", Types(roll));
        Reroll(game, 1);
        Assert.Equal("c-sup,c-sup,c-sup", Types(roll));
        Reroll(game);
        Assert.Equal("b-hvy,b-hvy,d-art", Types(roll));
    }

    [Fact]
    public void BRG_037_the_held_indexes_are_a_set_so_their_order_does_not_matter()
    {
        Assert.Equal(new RerollBrigadeCommand("west", new[] { 2, 0 }), new RerollBrigadeCommand("west", new[] { 0, 2 }));
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Reroll(game, 2, 0);
        Assert.Equal("a-inf,c-sup,d-art", Types(Faction(game, "west").PendingRoll!)); // slot 1 drew c-sup again
    }

    [Fact]
    public void BRG_037_a_re_roll_with_no_pending_roll_is_rejected()
    {
        var game = RichGame();
        AssertRejected(game, new RerollBrigadeCommand("west", new int[0]), "no rolled Brigade");

        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Accept(game, new ConfirmBrigadeCommand("west"));
        AssertRejected(game, new RerollBrigadeCommand("west", new int[0]), "no rolled Brigade");
    }

    [Fact]
    public void BRG_037_a_hold_that_names_no_rolled_section_or_names_one_twice_is_rejected_and_costs_nothing()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 3 }), "no rolled Section");
        AssertRejected(game, new RerollBrigadeCommand("west", new[] { -1 }), "no rolled Section");
        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 1, 1 }), "twice");
        Assert.Equal(100, Faction(game, "west").Cp);
        Assert.Equal(0, Faction(game, "west").PendingRoll!.RerollCount);
    }

    [Fact]
    public void BRG_034_BRG_037_roll_and_re_roll_cost_no_sp_and_confirm_pays_the_final_sections_price()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Reroll(game, 0);
        Assert.Equal(55, Faction(game, "west").Reserve); // RES-05 = 50 plus 5 income: roll and re-roll cost no SP
        Assert.DoesNotContain(game.Brigades, b => b.Id == 3);

        Accept(game, new ConfirmBrigadeCommand("west"));

        // a-inf 3 + c-sup 4 + b-hvy 7 = 14 SP, paid at confirm.
        Assert.Equal(41, Faction(game, "west").Reserve);
        Assert.Equal(new[] { "a-inf", "c-sup", "b-hvy" }, game.Brigades.Single(b => b.Id == 3).Sections.Select(x => x.TypeId));
    }

    [Fact]
    public void BRG_003_a_new_forming_starts_the_re_roll_count_again_at_0()
    {
        var game = RichGame("base=2 step=3");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Reroll(game); Reroll(game);                      // 2 + 5
        Accept(game, new ConfirmBrigadeCommand("west"));
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Assert.Equal(0, Faction(game, "west").PendingRoll!.RerollCount);
        var cp = Faction(game, "west").Cp;

        Reroll(game);

        Assert.Equal(cp - 2, Faction(game, "west").Cp);  // base again, not base + 2 x step
    }

    [Fact]
    public void BRG_003_the_re_roll_count_is_in_the_hash_only_once_above_0()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Assert.Contains("roll=west at=hq-west sections=a-inf,c-sup,d-art\n", game.CanonicalText());

        Reroll(game, 0, 1);

        Assert.Contains("roll=west at=hq-west sections=a-inf,c-sup,", game.CanonicalText()); // 0 and 1 held; 2 may change
        Assert.Contains(" rerolls=1\n", game.CanonicalText());
    }

    [Fact]
    public void BRG_037_a_re_roll_in_play_that_holds_every_section_is_rejected_with_no_cp_charged()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var cp = Faction(game, "west").Cp;
        var sections = string.Join(",", Faction(game, "west").PendingRoll!.SectionTypeIds);

        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 0, 1, 2 }), "BRG-037");
        Assert.Equal(cp, Faction(game, "west").Cp);
        Assert.Equal(sections, string.Join(",", Faction(game, "west").PendingRoll!.SectionTypeIds));
        Assert.Equal(0, Faction(game, "west").PendingRoll!.RerollCount);
        Reroll(game, 0, 1);
        Reroll(game);
        Assert.Equal(2, Faction(game, "west").PendingRoll!.RerollCount);
    }

    [Fact]
    public void BRG_003_step_0_fails_at_game_start_naming_p_brg_03_and_brg_003()
    {
        var ex = Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-BRG-03 = base=1 step=1", "P-BRG-03 = base=1 step=0")));
        Assert.Contains("P-BRG-03", ex.Message);
        Assert.Contains("BRG-003", ex.Message);
    }

    [Fact]
    public void BRG_003_step_1_loads_and_each_re_roll_costs_one_cp_more_than_the_last()
    {
        var game = RichGame("base=1 step=1");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        var cp = Faction(game, "west").Cp;
        Reroll(game, 0);
        Assert.Equal(cp - 1, Faction(game, "west").Cp);
        Reroll(game, 0);
        Assert.Equal(cp - 1 - 2, Faction(game, "west").Cp);
        Reroll(game, 0);
        Assert.Equal(cp - 1 - 2 - 3, Faction(game, "west").Cp);
    }

    [Fact]
    public void BRG_039_a_roll_dropped_with_its_location_takes_its_re_roll_count_with_it()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Reroll(game, 0);
        Faction(game, "west").PendingRoll = null; // what BRG-039 does when the location is lost

        AssertRejected(game, new RerollBrigadeCommand("west", new int[0]), "no rolled Brigade");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Assert.Equal(0, Faction(game, "west").PendingRoll!.RerollCount);
    }

    [Fact]
    public void DLV_013_an_out_of_turn_re_roll_is_rejected()
    {
        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));

        AssertRejected(game, new RerollBrigadeCommand("east", new int[0]), "not east's turn");
    }

    [Theory]
    [InlineData("P-BRG-03 = 1")]
    [InlineData("P-BRG-03 = step=1 base=1")]
    [InlineData("P-BRG-03 = base=1")]
    [InlineData("P-BRG-03 = base=x step=1")]
    [InlineData("P-BRG-03 = base=-1 step=1")]
    [InlineData("P-BRG-03 = base=1 step=-1")]
    public void DLV_014_a_malformed_p_brg_03_fails_at_game_start(string line)
    {
        Assert.Throws<ParameterFormatException>(() => NewGame(parameters: Params.Replace("P-BRG-03 = base=1 step=1", line)));
    }

    [Fact]
    public void DLV_014_a_missing_p_brg_03_fails_at_game_start_and_the_shipped_value_is_a_placeholder()
    {
        Assert.Throws<MissingParameterException>(() => NewGame(parameters: Params.Replace("P-BRG-03 = base=1 step=1\n", "")));
        var shipped = ParameterTable.LoadShipped();
        Assert.Equal(new Dictionary<string, int> { ["base"] = 1, ["step"] = 1 }, shipped.GetKeyedInts("P-BRG-03", "base", "step"));
        Assert.True(shipped.IsPlaceholder("P-BRG-03"));
    }

    [Fact]
    public void TEC_008_re_roll_round_trips_through_json_and_a_log_replays_to_the_same_sections_and_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var command = new RerollBrigadeCommand("west", new[] { 2, 0 });
        var back = registry.ReadCommand(registry.WriteCommand(command));
        Assert.Equal(command, back);
        Assert.Equal("{\"faction\":\"west\",\"held\":[0,2],\"type\":\"rerollBrigade\"}", registry.WriteCommand(command));
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"rerollBrigade\"}"));
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"rerollBrigade\",\"held\":[\"a\"]}"));
        Assert.ThrowsAny<System.Exception>(() => registry.ReadCommand("{\"type\":\"rerollBrigade\",\"held\":0}"));

        var game = RichGame();
        Accept(game, new RollBrigadeCommand("west", "hq-west", 3));
        Reroll(game, 0);
        Reroll(game, 1);
        var run = registry.ReadLog(registry.WriteLog(7, game.Log));
        var replayed = StartedGame.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson),
            ParameterTable.Parse(Params.Replace("P-RES-02 = 2", Rich)));

        Assert.Equal("c-sup,c-sup,c-sup", Types(Faction(replayed, "west").PendingRoll!));
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }
}
