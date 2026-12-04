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
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"artillery\":{\"class\":\"Artillery\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"recon\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":4,\"health\":4,\"sight\":3,\"capacityContribution\":25,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"terrain\":{\"mountain\":[[1,1]]},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,0]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,3]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[3,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"artillery\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"recon\"]}}}}";

    private const string Params = "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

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


    private static RollBrigadeCommand RollAt(string faction) => new RollBrigadeCommand(faction, "hq-" + faction, 3);

    /// <summary>Picks Generic, rolls at the HQ and confirms for one Faction, with the forming commands (BRG-037).</summary>
    private static void Start(GameState game, string faction, string officer = Officer.Generic)
    {
        Accept(game, new PickOfficerCommand(faction, officer));
        Accept(game, RollAt(faction));
        Accept(game, new ConfirmBrigadeCommand(faction));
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
    public void TRN_005_TRN_040_BRG_038_turn_1_income_is_paid_only_after_every_faction_has_confirmed()
    {
        var game = NewGame();
        Assert.Equal("west", game.ActiveFaction);
        Assert.Equal(5, Faction(game, "west").Reserve);
        Assert.Equal(0, Faction(game, "west").Cp);
        Assert.Equal(TurnPhase.StartOfTurn, game.Phase);
        Start(game, "west");
        Assert.Equal(5, Faction(game, "west").Reserve); // east has not confirmed, so turn 1 has not begun

        Start(game, "east");

        Assert.Equal(10, Faction(game, "west").Reserve);
        Assert.Equal(2, Faction(game, "west").Cp);
        Assert.Equal(5, Faction(game, "east").Reserve);
        Assert.Equal(TurnPhase.Actions, game.Phase);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void BRG_038_normal_commands_are_rejected_until_the_start_is_confirmed()
    {
        var game = NewGame();

        AssertRejected(game, new EndTurnCommand("west"), "setup");
        AssertRejected(game, new AddToTallyCommand(1, "west"), "setup");
        AssertRejected(game, new DistributeSpCommand("west", 1, 1), "setup");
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
    public void BRG_038_pick_officer_is_rejected_once_the_game_has_left_setup()
    {
        var game = NewGame();
        Start(game, "west");
        Start(game, "east");

        AssertRejected(game, new PickOfficerCommand("west", Officer.Generic), "over");
    }

    [Fact]
    public void BRG_038_setup_does_not_wait_for_the_turn_so_either_faction_may_go_first()
    {
        var game = NewGame();
        Assert.Equal("west", game.ActiveFaction);

        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        Accept(game, RollAt("east"));
        AssertRejected(game, new RollBrigadeCommand("mars", "hq-west", 3), "no Faction");
        AssertRejected(game, new RollBrigadeCommand("", "hq-west", 3), "no Faction");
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
        Accept(game, RollAt("west"));
        AssertRejected(game, new ConfirmBrigadeCommand("west", "haig"), "OFF-022"); // a named officer at confirm is checked the same way
        Assert.Null(Faction(game, "west").StartOfficer);
    }

    [Fact]
    public void OFF_022_confirm_without_an_officer_pick_uses_a_generic_officer_even_with_others_unlocked()
    {
        var game = NewGame(Unlocked("foch"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal(Officer.Generic, game.Brigades.Single().OfficerId);
        Assert.Equal(new[] { "foch" }, game.Officers.Available("west"));
    }

    [Fact]
    public void BRG_038_a_confirm_that_names_a_different_officer_than_the_pick_is_rejected()
    {
        var game = NewGame(Unlocked("foch", "haig"));
        Accept(game, new PickOfficerCommand("west", "foch"));
        Accept(game, RollAt("west"));

        AssertRejected(game, new ConfirmBrigadeCommand("west", "haig"), "differs");
        Accept(game, new ConfirmBrigadeCommand("west", "foch"));
        Assert.Equal("foch", game.Brigades.Single().OfficerId);
    }

    // ---- BRG-001, BRG-037, P-BRG-05: the same roll, at the HQ

    [Fact]
    public void BRG_001_roll_stores_p_brg_05_random_roster_sections_from_the_seeded_source()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));

        // Computed in Python (SplitMix64, seed 7, after the first-player draw) over the roster artillery, infantry, recon.
        Assert.Equal("artillery,artillery,artillery", Roll(game, "west"));
        Assert.Equal("hq-west", Faction(game, "west").PendingRoll!.LocationId);
        Assert.Empty(game.Brigades);
        Assert.Equal(5, Faction(game, "west").Reserve);
    }

    [Fact]
    public void BRG_037_BRG_001_in_setup_the_roll_is_p_brg_05_sections_at_the_factions_own_hq()
    {
        var game = NewGame();

        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 4), "BRG-001");
        AssertRejected(game, new RollBrigadeCommand("west", "hq-west", 5), "BRG-001");
        AssertRejected(game, new RollBrigadeCommand("west", "hq-east", 3), "own HQ");
        AssertRejected(game, new RollBrigadeCommand("west", "supply-1", 3), "own HQ");
        AssertRejected(game, new RollBrigadeCommand("west", "nowhere", 3), "own HQ");
    }

    [Fact]
    public void P_BRG_05_the_roll_size_comes_from_the_parameter()
    {
        var game = NewGame(parameters: Params.Replace("P-BRG-05 = 3", "P-BRG-05 = 4"));
        AssertRejected(game, RollAt("west"), "4 Sections");
        Accept(game, new RollBrigadeCommand("west", "hq-west", 4));

        Assert.Equal(4, Faction(game, "west").PendingRoll!.SectionTypeIds.Count);
    }

    [Fact]
    public void BRG_037_a_second_roll_with_one_pending_is_rejected()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));

        AssertRejected(game, RollAt("west"), "confirm it first");
    }

    // ---- BRG-002, BRG-037: re-roll with holds. The first three tests use the shared PendingRoll helpers; the rest use the rerollBrigade command (FR1-123).

    [Fact]
    public void BRG_037_held_sections_are_unchanged_and_the_rest_are_replaced()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        var roll = Faction(game, "west").PendingRoll!;
        Assert.Null(roll.CheckHeld(new[] { 1 }));
        roll.Reroll(game, new[] { 1 });

        // Python: the roll drew artillery x3; the re-roll draws infantry then artillery for slots 0 and 2, in index order.
        Assert.Equal("infantry,artillery,artillery", Roll(game, "west"));
    }

    [Fact]
    public void BRG_037_holding_every_section_changes_nothing_and_draws_nothing()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        var before = game.CanonicalText();
        Faction(game, "west").PendingRoll!.Reroll(game, new[] { 2, 0, 1 });

        Assert.Equal("artillery,artillery,artillery", Roll(game, "west"));
        Assert.Equal(before, game.CanonicalText());
    }

    [Fact]
    public void BRG_037_a_hold_that_names_no_rolled_section_or_names_one_twice_is_not_legal()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        var roll = Faction(game, "west").PendingRoll!;

        Assert.Contains("no rolled Section", roll.CheckHeld(new[] { 3 }));
        Assert.Contains("no rolled Section", roll.CheckHeld(new[] { -1 }));
        Assert.Contains("twice", roll.CheckHeld(new[] { 1, 1 }));
        Assert.Null(roll.CheckHeld(new int[0]));
    }

    [Fact]
    public void BRG_002_BRG_038_DEC_127_a_setup_re_roll_is_free_with_holds_and_charges_nothing_however_often()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        var cp = Faction(game, "west").Cp;
        var reserve = Faction(game, "west").Reserve;
        Assert.Equal(0, cp); // nothing in hand to pay with

        // Python (SplitMix64, seed 7): roll artillery x3, then the draws are infantry artillery infantry artillery recon recon infantry ...
        Accept(game, new RerollBrigadeCommand("west", new[] { 1 }));
        Assert.Equal("infantry,artillery,artillery", Roll(game, "west"));
        Accept(game, new RerollBrigadeCommand("west", new int[0]));
        Assert.Equal("infantry,artillery,recon", Roll(game, "west"));
        Accept(game, new RerollBrigadeCommand("west", new[] { 0, 2 }));
        Assert.Equal("infantry,recon,recon", Roll(game, "west"));

        Assert.Equal(cp, Faction(game, "west").Cp);
        Assert.Equal(reserve, Faction(game, "west").Reserve);
    }

    [Fact]
    public void BRG_040_a_re_rolled_starting_brigade_is_confirmed_free_with_the_re_rolled_sections()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        Accept(game, new RerollBrigadeCommand("west", new[] { 1 }));
        Accept(game, new ConfirmBrigadeCommand("west"));

        var b = game.Brigades.Single();
        Assert.Equal(new[] { "infantry", "artillery", "artillery" }, b.Sections.Select(s => s.TypeId));
        Assert.Equal(5, Faction(game, "west").Reserve);
        Assert.Equal(0, Faction(game, "west").Cp);
    }

    [Fact]
    public void BRG_037_a_setup_re_roll_needs_a_pending_roll_and_a_legal_hold()
    {
        var game = NewGame();

        AssertRejected(game, new RerollBrigadeCommand("west", new int[0]), "no rolled Brigade");
        Accept(game, RollAt("west"));
        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 3 }), "no rolled Section");
        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 0, 0 }), "twice");
        Accept(game, new ConfirmBrigadeCommand("west"));
        AssertRejected(game, new RerollBrigadeCommand("west", new int[0]), "no rolled Brigade");
    }

    [Fact]
    public void BRG_038_the_setup_re_roll_is_in_the_log_and_replays_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var game = NewGame();
        Accept(game, RollAt("west"));
        Accept(game, new RerollBrigadeCommand("west", new[] { 2 }));
        var run = registry.ReadLog(registry.WriteLog(7, game.Log));
        var replayed = GameState.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(Roll(game, "west"), Roll(replayed, "west"));
    }

    // ---- BRG-038: confirm

    [Fact]
    public void BRG_038_confirm_without_a_roll_is_rejected()
    {
        var game = NewGame();

        AssertRejected(game, new ConfirmBrigadeCommand("west"), "no rolled");
        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        AssertRejected(game, new ConfirmBrigadeCommand("east"), "no rolled");
        Assert.Empty(game.Brigades);
    }

    [Fact]
    public void BRG_001_BRG_040_confirm_makes_the_free_starting_brigade_at_the_hq_with_the_picked_officer()
    {
        var game = NewGame(Unlocked("foch", "haig"));
        Accept(game, new PickOfficerCommand("west", "haig"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west"));

        var b = game.Brigades.Single();
        Assert.Equal("west", b.Faction);
        Assert.Equal("haig", b.OfficerId);
        Assert.Equal(90, b.SP);
        Assert.Equal(HexCoord.FromOffset(0, 2), b.Position);
        Assert.Equal(new[] { "artillery", "artillery", "artillery" }, b.Sections.Select(s => s.TypeId));
        Assert.Equal(new[] { "foch" }, game.Officers.Available("west"));
        Assert.Null(Faction(game, "west").PendingRoll);
        Assert.Equal(5, Faction(game, "west").Reserve); // the starting Brigade costs no SP (three artillery Sections cost 30)
    }

    [Fact]
    public void BRG_038_a_faction_cannot_pick_roll_or_confirm_again_after_confirming()
    {
        var game = NewGame(Unlocked("foch"));
        Start(game, "west");

        AssertRejected(game, new PickOfficerCommand("west", "foch"), "already confirmed");
        AssertRejected(game, RollAt("west"), "already confirmed");
        AssertRejected(game, new ConfirmBrigadeCommand("west"), "no rolled");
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
        // First computed independently in Python from the canonical text format and SplitMix64, not from this code.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = NewGame();
        Assert.Equal("6d76dec89b85ad6126b2772f8f1bcb757c4223d4859d07b9e9524ae678298eca", game.ComputeHash());
        Accept(game, new PickOfficerCommand("west", Officer.Generic));
        Accept(game, RollAt("west"));
        Accept(game, RollAt("east"));
        Accept(game, new ConfirmBrigadeCommand("west"));

        Assert.Equal("infantry,artillery,infantry", Roll(game, "east"));
        // Re-pinned from the code in VW1-390: with the new brigades=/number= fields stripped, the text still hashes to the old pin.
        Assert.Equal("91385c6856075b9723cfede1888c05ed83ced6dfaa0308b6ec788f7ea5855122", game.ComputeHash());

        Accept(game, new ConfirmBrigadeCommand("east"));

        Assert.Equal("07f3f6aa063b443f937ffb3caa133b00f25062750ad6a91cbd7c7acf92d8a240", game.ComputeHash());
    }

    [Fact]
    public void BRG_038_an_explicit_generic_at_confirm_after_a_named_pick_is_a_conflict_and_changes_nothing()
    {
        var game = NewGame(Unlocked("foch"));
        Accept(game, new PickOfficerCommand("west", "foch"));
        Accept(game, RollAt("west"));

        AssertRejected(game, new ConfirmBrigadeCommand("west", Officer.Generic), "conflict");
        Assert.False(Faction(game, "west").StartConfirmed);
        Assert.NotNull(Faction(game, "west").PendingRoll);
        Assert.Empty(game.Brigades);
        Accept(game, new ConfirmBrigadeCommand("west", "foch"));
        Assert.Equal("foch", game.Brigades.Single().OfficerId);
    }

    [Fact]
    public void BRG_038_a_named_officer_at_confirm_with_no_pick_is_accepted_and_leads()
    {
        var game = NewGame(Unlocked("foch"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west", "foch"));

        Assert.Equal("foch", game.Brigades.Single().OfficerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OFF_022_no_officer_and_an_explicit_generic_at_confirm_with_no_pick_both_give_a_generic_officer(bool explicitGeneric)
    {
        var game = NewGame(Unlocked("foch"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west", explicitGeneric ? Officer.Generic : null));

        Assert.Equal(Officer.Generic, game.Brigades.Single().OfficerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OFF_022_a_named_pick_leads_whether_the_confirm_names_it_or_names_no_officer(bool named)
    {
        var game = NewGame(Unlocked("foch"));
        Accept(game, new PickOfficerCommand("west", "foch"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west", named ? "foch" : null));

        Assert.Equal("foch", game.Brigades.Single().OfficerId);
    }

    [Fact]
    public void BRG_038_no_officer_is_omitted_from_the_confirm_json_and_differs_from_an_explicit_generic()
    {
        var registry = CommandRegistry.CreateDefault();
        var none = new ConfirmBrigadeCommand("west");
        var generic = new ConfirmBrigadeCommand("west", Officer.Generic);

        Assert.Equal("{\"faction\":\"west\",\"type\":\"confirmBrigade\"}", registry.WriteCommand(none));
        Assert.Equal("{\"faction\":\"west\",\"officer\":\"generic\",\"type\":\"confirmBrigade\"}", registry.WriteCommand(generic));
        Assert.NotEqual(none, generic);
        Assert.Equal(none, registry.ReadCommand(registry.WriteCommand(none)));
        Assert.Equal(generic, registry.ReadCommand(registry.WriteCommand(generic)));
    }

    [Fact]
    public void BRG_037_a_free_setup_re_roll_that_holds_every_section_is_rejected_and_replaces_nothing()
    {
        var game = NewGame();
        Accept(game, RollAt("west"));
        var before = Roll(game, "west");

        AssertRejected(game, new RerollBrigadeCommand("west", new[] { 0, 1, 2 }), "BRG-037");
        Assert.Equal(before, Roll(game, "west"));
        Accept(game, new RerollBrigadeCommand("west", new[] { 0, 1 }));
        Accept(game, new RerollBrigadeCommand("west", new int[0]));
    }

    private static GameState PlayAll(OfficerSetup? officers)
    {
        var game = NewGame(officers);
        Accept(game, new PickOfficerCommand("west", officers == null ? Officer.Generic : "foch"));
        Accept(game, RollAt("west"));
        Accept(game, new ConfirmBrigadeCommand("west"));
        Accept(game, RollAt("east"));
        Accept(game, new PickOfficerCommand("east", Officer.Generic));
        Accept(game, new ConfirmBrigadeCommand("east"));
        Accept(game, new EndTurnCommand(game.ActiveFaction));
        return game;
    }

    [Fact]
    public void BRG_038_every_setup_command_is_in_the_command_log()
    {
        var game = PlayAll(null);

        Assert.Equal(
            new[] { "pickOfficer", "rollBrigade", "confirmBrigade", "rollBrigade", "pickOfficer", "confirmBrigade", "endTurn" },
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
        Accept(game, RollAt("west"));

        var replayed = GameState.Replay(game.Seed, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

        Assert.True(replayed.InSetup);
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void BRG_038_the_hash_changes_with_the_pick_the_roll_and_the_confirm()
    {
        var game = NewGame(Unlocked("foch"));
        var seen = new HashSet<string> { game.ComputeHash() };
        foreach (ICommand c in new ICommand[] { new PickOfficerCommand("west", "foch"), RollAt("west"), new ConfirmBrigadeCommand("west") })
        {
            Accept(game, c);
            Assert.True(seen.Add(game.ComputeHash()), c.Type);
        }
    }

    [Fact]
    public void BRG_038_pick_officer_round_trips_through_json()
    {
        var registry = CommandRegistry.CreateDefault();
        var c = new PickOfficerCommand("west", "foch");

        Assert.Equal(c, registry.ReadCommand(registry.WriteCommand(c)));
        Assert.Equal("{\"faction\":\"west\",\"officer\":\"foch\",\"type\":\"pickOfficer\"}", registry.WriteCommand(c));
    }

    [Fact]
    public void BRG_038_BRG_002_a_pending_roll_in_setup_reports_that_confirm_and_reroll_are_free()
    {
        var game = NewGame();
        Accept(game, PickOfficer("west"));
        Accept(game, RollAt("west"));

        var roll = Forming.Pending(game, "west")!;

        Assert.Equal(0, roll.SpCost);
        Assert.Equal(0, roll.RerollCp);
    }

    private static PickOfficerCommand PickOfficer(string faction) => new PickOfficerCommand(faction, Officer.Generic);
}
