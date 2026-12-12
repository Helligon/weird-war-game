using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// SV1-261: saving on the campaign map and storing the Iron Officers flag (CMP-010, CMP-011, CMP-003, OFF-009, CMP-014).
/// The flag is a header field of the save and not a log entry; when on, it is also part of the state hash.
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
    public void CMP_014_the_flag_is_in_the_header_and_in_the_state_hash_only_when_on_and_is_not_a_log_entry()
    {
        var off = SaveTests.Played(ironOfficers: false);
        var on = SaveTests.Played(ironOfficers: true);

        Assert.NotEqual(off.ComputeHash(), on.ComputeHash());
        Assert.DoesNotContain("ironofficers", off.CanonicalText());
        Assert.Equal(off.CanonicalText(), on.CanonicalText().Replace("ironofficers\n", ""));
        Assert.Equal(off.Log.Count, on.Log.Count);
        var header = (Dictionary<string, object?>)Json.Parse(SaveOf(on))!;
        Assert.Equal(true, header["ironOfficers"]);
        Assert.DoesNotContain("ironOfficers", string.Join("", on.Log.Entries.Select(e => Registry.WriteCommand(e.Command))));
    }

    [Theory]
    [InlineData(false, "false", "true")]
    [InlineData(true, "true", "false")]
    public void CMP_014_a_save_with_the_flag_edited_is_rejected(bool iron, string from, string to)
    {
        var text = SaveOf(SaveTests.Played(ironOfficers: iron));
        var edited = text.Replace("\"ironOfficers\":" + from, "\"ironOfficers\":" + to);
        Assert.NotEqual(text, edited);

        var e = Assert.Throws<SaveLoadException>(() => Load(edited));
        Assert.Equal(SaveLoadError.HashMismatch, e.Error);
    }

    [Fact]
    public void OFF_010_CMP_014_a_save_with_a_wounded_Officer_loads_to_the_same_game()
    {
        // P-OFF-02 differs from P-OFF-04, so the count shows which one is used.
        var parameters = SaveTests.Params + "\nP-OFF-02 = 2";
        var game = SaveTests.Played(parameterText: parameters);
        var battle = Assert.Single(game.Battles);
        var led = game.Brigades.Single(b => b.OfficerId == "foch");
        var defender = game.Brigades.Single(b => b.Id == battle.DefenderId).Faction;
        var attacker = game.Brigades.Single(b => b.Id == battle.AttackerId).Faction;
        foreach (var command in new ICommand[]
        {
            new ChooseBattleCommand(defender, battle.AttackerId, DefenderChoice.Fight),
            new ReinforceCommand(defender, battle.AttackerId, null),
            new ReinforceCommand(attacker, battle.AttackerId, null),
            new BattleResultCommand(attacker, battle.AttackerId, BattleOutcome.Draw, new SectionLoss[0], fallenOfficers: new[] { led.Id }),
        })
        {
            var result = game.ApplyCommand(command);
            Assert.True(result.Accepted, result.Reason);
        }

        var loaded = Registry.LoadSave(SaveOf(game), MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson),
            ParameterTable.Parse(parameters), SaveTests.Cards());

        Assert.Equal(new[] { "foch" }, loaded.Officers.Wounded(led.Faction));
        // P-OFF-02 = 2 further turns of the owner's own (OFF-017, DEC-177). The fallen officer's Brigade is the attacker's and the battle is in the attacker's turn, so the turn it fell in is not counted: 2 + 1.
        Assert.Equal(3, loaded.Officers.CooldownLeft(led.Faction, "foch"));
        Assert.Equal(Officer.Generic, loaded.Brigades.Single(b => b.Id == led.Id).OfficerId);
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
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
