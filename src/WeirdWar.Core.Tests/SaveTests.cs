using System.Globalization;
using System.Text.RegularExpressions;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>SV1-259: writing a save, the game definition plus the command log (CMP-014, BRG-038, DLV-013, TEC-008, TEC-018, TEC-019).</summary>
public class SaveTests
{
    internal const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    internal const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    internal const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    // First derived independently in Python (scratchpad sv259.py), which first reproduces the digests pinned in CardTests.PinnedText.
    // The two data versions were re-pinned from the code in AR1-379 (only the parameter digest changed), so they are not an independent check.
    private const string MapDigest = "9e42203dc85df636af50dbd2072184e378bafb5e4b3c8c8c1f089dcb0262202b";
    private const string DataVersionWithCards = "1e2ee49b8d4dec7ab63f1a199a0da110c0c74a2ea28503ebd541a872815425c9";
    private const string DataVersionNoCards = "642c8e206435cdaa028547289f87fcef594ad315d0ed9779f85445c7c7c2aff1";

    internal static OfficerSetup Unlocked(bool ironOfficers = false) => new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "foch", "haig" } }, ironOfficers);

    internal static CardTable Cards() => CardTable.Load(Path.Combine(AppContext.BaseDirectory, "data", "test-cards.json"));

    internal static GameState Played(bool withCards = true, bool ironOfficers = false, string? parameterText = null)
    {
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameterText ?? Params), Unlocked(ironOfficers), withCards ? Cards() : null);
        Assert.True(game.ApplyCommand(new PickOfficerCommand("west", "foch")).Accepted);
        Assert.True(game.ApplyCommand(new PickOfficerCommand("east", Officer.Generic)).Accepted);
        foreach (var f in new[] { "west", "east" })
        {
            Assert.True(game.ApplyCommand(new RollBrigadeCommand(f, "hq-" + f, 3)).Accepted);
            Assert.True(game.ApplyCommand(new RerollBrigadeCommand(f)).Accepted);
            Assert.True(game.ApplyCommand(new ConfirmBrigadeCommand(f)).Accepted);
        }
        Assert.True(game.ApplyCommand(new EndTurnCommand(game.ActiveFaction)).Accepted);
        PlayTurns(game, withCards);
        return game;
    }

    /// <summary>
    /// SV1-261 (carried from the #260 review): several turns of real play, not just setup and one end turn. Each turn the active Faction plays a Card
    /// it can afford (when the game has Cards), moves its Brigade one hex toward the enemy's, and ends the turn, until one attacks the other and a
    /// battle is pending on the campaign map (CRD-008, DEC-121).
    /// </summary>
    internal static void PlayTurns(GameState game, bool withCards = true)
    {
        for (var turn = 0; turn < 12 && game.Battles.Count == 0; turn++)
        {
            var faction = game.ActiveFaction!;
            var f = game.Factions.Single(x => x.Id == faction);
            if (withCards && f.Hand.Count > 0 && game.Cards!.TryGet(f.Hand[0], out var card) && card.CpCost <= f.Cp)
                Assert.True(game.ApplyCommand(new PlayCardCommand(faction, f.Hand[0])).Accepted);
            var mine = game.Brigades.Single(b => b.Faction == faction);
            var theirs = game.Brigades.Single(b => b.Faction != faction);
            var next = mine.Position.Neighbours().OrderBy(n => n.DistanceTo(theirs.Position)).First();
            var path = next.DistanceTo(theirs.Position) == 1 ? new[] { next, theirs.Position } : new[] { next }; // TRN-008: within reach, walk and attack
            Assert.True(game.ApplyCommand(new MoveBrigadeCommand(faction, mine.Id, path)).Accepted);
            if (game.Battles.Count == 0) Assert.True(game.ApplyCommand(new EndTurnCommand(faction)).Accepted); // BIN-014
        }
        Assert.NotEmpty(game.Battles);
    }

    private static Dictionary<string, object?> Parse(string save) => (Dictionary<string, object?>)Json.Parse(save)!;

    [Fact]
    public void CMP_014_the_header_holds_the_seed_the_map_name_and_digest_and_the_data_version()
    {
        var save = Parse(CommandRegistry.CreateDefault().WriteSave(Played(), "front.json"));

        Assert.Equal("weirdwar.save.v1", save["format"]);
        Assert.Equal("7", save["seed"]);
        var map = (Dictionary<string, object?>)save["map"]!;
        Assert.Equal("front.json", map["name"]);
        Assert.Equal(MapDigest, map["digest"]);
        Assert.Equal(DataVersionWithCards, save["dataVersion"]);
    }

    [Fact]
    public void CMP_014_a_game_without_Cards_has_another_data_version()
    {
        var save = Parse(CommandRegistry.CreateDefault().WriteSave(Played(false), "front.json"));
        Assert.Equal(DataVersionNoCards, save["dataVersion"]);
    }

    [Fact]
    public void CMP_014_the_map_digest_in_the_header_equals_the_digest_of_the_map()
    {
        var game = Played();
        var map = (Dictionary<string, object?>)Parse(CommandRegistry.CreateDefault().WriteSave(game, "front.json"))["map"]!;
        Assert.Equal(game.Map!.Digest(), map["digest"]);
    }

    [Fact]
    public void CMP_014_the_save_holds_the_log_and_the_unlocked_officers_but_not_the_map_or_the_parameter_values()
    {
        var game = Played();
        var text = CommandRegistry.CreateDefault().WriteSave(game, "front.json");
        var save = Parse(text);

        var unlocked = (Dictionary<string, object?>)save["unlockedOfficers"]!;
        Assert.Equal(new object?[] { "foch", "haig" }, ((List<object?>)unlocked["west"]!).ToArray());
        Assert.Equal(game.Log.Count, ((List<object?>)save["entries"]!).Count);
        foreach (var absent in new[] { "locations", "\"width\"", "\"setup\"", "P-SUP-01", "P-BRG-09", "0.75", "capacityContribution" })
            Assert.DoesNotContain(absent, text);
    }

    [Fact]
    public void BRG_038_the_accepted_setup_commands_are_in_the_log_and_the_unlocked_officers_are_not_a_log_entry()
    {
        var game = Played();
        var entries = (List<object?>)Parse(CommandRegistry.CreateDefault().WriteSave(game, "front.json"))["entries"]!;

        var types = entries.Select(e => (string)((Dictionary<string, object?>)((Dictionary<string, object?>)e!)["command"]!)["type"]!).ToList();
        Assert.Equal(new[] { "pickOfficer", "pickOfficer", "rollBrigade", "rerollBrigade", "confirmBrigade", "rollBrigade", "rerollBrigade", "confirmBrigade", "endTurn" }, types.Take(9));
        Assert.Contains("moveBrigade", types.Skip(9));
        Assert.Contains("playCard", types.Skip(9));
        Assert.DoesNotContain("foch", types);
        Assert.Equal(game.Log.Count, entries.Count);
    }

    [Fact]
    public void DLV_013_a_rejected_command_is_not_in_the_saved_log()
    {
        var game = Played();
        var logBefore = game.Log.Count;
        var before = game.ComputeHash();
        var rejected = game.ApplyCommand(new RollBrigadeCommand("west", "hq-west", 3));
        Assert.False(rejected.Accepted);
        Assert.Equal(before, game.ComputeHash());

        var entries = (List<object?>)Parse(CommandRegistry.CreateDefault().WriteSave(game, "front.json"))["entries"]!;
        Assert.True(logBefore > 9);
        Assert.Equal(logBefore, entries.Count);
    }

    [Fact]
    public void CMP_014_TEC_008_the_header_holds_the_state_hash_of_the_game_when_it_was_saved()
    {
        var game = Played();
        var registry = CommandRegistry.CreateDefault();
        var hash = (string)Parse(registry.WriteSave(game, "front.json"))["stateHash"]!;
        Assert.Equal(game.ComputeHash(), hash);
        Assert.Matches("^[0-9a-f]{64}$", hash);

        var battle = Assert.Single(game.Battles); // BIN-014: settle it before play goes on
        var attacker = game.ActiveFaction!;
        var defender = game.Brigades.Single(b => b.Id == battle.DefenderId).Faction;
        Assert.True(game.ApplyCommand(new ChooseBattleCommand(defender, battle.AttackerId, DefenderChoice.Fight)).Accepted);
        Assert.True(game.ApplyCommand(new ReinforceCommand(defender, battle.AttackerId, null)).Accepted);
        Assert.True(game.ApplyCommand(new ReinforceCommand(attacker, battle.AttackerId, null)).Accepted);
        Assert.True(game.ApplyCommand(new BattleResultCommand(game.ActiveFaction!, battle.AttackerId, BattleOutcome.Draw, new SectionLoss[0])).Accepted);
        Assert.True(game.ApplyCommand(new EndTurnCommand(game.ActiveFaction!)).Accepted);
        Assert.NotEqual(hash, (string)Parse(registry.WriteSave(game, "front.json"))["stateHash"]!);
    }

    [Fact]
    public void CMP_014_two_games_with_the_same_inputs_save_to_identical_text_whatever_the_culture()
    {
        var registry = CommandRegistry.CreateDefault();
        var first = registry.WriteSave(Played(), "front.json");
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal(first, registry.WriteSave(Played(), "front.json"));
        }
        finally { CultureInfo.CurrentCulture = old; }
        Assert.Equal(first, registry.WriteSave(Played(), "front.json"));
    }

    [Fact]
    public void TEC_019_the_save_holds_no_floating_point_numbers_and_no_percentages()
    {
        // The parameters hold 0.75, 0.25, 0.10 and 0.20, but they are not copied into the save (CMP-014).
        var text = CommandRegistry.CreateDefault().WriteSave(Played(), "front.json");
        // The 64-digit hex digests may hold an "e" between digits, so they are taken out first.
        var withoutDigests = Regex.Replace(text, "[0-9a-f]{64}", "");
        Assert.DoesNotMatch(new Regex(@"\d\.\d|\d[eE][-+]?\d|%"), withoutDigests);
    }

    [Fact]
    public void CMP_014_reading_a_save_back_with_ReadLog_gives_the_same_seed_and_entries()
    {
        var registry = CommandRegistry.CreateDefault();
        var game = Played();
        var run = registry.ReadLog(registry.WriteSave(game, "front.json"));

        Assert.Equal(7UL, run.Seed);
        Assert.Equal(game.Log.Count, run.Log.Count);
        for (var i = 0; i < game.Log.Count; i++)
        {
            Assert.Equal(game.Log.Entries[i].Step, run.Log.Entries[i].Step);
            Assert.Equal(registry.WriteCommand(game.Log.Entries[i].Command), registry.WriteCommand(run.Log.Entries[i].Command));
        }
        var replayed = GameState.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Unlocked(), Cards());
        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void CMP_014_a_replayed_game_saves_the_same_text_as_the_original()
    {
        var registry = CommandRegistry.CreateDefault();
        var game = Played();
        var replayed = GameState.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Unlocked(), Cards());
        Assert.Equal(registry.WriteSave(game, "front.json"), registry.WriteSave(replayed, "front.json"));
    }

    // SV1-267: the state hash after the three commands below. First derived independently in Python (scratchpad sv267.py, re-derived after BS1 in sv283.py), which first reproduces the old
    // pin and the digests above, then builds the canonical state text (seeded random, deck shuffle, chained log digest) and hashes it. It is not read back from C#.
    // The Iron Officers flag is not in the state text (OFF-009 interim), so the flag-on save holds the same value.
    // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
    private const string PinnedStateHash = "943a40d7a3bf9f8e8349cd546bd5d065b52e547d315824c4f2c8089c00df409e";

    // First derived independently in Python (scratchpad sv267.py, from sv261.py with the state hash added), which first reproduces the old pin without it.
    // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
    private const string PinnedSave =
        "{\"dataVersion\":\"" + DataVersionWithCards + "\",\"entries\":[" +
        "{\"command\":{\"faction\":\"west\",\"officer\":\"foch\",\"type\":\"pickOfficer\"},\"step\":0}," +
        "{\"command\":{\"faction\":\"east\",\"officer\":\"generic\",\"type\":\"pickOfficer\"},\"step\":1}," +
        "{\"command\":{\"count\":3,\"faction\":\"west\",\"location\":\"hq-west\",\"type\":\"rollBrigade\"},\"step\":2}]," +
        "\"format\":\"weirdwar.save.v1\",\"ironOfficers\":false,\"map\":{\"digest\":\"" + MapDigest + "\",\"name\":\"front.json\"}," +
        "\"seed\":\"7\",\"stateHash\":\"" + PinnedStateHash + "\",\"unlockedOfficers\":{\"west\":[\"foch\",\"haig\"]}}";

    // The same text with the flag true, written out in full from sv267.py (not PinnedSave.Replace).
    // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
    // The state hash was re-pinned in RB4-640: the flag is hashed when on (CMP-014).
    private const string PinnedSaveIronOn =
        "{\"dataVersion\":\"1e2ee49b8d4dec7ab63f1a199a0da110c0c74a2ea28503ebd541a872815425c9\",\"entries\":[" +
        "{\"command\":{\"faction\":\"west\",\"officer\":\"foch\",\"type\":\"pickOfficer\"},\"step\":0}," +
        "{\"command\":{\"faction\":\"east\",\"officer\":\"generic\",\"type\":\"pickOfficer\"},\"step\":1}," +
        "{\"command\":{\"count\":3,\"faction\":\"west\",\"location\":\"hq-west\",\"type\":\"rollBrigade\"},\"step\":2}]," +
        "\"format\":\"weirdwar.save.v1\",\"ironOfficers\":true,\"map\":{\"digest\":\"9e42203dc85df636af50dbd2072184e378bafb5e4b3c8c8c1f089dcb0262202b\",\"name\":\"front.json\"}," +
        "\"seed\":\"7\",\"stateHash\":\"6750b0009dc2906f7ede55c0eaa0021de16f35fd76879bf433aeb7a150eafdb2\",\"unlockedOfficers\":{\"west\":[\"foch\",\"haig\"]}}";

    [Fact]
    public void CMP_014_the_save_text_is_exactly_the_pinned_text_with_sorted_keys_and_no_embedded_map()
    {
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Unlocked(), Cards());
        Assert.True(game.ApplyCommand(new PickOfficerCommand("west", "foch")).Accepted);
        Assert.True(game.ApplyCommand(new PickOfficerCommand("east", Officer.Generic)).Accepted);
        Assert.True(game.ApplyCommand(new RollBrigadeCommand("west", "hq-west", 3)).Accepted);

        Assert.Equal(PinnedSave, CommandRegistry.CreateDefault().WriteSave(game, "front.json"));
    }

    [Fact]
    public void CMP_011_the_save_text_with_Iron_Officers_on_is_its_own_pinned_text_with_the_flag_true_and_its_own_state_hash()
    {
        // First derived independently in Python (sv267.py): the same text with "ironOfficers":true.
        // Re-pinned from the code in AR1-379 (only the parameter digest changed), so the current value is not an independent check.
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Unlocked(true), Cards());
        Assert.True(game.ApplyCommand(new PickOfficerCommand("west", "foch")).Accepted);
        Assert.True(game.ApplyCommand(new PickOfficerCommand("east", Officer.Generic)).Accepted);
        Assert.True(game.ApplyCommand(new RollBrigadeCommand("west", "hq-west", 3)).Accepted);

        Assert.Equal(PinnedSaveIronOn, CommandRegistry.CreateDefault().WriteSave(game, "front.json"));
    }

    [Fact]
    public void BRG_038_a_later_change_to_the_callers_officer_lists_does_not_change_the_saved_unlocked_officers()
    {
        var west = new List<string> { "foch", "haig" };
        var setup = new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["west"] = west });
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), setup, Cards());
        var before = CommandRegistry.CreateDefault().WriteSave(game, "front.json");
        west.Add("joffre");
        Assert.Equal(before, CommandRegistry.CreateDefault().WriteSave(game, "front.json"));
    }

    [Fact]
    public void CMP_014_ReadLog_names_both_formats_it_accepts()
    {
        var e = Assert.Throws<JsonException>(() => CommandRegistry.CreateDefault().ReadLog("{\"format\":\"x\",\"seed\":\"1\",\"entries\":[]}"));
        Assert.Contains(CommandRegistry.LogFormat, e.Message);
        Assert.Contains(CommandRegistry.SaveFormat, e.Message);
    }
}
