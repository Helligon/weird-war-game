using System.Collections.Generic;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>FR1-201: the setup phase for the starting Brigade (BRG-038, BRG-001, BRG-002, BRG-037, OFF-022, P-BRG-05).</summary>
public class StartSetupTests
{
    // Roster in id order: artillery, infantry, recon.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}," +
        "\"artillery\":{\"class\":\"Artillery\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2}," +
        "\"recon\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":4,\"health\":4,\"sight\":3,\"capacityContribution\":25,\"consumptionPerHex\":1}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"terrain\":{\"mountain\":[[1,1]]},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,0]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,3]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[3,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"artillery\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"recon\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20";

    private static OfficerSetup Unlocked(params string[] west)
        => new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = west });

    private static GameState NewGame(OfficerSetup? officers = null, string parameters = Params)
        => new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters), officers);

    private static FactionState Faction(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static string Roll(GameState g, string faction) => string.Join(",", Faction(g, faction).PendingRoll!.SectionTypeIds);

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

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

    /// <summary>Picks Generic, rolls and confirms for one Faction.</summary>
    private static void Start(GameState game, string faction, string officer = Officer.Generic)
    {
        Accept(game, new PickOfficerCommand(faction, officer));
        Accept(game, new RollStartCommand(faction));
        Accept(game, new ConfirmStartCommand(faction));
    }

    // ---- BRG-038: the phase

    [Fact]
    public void BRG_038_a_new_game_is_in_the_setup_phase_with_no_brigades()
    {
        var game = NewGame();

        Assert.True(game.InSetup);
        Assert.Empty(game.Brigades);
        Assert.Contains("setup=open\n", game.CanonicalText());
    }

    [Fact]
    public void BRG_038_normal_commands_are_rejected_until_the_start_is_confirmed()
    {
        var game = NewGame();

        AssertRejected(game, new EndTurnCommand("west"), "setup");
        AssertRejected(game, new AddToTallyCommand(1, "west"), "setup");
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 3), "setup");
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "setup");
        Start(game, "west");
        AssertRejected(game, new EndTurnCommand("west"), "setup"); // east has not confirmed yet
        Assert.True(game.InSetup);
    }

    [Fact]
    public void BRG_038_the_game_leaves_setup_when_every_faction_has_confirmed()
    {
        var game = NewGame();
        Start(game, "west");
        Assert.True(game.InSetup);
        Start(game, "east");

        Assert.False(game.InSetup);
        Assert.DoesNotContain("setup", game.CanonicalText());
        Accept(game, new EndTurnCommand(game.ActiveFaction));
    }

    [Fact]
    public void BRG_038_setup_commands_are_rejected_once_the_game_has_left_setup()
    {
        var game = NewGame();
        Start(game, "west");
        Start(game, "east");

        AssertRejected(game, new PickOfficerCommand("west", Officer.Generic), "over");
        AssertRejected(game, new RollStartCommand("west"), "over");
        AssertRejected(game, new RerollStartCommand("west", new[] { 0 }), "over");
        AssertRejected(game, new ConfirmStartCommand("west"), "over");
    }

    [Fact]
    public void BRG_038_setup_does_not_wait_for_the_turn_so_either_faction_may_go_first()
    {
        var game = NewGame();
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        Accept(game, new RollStartCommand("east"));
        AssertRejected(game, new RollStartCommand("mars"), "no Faction");
        AssertRejected(game, new RollStartCommand(""), "no Faction");
    }

    // ---- BRG-038, BRG-001, OFF-022: pick officer

    [Fact]
    public void OFF_022_a_generic_officer_or_any_unlocked_officer_can_be_picked()
    {
        var game = NewGame(Unlocked("foch", "haig"));

        Accept(game, new PickOfficerCommand("west", Officer.Generic));
        Accept(game, new PickOfficerCommand("west", "haig"));
        Assert.Equal("haig", Faction(game, "west").StartOfficer);
        Accept(game, new PickOfficerCommand("west", "foch"));
        Assert.Equal("foch", Faction(game, "west").StartOfficer);
    }

    [Fact]
    public void BRG_001_a_locked_or_unavailable_named_officer_is_rejected()
    {
        var game = NewGame(Unlocked("foch"));

        AssertRejected(game, new PickOfficerCommand("west", "haig"), "OFF-022");   // not unlocked
        AssertRejected(game, new PickOfficerCommand("east", "foch"), "OFF-022");   // unlocked for another Faction
        AssertRejected(game, new PickOfficerCommand("west", ""), "OFF-022");
        Assert.Null(Faction(game, "west").StartOfficer);
    }

    [Fact]
    public void BRG_038_a_faction_with_nothing_unlocked_can_still_pick_a_generic_officer()
    {
        var game = NewGame();

        Accept(game, new PickOfficerCommand("west", Officer.Generic));
        AssertRejected(game, new PickOfficerCommand("west", "foch"));
    }

    // ---- BRG-001, P-BRG-05: roll

    [Fact]
    public void BRG_001_roll_stores_p_brg_05_random_roster_sections_from_the_seeded_source()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));

        // Computed in Python (SplitMix64, seed 7, after the first-player draw) over the roster artillery, infantry, recon.
        Assert.Equal("artillery,artillery,artillery", Roll(game, "west"));
        Assert.Equal("hq-west", Faction(game, "west").PendingRoll!.LocationId);
        Assert.Empty(game.Brigades);
        Assert.Equal(5, Faction(game, "east").Reserve);
        Assert.Equal(10, Faction(game, "west").Reserve);
    }

    [Fact]
    public void P_BRG_05_the_roll_size_comes_from_the_parameter()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-05 = 3", "P-BRG-05 = 4"));
        Accept(game, new RollStartCommand("west"));

        Assert.Equal(4, Faction(game, "west").PendingRoll!.SectionTypeIds.Count);
    }

    [Fact]
    public void BRG_037_a_second_roll_with_one_pending_is_rejected()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));

        AssertRejected(game, new RollStartCommand("west"), "re-roll");
    }

    // ---- BRG-002, BRG-037: re-roll with holds

    [Fact]
    public void BRG_037_held_sections_are_unchanged_and_the_rest_are_replaced()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));
        Accept(game, new RerollStartCommand("west", new[] { 1 }));

        // Python: the roll drew artillery x3; the re-roll draws infantry then artillery for slots 0 and 2, in index order.
        Assert.Equal("infantry,artillery,artillery", Roll(game, "west"));
    }

    [Fact]
    public void BRG_037_holding_every_section_changes_nothing_and_draws_nothing()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));
        var before = game.CanonicalText();
        Accept(game, new RerollStartCommand("west", new[] { 2, 0, 1 }));

        Assert.Equal("artillery,artillery,artillery", Roll(game, "west"));
        Assert.Contains("random=" + Between(before, "random="), game.CanonicalText());
    }

    private static string Between(string text, string key)
    {
        var start = text.IndexOf(key) + key.Length;
        return text.Substring(start, text.IndexOf('\n', start) - start);
    }

    [Fact]
    public void BRG_037_a_hold_that_names_no_rolled_section_or_names_one_twice_is_rejected()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));

        AssertRejected(game, new RerollStartCommand("west", new[] { 3 }), "no rolled Section");
        AssertRejected(game, new RerollStartCommand("west", new[] { -1 }), "no rolled Section");
        AssertRejected(game, new RerollStartCommand("west", new[] { 1, 1 }), "twice");
    }

    [Fact]
    public void BRG_037_re_roll_with_no_pending_roll_is_rejected()
    {
        var game = NewGame();

        AssertRejected(game, new RerollStartCommand("west", new int[0]), "no rolled");
    }

    [Fact]
    public void BRG_002_a_starting_re_roll_costs_no_cp_or_sp_and_no_count_limits_it()
    {
        var game = NewGame();
        Accept(game, new RollStartCommand("west"));
        var cp = Faction(game, "west").Cp;
        var reserve = Faction(game, "west").Reserve;
        for (var i = 0; i < 25; i++) Accept(game, new RerollStartCommand("west", i % 2 == 0 ? new[] { 0 } : new int[0]));

        Assert.Equal(cp, Faction(game, "west").Cp);
        Assert.Equal(reserve, Faction(game, "west").Reserve);
        Assert.Equal(26, game.Log.Count);
    }

    [Fact]
    public void BRG_002_a_re_roll_after_the_faction_has_confirmed_is_rejected()
    {
        var game = NewGame();
        Start(game, "west");

        AssertRejected(game, new RerollStartCommand("west", new int[0]));
    }

    // ---- BRG-038: confirm

    [Fact]
    public void BRG_038_confirm_without_an_officer_or_without_a_roll_is_rejected()
    {
        var game = NewGame();
        AssertRejected(game, new ConfirmStartCommand("west"), "officer");
        Accept(game, new RollStartCommand("west"));
        AssertRejected(game, new ConfirmStartCommand("west"), "officer");
        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        AssertRejected(game, new ConfirmStartCommand("east"), "rolled");
        Assert.Empty(game.Brigades);
    }

    [Fact]
    public void BRG_001_confirm_makes_the_starting_brigade_at_the_hq_with_the_picked_officer_and_takes_them_from_the_roster()
    {
        var game = NewGame(Unlocked("foch", "haig"));
        Accept(game, new PickOfficerCommand("west", "haig"));
        Accept(game, new RollStartCommand("west"));
        Accept(game, new RerollStartCommand("west", new[] { 1 }));
        Accept(game, new ConfirmStartCommand("west"));

        var b = game.Brigades.Single();
        Assert.Equal("west", b.Faction);
        Assert.Equal("haig", b.OfficerId);
        Assert.Equal(90, b.SP);
        Assert.Equal(HexCoord.FromOffset(0, 2), b.Position);
        Assert.Equal(new[] { "infantry", "artillery", "artillery" }, b.Sections.Select(s => s.TypeId));
        Assert.Equal(new[] { 10, 6, 6 }, b.Sections.Select(s => s.Health));
        Assert.Equal(new[] { "foch" }, game.Officers.Available("west"));
        Assert.Null(Faction(game, "west").PendingRoll);
        Assert.Equal(10, Faction(game, "west").Reserve); // the starting Brigade is free
    }

    [Fact]
    public void BRG_038_a_faction_cannot_pick_roll_or_confirm_again_after_confirming()
    {
        var game = NewGame(Unlocked("foch"));
        Start(game, "west");

        AssertRejected(game, new PickOfficerCommand("west", "foch"), "already confirmed");
        AssertRejected(game, new RollStartCommand("west"), "already confirmed");
        AssertRejected(game, new ConfirmStartCommand("west"), "already confirmed");
    }

    [Fact]
    public void BRG_021_a_starting_size_above_the_p_brg_01_maximum_fails_at_game_start()
    {
        var parameters = Params.Replace("P-BRG-05 = 3", "P-BRG-05 = 4").Replace("min=3 max=5", "min=3 max=3");

        var e = Assert.Throws<ParameterFormatException>(() => NewGame(parameters: parameters));
        Assert.Contains("BRG-021", e.Message);
        NewGame(parameters: Params.Replace("P-BRG-05 = 3", "P-BRG-05 = 5")); // equal to the maximum is fine
    }

    // ---- BRG-038: pins, log and replay

    [Fact]
    public void BRG_038_the_state_hash_during_and_after_setup_is_pinned()
    {
        // Computed independently in Python from the canonical text format and SplitMix64, not from this code.
        var game = NewGame();
        Accept(game, new PickOfficerCommand("west", Officer.Generic));
        Accept(game, new RollStartCommand("west"));
        Accept(game, new RerollStartCommand("west", new[] { 1 }));
        Accept(game, new RollStartCommand("east"));
        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        Accept(game, new ConfirmStartCommand("west"));

        Assert.Equal("infantry,artillery,recon", Roll(game, "east"));
        Assert.Equal("8dafebefa3ce351d9bc79d4a34a2bac664fe131d4c0c74bf0d11b076b95d63b8", game.ComputeHash());

        Accept(game, new ConfirmStartCommand("east"));

        Assert.Equal("ac6c44aed65a0d0f7c8fa99ebf08bfa45f26dd583ecebc5be8ea313ce048aaba", game.ComputeHash());
    }

    private static GameState PlayAll(OfficerSetup? officers)
    {
        var game = NewGame(officers);
        Accept(game, new PickOfficerCommand("west", officers == null ? Officer.Generic : "foch"));
        Accept(game, new RollStartCommand("west"));
        Accept(game, new RerollStartCommand("west", new[] { 0, 2 }));
        Accept(game, new RerollStartCommand("west", new[] { 1 }));
        Accept(game, new ConfirmStartCommand("west"));
        Accept(game, new RollStartCommand("east"));
        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        Accept(game, new ConfirmStartCommand("east"));
        Accept(game, new EndTurnCommand(game.ActiveFaction));
        return game;
    }

    [Fact]
    public void BRG_038_every_setup_command_is_in_the_command_log()
    {
        var game = PlayAll(null);

        Assert.Equal(
            new[] { "pickOfficer", "rollStart", "rerollStart", "rerollStart", "confirmStart", "rollStart", "pickOfficer", "confirmStart", "endTurn" },
            game.Log.Entries.Select(e => e.Command.Type));
    }

    [Fact]
    public void BRG_038_the_seed_and_the_command_log_alone_replay_to_the_same_hash()
    {
        var game = PlayAll(null);
        var registry = CommandRegistry.CreateDefault();
        var run = registry.ReadLog(registry.WriteLog(game.Seed, game.Log)); // a save or a join: seed and log text only

        var replayed = GameState.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.False(replayed.InSetup);
    }

    [Fact]
    public void BRG_038_a_named_starting_officer_replays_with_the_same_unlocked_list_and_no_starting_argument()
    {
        var unlocked = Unlocked("foch", "haig");
        var game = PlayAll(unlocked);
        var registry = CommandRegistry.CreateDefault();
        var run = registry.ReadLog(registry.WriteLog(game.Seed, game.Log));

        var replayed = GameState.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), unlocked);

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal("foch", replayed.Brigades.Single(b => b.Faction == "west").OfficerId);
    }

    [Fact]
    public void BRG_038_a_log_cut_during_setup_replays_to_a_state_still_in_setup()
    {
        var game = NewGame();
        Accept(game, new PickOfficerCommand("west", Officer.Generic));
        Accept(game, new RollStartCommand("west"));
        Accept(game, new RerollStartCommand("west", new[] { 2 }));

        var replayed = GameState.Replay(game.Seed, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.True(replayed.InSetup);
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void BRG_038_the_hash_changes_with_the_pick_the_roll_and_the_confirm()
    {
        var game = NewGame(Unlocked("foch"));
        var seen = new HashSet<string> { game.ComputeHash() };
        foreach (ICommand c in new ICommand[] { new PickOfficerCommand("west", "foch"), new RollStartCommand("west"), new RerollStartCommand("west", new[] { 0 }), new ConfirmStartCommand("west") })
        {
            Accept(game, c);
            Assert.True(seen.Add(game.ComputeHash()), c.Type);
        }
    }

    [Fact]
    public void BRG_038_each_setup_command_round_trips_through_json()
    {
        var registry = CommandRegistry.CreateDefault();
        foreach (ICommand c in new ICommand[]
        {
            new PickOfficerCommand("west", "foch"), new RollStartCommand("west"), new RerollStartCommand("west", new[] { 2, 0 }),
            new RerollStartCommand("west", new int[0]), new ConfirmStartCommand("west"),
        })
            Assert.Equal(c, registry.ReadCommand(registry.WriteCommand(c)));
        Assert.Equal("{\"faction\":\"west\",\"held\":[2,0],\"type\":\"rerollStart\"}", registry.WriteCommand(new RerollStartCommand("west", new[] { 2, 0 })));
        Assert.NotEqual(new RerollStartCommand("west", new[] { 2, 0 }), new RerollStartCommand("west", new[] { 0, 2 }));
    }
}
