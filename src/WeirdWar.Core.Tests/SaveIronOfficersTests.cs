using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// SV1-261: saving on the campaign map and storing the Iron Officers flag (CMP-010, CMP-011, CMP-003, OFF-009, CMP-014).
/// Interim (Q-92 open): the flag is a header field of the save, not part of the state hash and not a log entry.
/// </summary>
public class SaveIronOfficersTests
{
    private static readonly CommandRegistry Registry = CommandRegistry.CreateDefault();

    private static GameState Load(string save) =>
        Registry.LoadSave(save, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Cards());

    private static string SaveOf(GameState g) => Registry.WriteSave(g, "front.json");

    private static GameState New(bool? iron)
    {
        var officers = iron == null ? new OfficerSetup(new Dictionary<string, IReadOnlyList<string>>()) : SaveTests.Unlocked(iron.Value);
        return new GameState(7, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), officers, SaveTests.Cards());
    }

    [Fact]
    public void CMP_003_a_new_campaign_game_reads_Iron_Officers_on_when_created_with_it_and_off_otherwise()
    {
        Assert.True(New(true).IronOfficers);
        Assert.False(New(false).IronOfficers);
        Assert.False(New(null).IronOfficers);
        Assert.False(new GameState(7, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params)).IronOfficers);
        Assert.False(new GameState(7).IronOfficers);
    }

    [Fact]
    public void CMP_003_the_flag_of_a_game_does_not_change_when_the_callers_setup_is_built_again()
    {
        var game = New(true);
        _ = New(false);
        Assert.True(game.IronOfficers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OFF_009_the_flag_survives_save_and_load(bool iron)
    {
        var game = SaveTests.Played(ironOfficers: iron);
        var loaded = Load(SaveOf(game));

        Assert.Equal(iron, loaded.IronOfficers);
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        Assert.Equal(SaveOf(game), SaveOf(loaded));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CMP_011_a_loaded_save_reports_the_single_slot_only_when_Iron_Officers_is_on(bool iron)
    {
        Assert.Equal(iron, Load(SaveOf(SaveTests.Played(ironOfficers: iron))).SingleSaveSlotApplies);
        Assert.Equal(iron, SaveTests.Played(ironOfficers: iron).SingleSaveSlotApplies);
    }

    [Fact]
    public void CMP_014_the_flag_is_in_the_header_and_is_not_a_log_entry_and_not_in_the_state_hash()
    {
        var off = SaveTests.Played(ironOfficers: false);
        var on = SaveTests.Played(ironOfficers: true);

        Assert.Equal(off.ComputeHash(), on.ComputeHash());
        Assert.Equal(off.CanonicalText(), on.CanonicalText());
        Assert.Equal(off.Log.Count, on.Log.Count);
        var header = (Dictionary<string, object?>)Json.Parse(SaveOf(on))!;
        Assert.Equal(true, header["ironOfficers"]);
        Assert.DoesNotContain("ironOfficers", string.Join("", on.Log.Entries.Select(e => Registry.WriteCommand(e.Command))));
    }

    [Fact]
    public void CMP_011_editing_the_flag_in_the_text_is_read_as_written_because_it_is_a_header_field_not_checked_against_the_log()
    {
        var game = SaveTests.Played(ironOfficers: false);
        var edited = SaveOf(game).Replace("\"ironOfficers\":false", "\"ironOfficers\":true");
        Assert.NotEqual(SaveOf(game), edited);

        var loaded = Load(edited);
        Assert.True(loaded.IronOfficers);
        Assert.True(loaded.SingleSaveSlotApplies);
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());

        var back = SaveOf(SaveTests.Played(ironOfficers: true)).Replace("\"ironOfficers\":true", "\"ironOfficers\":false");
        Assert.False(Load(back).IronOfficers);
    }

    [Theory]
    [InlineData("\"ironOfficers\":false,", "")]
    [InlineData("\"ironOfficers\":false", "\"ironOfficers\":\"yes\"")]
    [InlineData("\"ironOfficers\":false", "\"ironOfficers\":0")]
    public void CMP_014_a_save_with_the_flag_missing_or_not_true_or_false_is_Malformed(string from, string to)
    {
        var text = SaveOf(SaveTests.Played()).Replace(from, to);
        Assert.NotEqual(SaveOf(SaveTests.Played()), text);
        var e = Assert.Throws<SaveLoadException>(() => Load(text));
        Assert.Equal(SaveLoadError.Malformed, e.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CMP_010_a_save_succeeds_at_every_step_of_setup_and_play_and_loads_to_the_same_hash(bool iron)
    {
        var game = New(iron);
        var steps = 0;
        void SaveAndLoad()
        {
            var text = SaveOf(game);
            var loaded = Load(text);
            Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
            Assert.Equal(iron, loaded.IronOfficers);
            steps++;
        }
        SaveAndLoad(); // before any command
        Assert.True(game.ApplyCommand(new PickOfficerCommand("west", "foch")).Accepted); SaveAndLoad();
        Assert.True(game.ApplyCommand(new PickOfficerCommand("east", Officer.Generic)).Accepted); SaveAndLoad();
        foreach (var f in new[] { "west", "east" })
        {
            Assert.True(game.ApplyCommand(new RollBrigadeCommand(f, "hq-" + f, 3)).Accepted); SaveAndLoad(); // mid-setup
            Assert.True(game.ApplyCommand(new RerollBrigadeCommand(f)).Accepted); SaveAndLoad();
            Assert.True(game.ApplyCommand(new ConfirmBrigadeCommand(f)).Accepted); SaveAndLoad();
        }
        Assert.True(game.ApplyCommand(new EndTurnCommand(game.ActiveFaction)).Accepted); SaveAndLoad(); // after end turn
        while (game.Battles.Count == 0)
        {
            var faction = game.ActiveFaction!;
            var mine = game.Brigades.Single(b => b.Faction == faction);
            var theirs = game.Brigades.Single(b => b.Faction != faction);
            var next = mine.Position.Neighbours().OrderBy(n => n.DistanceTo(theirs.Position)).First();
            var path = next.DistanceTo(theirs.Position) == 1 ? new[] { next, theirs.Position } : new[] { next }; // TRN-008: within reach, walk and attack
            Assert.True(game.ApplyCommand(new MoveBrigadeCommand(faction, mine.Id, path)).Accepted); SaveAndLoad(); // mid-turn
            if (game.Battles.Count == 0) { Assert.True(game.ApplyCommand(new EndTurnCommand(faction)).Accepted); SaveAndLoad(); } // BIN-014
        }
        Assert.True(steps > 15);
    }

    [Fact]
    public void CMP_010_interim_a_game_with_a_pending_battle_saves_and_loads_with_the_same_battle_and_hash()
    {
        foreach (var iron in new[] { false, true })
        {
            var game = SaveTests.Played(ironOfficers: iron);
            var battle = Assert.Single(game.Battles);

            var loaded = Load(SaveOf(game));

            var again = Assert.Single(loaded.Battles);
            Assert.Equal(battle.AttackerId, again.AttackerId);
            Assert.Equal(battle.DefenderId, again.DefenderId);
            Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        }
    }

    [Fact]
    public void CMP_010_a_save_holds_no_state_from_a_battle_because_the_core_holds_none()
    {
        var game = SaveTests.Played();
        Assert.NotEmpty(game.Battles);

        var header = (Dictionary<string, object?>)Json.Parse(SaveOf(game))!;
        Assert.Equal(new[] { "dataVersion", "entries", "format", "ironOfficers", "map", "seed", "stateHash", "unlockedOfficers" }, header.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("attacker", SaveOf(game).ToLowerInvariant());
        Assert.DoesNotContain("battle", SaveOf(game).ToLowerInvariant());
    }
}
