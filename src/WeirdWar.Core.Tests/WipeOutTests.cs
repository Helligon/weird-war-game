using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class WipeOutTests
{
    // Same 12 x 8 map and parameters as UpkeepTests. Seed 7 gives west the first turn. Brigade 1 is east, brigade 2 is west
    // (both on their HQ with 90 SP, so neither deserts). West's HQ claims radius 2, so (0,2) is inside and (5,5) is outside.
    // Types: "big" has 20 maximum health, "inf" 10 (5 Units of 2) and "small" 3. Every draw below was worked out independently in
    // Python (SplitMix64 from seed 7, one draw for the first Faction, then one even draw per Section over ceil(min x max health) to
    // ceil(max x max health), UPK-005 as revised by DEC-126): for a maximum health of 3 the range is 1 to 1, so the loss is 1.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"big\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":2,\"maxUnits\":10,\"health\":20,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"inf\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":2,\"maxUnits\":5,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"small\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":3,\"health\":3,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[0,2]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[7,4]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[9,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}}}}";

    private const string Upkeep = "P-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";
    private static string Params(string upkeep = Upkeep, string startingSp = "90")
        => "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = " + startingSp + "\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2" +
           " major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\n" + upkeep;

    private static GameState NewGame(string? parameters = null)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters ?? Params()));

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static void EndTurn(GameState g, HexCoord moveTo)
    {
        var b = g.Brigades.Single(x => x.Faction == g.ActiveFaction);
        var r = g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, b.Id, new[] { moveTo })); Assert.True(r.Accepted, r.Reason);
        EndTurn(g);
    }
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static Brigade Add(GameState g, string faction, int id, int sp, HexCoord at, string officer, params (string Type, int Health)[] sections)
    {
        var b = new Brigade(id, faction, sp, at, sections.Select(s => new Section(s.Type, s.Health)).ToList(), officer);
        ((List<Brigade>)g.Brigades).Add(b);
        return b;
    }

    // ---- FR1-202: a Brigade that desertion wipes out wounds its officer (UPK-004, OFF-014, OFF-017, BRG-023, P-OFF-04)
    // Every "small" Section has 3 maximum health, so desertion takes 1 from it; a Section at 1 health is removed.

    private static readonly (string, int)[] Doomed = { ("small", 1), ("small", 1), ("small", 1) };

    private static GameState WipedOut(string officer, string? parameters = null)
    {
        var game = NewGame(parameters);
        Add(game, "west", 3, 0, At(0, 2), officer, Doomed);
        EndTurn(game); // west ends its turn: upkeep, then desertion
        return game;
    }

    [Fact]
    public void UPK_004_BRG_023_desertion_to_0_Sections_wipes_the_Brigade_out_and_disbands_it()
    {
        var game = WipedOut("haig");

        Assert.DoesNotContain(game.Brigades, b => b.Id == 3);
        // Not a chosen disband: the officer did not come straight back.
        Assert.DoesNotContain("haig", game.Officers.Available("west"));
        Assert.False(game.Officers.IsAvailable("west", "haig"));
    }

    [Fact]
    public void OFF_014_a_wiped_out_Brigades_named_officer_is_wounded_for_the_data_cooldown()
    {
        var game = WipedOut("haig");

        Assert.Equal(new[] { "haig" }, game.Officers.Wounded("west"));
        Assert.Equal(3, game.Officers.CooldownLeft("west", "haig"));
        Assert.Empty(game.Officers.Wounded("east"));
    }

    [Fact]
    public void OFF_017_P_OFF_04_the_wounded_officer_returns_after_3_turns_and_not_before()
    {
        var game = WipedOut("haig"); // west's turn ended with the wipe-out; east is active

        for (var own = 1; own <= 3; own++)
        {
            Assert.False(game.Officers.IsAvailable("west", "haig"), "still wounded before own turn " + own + " ends");
            EndTurn(game); // east's turn ends: west's cooldown must not move
            Assert.Equal(4 - own, game.Officers.CooldownLeft("west", "haig"));
            EndTurn(game); // west's turn ends
        }

        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
        Assert.Empty(game.Officers.Wounded("west"));
        Assert.Equal(0, game.Officers.CooldownLeft("west", "haig"));
    }

    [Fact]
    public void P_OFF_04_the_cooldown_comes_from_the_data_not_the_code()
    {
        var game = WipedOut("haig", Params().Replace("P-OFF-04 = 3", "P-OFF-04 = 1"));

        Assert.Equal(1, game.Officers.CooldownLeft("west", "haig"));
        EndTurn(game);
        EndTurn(game);

        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
    }

    [Fact]
    public void P_OFF_04_a_missing_or_bad_value_fails_at_game_start()
    {
        Assert.Throws<MissingParameterException>(() => NewGame(Params().Replace("\nP-OFF-04 = 3", "")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params().Replace("P-OFF-04 = 3", "P-OFF-04 = 0")));
        Assert.Throws<ParameterFormatException>(() => NewGame(Params().Replace("P-OFF-04 = 3", "P-OFF-04 = three")));
    }

    [Fact]
    public void BRG_023_a_chosen_disband_returns_the_officer_straight_away_and_does_not_wound()
    {
        var game = NewGame();
        var source = Add(game, "west", 3, 5, At(3, 3), "haig", ("inf", 10));
        var target = Add(game, "west", 4, 5, At(4, 3), Officer.Generic, ("inf", 10), ("inf", 10));

        Assert.True(game.ApplyCommand(new TransferSectionCommand("west", source.Id, 0, target.Id)).Accepted);

        Assert.DoesNotContain(game.Brigades, b => b.Id == 3);
        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
        Assert.Empty(game.Officers.Wounded("west"));
    }

    [Fact]
    public void UPK_004_desertion_that_leaves_a_Section_does_not_wound_the_officer()
    {
        var game = NewGame();
        var b = Add(game, "west", 3, 0, At(0, 2), "haig", ("small", 1), ("inf", 10), ("inf", 10));

        EndTurn(game);

        Assert.Equal(2, b.Sections.Count);
        Assert.Contains(game.Brigades, x => x.Id == 3);
        Assert.Empty(game.Officers.Wounded("west"));
        Assert.Empty(game.Officers.Available("west")); // still leading
    }

    [Fact]
    public void OFF_022_a_wiped_out_Generic_Officer_is_not_wounded_and_has_no_cooldown()
    {
        var game = WipedOut(Officer.Generic);

        Assert.Empty(game.Officers.Wounded("west"));
        Assert.Equal(0, game.Officers.CooldownLeft("west", Officer.Generic));
        Assert.Empty(game.Officers.Available("west"));
        Assert.True(game.Officers.IsAvailable("west", Officer.Generic));
        Assert.DoesNotContain("wounded=", game.CanonicalText());
    }

    [Fact]
    public void TEC_008_a_wounded_officer_and_its_cooldown_are_in_the_hash()
    {
        var a = WipedOut("haig");
        var generic = WipedOut(Officer.Generic);

        Assert.Contains("\nwounded=west:haig=3\n", a.CanonicalText());
        Assert.NotEqual(generic.ComputeHash(), a.ComputeHash());

        var before = a.ComputeHash();
        EndTurn(a); // east ends: west's count is unchanged
        EndTurn(a); // west ends: 2 left
        Assert.Contains("\nwounded=west:haig=2\n", a.CanonicalText());
        Assert.NotEqual(before, a.ComputeHash());
    }

    [Fact]
    public void TEC_008_a_wipe_out_replays_from_the_command_log_to_the_same_hash()
    {
        // Setup Brigades of "small" Sections at 0 SP lose 1 health each at every End phase, so west is wiped out at its third turn, by real commands only.
        var map = MapJson.Replace("\"inf\"", "\"small\"");
        var parameters = Params(startingSp: "0");
        var officers = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "haig" } });
        var leaders = new Dictionary<string, string> { ["west"] = "haig" };
        var game = StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters), officers, leaders);
        // MAP-039: a Brigade on its own HQ heals at the start of its turn, which would undo the loss, so each Brigade steps off its HQ first (by command, so the replay does the same).
        EndTurn(game, At(0, 1));
        EndTurn(game, At(11, 6));
        for (var i = 0; i < 3; i++) EndTurn(game);
        Assert.DoesNotContain(game.Brigades, b => b.Faction == "west");
        Assert.Contains("\nwounded=west:haig=3\n", game.CanonicalText());

        var replayed = StartedGame.Replay(7, game.Log, MapImporter.Parse(map), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters), officers, leaders);

        Assert.Equal(game.CanonicalText(), replayed.CanonicalText());
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }
}
