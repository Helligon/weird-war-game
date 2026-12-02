using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class DesertionTests
{
    // Same 12 x 8 map and parameters as UpkeepTests. Seed 7 gives west the first turn. Brigade 1 is east, brigade 2 is west
    // (both on their HQ with 90 SP, so neither deserts). West's HQ claims radius 2, so (0,2) is inside and (5,5) is outside.
    // Types: "big" has 20 maximum health, "inf" 10 (5 Units of 2) and "small" 3. Every draw below was worked out independently in
    // Python (SplitMix64 from seed 7, one draw for the first Faction, then one draw of 0 to 10000 per Section):
    //   draws  376  813 9249 6812 5566 1239 ...  give losses for a maximum health of 20:  3 3 4 4 4 3 ...
    //   and for a maximum health of 10: 2 each time, and for 3: 1 each time.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"big\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":2,\"maxUnits\":10,\"health\":20,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}," +
        "\"inf\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":2,\"maxUnits\":5,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}," +
        "\"small\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":3,\"health\":3,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[0,2]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[7,4]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[9,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}}}}";

    private const string Upkeep = "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3";
    private static string Params(string upkeep = Upkeep, string startingSp = "90")
        => "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-05 = 3\nP-BRG-09 = " + startingSp + "\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2" +
           " major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\n" + upkeep;

    private static GameState NewGame(string? parameters = null)
        => new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters ?? Params()));

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static Brigade Add(GameState g, string faction, int id, int sp, HexCoord at, params (string Type, int Health)[] sections)
    {
        var b = new Brigade(id, faction, sp, at, sections.Select(s => new Section(s.Type, s.Health)).ToList());
        ((List<Brigade>)g.Brigades).Add(b);
        return b;
    }

    private static int[] Healths(Brigade b) => b.Sections.Select(s => s.Health).ToArray();

    // ---- UPK-009

    [Fact]
    public void UPK_009_a_brigade_with_0_SP_inside_territory_suffers_desertion()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 20), ("big", 20), ("big", 20));

        EndTurn(game);

        Assert.Equal(new[] { 17, 17, 16 }, Healths(b));
        Assert.Equal(0, b.SP);
    }

    [Fact]
    public void UPK_009_a_brigade_with_1_SP_or_more_does_not()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 1, At(0, 2), ("big", 20), ("big", 20), ("big", 20));

        EndTurn(game);

        Assert.Equal(new[] { 20, 20, 20 }, Healths(b));
        Assert.Equal(1, b.SP);
    }

    // ---- UPK-004

    [Fact]
    public void UPK_004_upkeep_that_takes_the_brigade_to_0_SP_is_followed_by_desertion_in_the_same_End_phase()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 1, At(5, 5), ("big", 20), ("big", 20), ("big", 20)); // pays 1, left at 0

        EndTurn(game);

        Assert.Equal(0, b.SP);
        Assert.Equal(new[] { 17, 17, 16 }, Healths(b));
    }

    [Fact]
    public void UPK_004_a_brigade_that_cannot_pay_suffers_desertion()
    {
        var game = NewGame(Params("P-UPK-01 = 0\nP-UPK-02 = infantry=3 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3"));
        var b = Add(game, "west", 3, 1, At(5, 5), ("big", 20), ("big", 20), ("big", 20)); // owes 3, has 1

        EndTurn(game);

        Assert.Equal(0, b.SP);
        Assert.Equal(new[] { 17, 17, 16 }, Healths(b));
    }

    // ---- UPK-005, P-UPK-03

    [Fact]
    public void UPK_005_every_section_loses_its_own_amount_of_2_to_4_from_a_max_health_of_20()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 20), ("big", 20), ("big", 20), ("big", 20), ("big", 20));

        EndTurn(game);

        // Losses 3 3 4 4 4 (Python), each between 2 and 4, and not all alike.
        Assert.Equal(new[] { 17, 17, 16, 16, 16 }, Healths(b));
    }

    [Fact]
    public void UPK_005_a_section_of_3_max_health_loses_at_least_1()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("small", 3), ("small", 3), ("small", 3));

        EndTurn(game);

        Assert.Equal(new[] { 2, 2, 2 }, Healths(b));
    }

    [Fact]
    public void UPK_005_the_share_is_of_maximum_health_not_of_current_health()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 10), ("big", 10), ("big", 10)); // max 20, current 10: loses 3 3 4, not 1 or 2

        EndTurn(game);

        Assert.Equal(new[] { 7, 7, 6 }, Healths(b));
    }

    [Fact]
    public void P_UPK_03_the_bounds_come_from_the_data_and_the_share_is_rounded_up()
    {
        var rules = NewGame().UpkeepRules!;
        Assert.Equal(2, rules.LossFor(20, 0));       // 10% of 20, exactly 2
        Assert.Equal(3, rules.LossFor(20, 5000));    // 15% of 20, exactly 3
        Assert.Equal(4, rules.LossFor(20, 10000));   // 20% of 20
        Assert.Equal(1, rules.LossFor(3, 0));        // 0.3 rounds up to 1
        Assert.Equal(1, rules.LossFor(3, 10000));    // 0.6 rounds up to 1
        Assert.Equal(1, rules.LossFor(1, 0));

        var wide = new UpkeepRules(ParameterTable.Parse(Params("P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.50 max=0.75")));
        Assert.Equal(10, wide.LossFor(20, 0));
        Assert.Equal(15, wide.LossFor(20, 10000));
        Assert.Equal(13, wide.LossFor(20, 4001));    // 0.5 + 0.25 * 0.4001 = 0.600025 of 20 is 12.0005, up to 13
    }

    [Fact]
    public void P_UPK_03_a_missing_or_bad_value_fails_when_the_game_starts()
    {
        const string head = "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2";
        Assert.Throws<MissingParameterException>(() => NewGame(Params(head)));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = min=0.10")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = max=0.20 min=0.10")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = min=0.30 max=0.20")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = min=0 max=0.20")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = min=0.10 max=1.50")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params(head + "\nP-UPK-03 = min=ten max=0.20")));
    }

    [Fact]
    public void P_UPK_03_the_shipped_value_loads_as_a_placeholder()
    {
        var shipped = ParameterTable.LoadShipped();

        Assert.NotNull(new UpkeepRules(shipped));
        Assert.True(shipped.IsPlaceholder("P-UPK-03"));
        Assert.Equal("min=0.10 max=0.20", shipped.Get("P-UPK-03"));
    }

    // ---- UPK-010

    [Fact]
    public void UPK_010_a_brigade_that_ends_two_turns_at_0_SP_suffers_desertion_at_each()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 20), ("big", 20), ("big", 20));

        EndTurn(game); // west: draws 3 3 4
        Assert.Equal(new[] { 17, 17, 16 }, Healths(b));
        EndTurn(game); // east: nothing
        Assert.Equal(new[] { 17, 17, 16 }, Healths(b));
        EndTurn(game); // west again: draws 4 4 3
        Assert.Equal(new[] { 13, 13, 13 }, Healths(b));
    }

    [Fact]
    public void UPK_010_a_section_whose_health_is_no_more_than_the_loss_is_removed()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 4), ("big", 3), ("big", 2)); // losses 3 3 4

        EndTurn(game);

        Assert.Equal(new[] { 1 }, Healths(b)); // 4 -> 1 stays; 3 (not above 3) and 2 go
        Assert.Contains(b, game.Brigades);
    }

    [Fact]
    public void UPK_010_a_brigade_whose_last_section_is_removed_is_disbanded()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("big", 3));

        EndTurn(game);

        Assert.DoesNotContain(b, game.Brigades);
        Assert.Equal(new[] { 1, 2 }, game.Brigades.Select(x => x.Id).OrderBy(x => x).ToArray());
    }

    // ---- UPK-006, HIE-010

    [Fact]
    public void UPK_006_the_unit_count_of_a_section_falls_with_its_health_rounded_up()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), ("inf", 9), ("inf", 10), ("inf", 10)); // 5 Units each; max 10 loses 2 each

        Assert.Equal(5, game.SectionTypes!.UnitsOf(b.Sections[0]));
        EndTurn(game);

        Assert.Equal(new[] { 7, 8, 8 }, Healths(b));
        Assert.Equal(new[] { 4, 4, 4 }, b.Sections.Select(s => game.SectionTypes!.UnitsOf(s)).ToArray()); // 7 health is 3.5 Units, up to 4
    }

    // ---- UPK-008

    [Fact]
    public void UPK_008_only_the_Brigades_of_the_Faction_whose_turn_ends_suffer_desertion()
    {
        var game = NewGame();
        var west = Add(game, "west", 3, 0, At(0, 2), ("big", 20), ("big", 20), ("big", 20));
        var east = Add(game, "east", 4, 0, At(11, 5), ("big", 20), ("big", 20), ("big", 20));

        EndTurn(game); // west's turn ends
        Assert.Equal(new[] { 17, 17, 16 }, Healths(west));
        Assert.Equal(new[] { 20, 20, 20 }, Healths(east));

        EndTurn(game); // east's turn ends: its draws follow west's (4 4 3)
        Assert.Equal(new[] { 17, 17, 16 }, Healths(west));
        Assert.Equal(new[] { 16, 16, 17 }, Healths(east));
    }

    // ---- TEC-008

    [Fact]
    public void TEC_008_the_hash_after_a_desertion_turn_is_pinned()
    {
        // Pinned value computed independently in Python from the canonical text format and the seeded draws, not from this code.
        var game = NewGame();
        Add(game, "west", 3, 1, At(5, 5), ("big", 20), ("big", 20), ("big", 20));
        EndTurn(game);

        Assert.Contains("brigade=3 faction=west sp=0 sections=big:17,big:17,big:16 at=5,5\n", game.CanonicalText());
        Assert.Equal("fe313340da33ff37951d4aa7b931c04bff714414bca7fb493c7a0f031931db74", game.ComputeHash());
    }

    [Fact]
    public void TEC_008_replaying_the_same_command_log_gives_the_same_hash()
    {
        // Both starting Brigades have 0 SP, so each desertion happens through real commands.
        var game = NewGame(Params(startingSp: "0"));
        EndTurn(game);
        EndTurn(game);
        EndTurn(game);
        Assert.Equal(new[] { 6, 6, 6 }, Healths(game.Brigades.Single(b => b.Id == 2)));
        Assert.Equal(new[] { 8, 8, 8 }, Healths(game.Brigades.Single(b => b.Id == 1)));

        var replayed = GameState.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params(startingSp: "0")));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }
}
