using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>SV1-260: loading a save by replaying its log, and rejecting a mismatch (CMP-014, BRG-038, DLV-013, TEC-008, TEC-019).</summary>
public class SaveLoadTests
{
    private static readonly CommandRegistry Registry = CommandRegistry.CreateDefault();

    private static GameState Load(string save, string? mapJson = null, string? parameters = null, bool cards = true) =>
        Registry.LoadSave(save, MapImporter.Parse(mapJson ?? SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson),
            ParameterTable.Parse(parameters ?? SaveTests.Params), cards ? SaveTests.Cards() : null);

    private static string SaveOf(GameState g) => Registry.WriteSave(g, "front.json");

    private static GameState MidSetup()
    {
        var game = new GameState(7, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Unlocked(), SaveTests.Cards());
        Assert.True(game.ApplyCommand(new PickOfficerCommand("west", "foch")).Accepted);
        Assert.True(game.ApplyCommand(new RollBrigadeCommand("west", "hq-west", 3)).Accepted);
        return game;
    }

    private static SaveLoadException Rejected(Func<GameState> load, SaveLoadError error)
    {
        var e = Assert.Throws<SaveLoadException>(load);
        Assert.Equal(error, e.Error);
        return e;
    }

    [Fact]
    public void CMP_014_a_loaded_save_has_the_hash_and_log_of_the_saved_game()
    {
        var game = SaveTests.Played();
        var loaded = Load(SaveOf(game));

        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        Assert.Equal(game.Log.Count, loaded.Log.Count);
        for (var i = 0; i < game.Log.Count; i++)
        {
            Assert.Equal(game.Log.Entries[i].Step, loaded.Log.Entries[i].Step);
            Assert.Equal(Registry.WriteCommand(game.Log.Entries[i].Command), Registry.WriteCommand(loaded.Log.Entries[i].Command));
        }
        Assert.Equal(SaveOf(game), SaveOf(loaded));
    }

    [Fact]
    public void CMP_014_a_loaded_game_is_rebuilt_by_replay_so_it_is_not_the_saved_object()
    {
        var game = SaveTests.Played();
        var loaded = Load(SaveOf(game));
        Assert.NotSame(game, loaded);
        Assert.NotSame(game.Log, loaded.Log);
    }

    [Fact]
    public void CMP_014_a_loaded_game_and_the_original_reach_the_same_hash_after_each_further_command()
    {
        var game = SaveTests.Played();
        var loaded = Load(SaveOf(game));
        var faction = game.ActiveFaction!;
        var other = faction == "west" ? "east" : "west";
        ICommand[] next =
        {
            new EndTurnCommand(faction),
            new EndTurnCommand(other),
            new EndTurnCommand(faction),
        };
        foreach (var c in next)
        {
            Assert.Equal(game.ApplyCommand(c).Accepted, loaded.ApplyCommand(c).Accepted);
            Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        }
    }

    [Fact]
    public void BRG_038_a_save_made_during_setup_loads_with_the_pick_and_the_pending_roll_and_setup_continues()
    {
        var game = MidSetup();
        var loaded = Load(SaveOf(game));

        Assert.True(loaded.InSetup);
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        Assert.Equal(game.CanonicalText(), loaded.CanonicalText());
        foreach (var g in new[] { game, loaded })
        {
            Assert.True(g.ApplyCommand(new RerollBrigadeCommand("west")).Accepted);
            Assert.True(g.ApplyCommand(new ConfirmBrigadeCommand("west")).Accepted);
            Assert.True(g.ApplyCommand(new PickOfficerCommand("east", Officer.Generic)).Accepted);
        }
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
    }

    [Fact]
    public void BRG_038_the_unlocked_officers_come_from_the_save_and_a_pick_of_a_named_officer_replays()
    {
        var game = SaveTests.Played();
        var loaded = Load(SaveOf(game));

        Assert.Equal(new[] { "foch", "haig" }, loaded.OfficerSetup!.Unlocked["west"].ToArray());
        Assert.Equal(game.ComputeHash(), loaded.ComputeHash());
        Assert.Contains(loaded.Log.Entries, e => e.Command is PickOfficerCommand p && p.Officer == "foch");
    }

    [Fact]
    public void CMP_014_a_save_whose_unlocked_list_lacks_the_picked_officer_does_not_replay()
    {
        var save = SaveOf(SaveTests.Played()).Replace("\"west\":[\"foch\",\"haig\"]", "\"west\":[\"haig\"]");
        Rejected(() => Load(save), SaveLoadError.ReplayDiverged);
    }

    [Fact]
    public void CMP_014_a_map_with_another_digest_is_rejected_and_names_the_map()
    {
        var other = SaveTests.MapJson.Replace("\"width\":6", "\"width\":7");
        var e = Rejected(() => Load(SaveOf(SaveTests.Played()), mapJson: other), SaveLoadError.MapMismatch);
        Assert.Contains("map", e.Message);
    }

    [Fact]
    public void CMP_014_the_map_name_in_the_save_is_not_checked_only_the_digest()
    {
        var save = SaveOf(SaveTests.Played()).Replace("front.json", "renamed.json");
        Assert.Equal(SaveTests.Played().ComputeHash(), Load(save).ComputeHash());
    }

    [Fact]
    public void CMP_014_other_parameters_are_rejected_and_name_the_data()
    {
        var e = Rejected(() => Load(SaveOf(SaveTests.Played()), parameters: SaveTests.Params.Replace("P-RES-05 = 5", "P-RES-05 = 6")), SaveLoadError.DataMismatch);
        Assert.Contains("data", e.Message);
    }

    [Fact]
    public void CMP_014_a_game_supplied_without_the_Cards_the_save_used_is_a_data_mismatch()
    {
        Rejected(() => Load(SaveOf(SaveTests.Played()), cards: false), SaveLoadError.DataMismatch);
    }

    [Fact]
    public void CMP_014_other_Section_types_are_a_data_mismatch()
    {
        var types = SectionTypeTable.Parse(SaveTests.TypesJson.Replace("\"health\":10", "\"health\":11"));
        Rejected(() => Registry.LoadSave(SaveOf(SaveTests.Played()), MapImporter.Parse(SaveTests.MapJson), types, ParameterTable.Parse(SaveTests.Params), SaveTests.Cards()), SaveLoadError.DataMismatch);
    }

    [Fact]
    public void DLV_013_a_save_whose_log_has_a_wrong_step_number_is_rejected()
    {
        var save = SaveOf(SaveTests.Played()).Replace("\"step\":3}", "\"step\":4}");
        Assert.NotEqual(SaveOf(SaveTests.Played()), save);
        Rejected(() => Load(save), SaveLoadError.ReplayDiverged);
    }

    [Fact]
    public void DLV_013_a_save_whose_log_has_a_command_that_is_rejected_is_rejected()
    {
        // The first pick is by "west"; having "east" pick "foch", who is not east's, is rejected at step 0.
        var save = SaveOf(SaveTests.Played()).Replace("{\"faction\":\"west\",\"officer\":\"foch\"", "{\"faction\":\"east\",\"officer\":\"foch\"");
        var e = Rejected(() => Load(save), SaveLoadError.ReplayDiverged);
        Assert.IsType<ReplayDivergenceException>(e.InnerException);
    }

    private static string WithHeader(string save, string from, string to)
    {
        Assert.Contains(from, save);
        return save.Replace(from, to);
    }

    /// <summary>A command that fails inside the replay by throwing, not by returning a reason (a bug in a command, or a hand-made log).</summary>
    private sealed class ThrowingCommand : ISetupCommand
    {
        private readonly bool _argument;
        public ThrowingCommand(bool argument) { _argument = argument; }
        public string Type => "explode";
        public string Issuer => "west";
        public TurnPhase? RequiredPhase => null;
        public string? Validate(GameState state) => _argument ? throw new ArgumentException("boom") : throw new InvalidOperationException("boom");
        public void Apply(GameState state) { }
        public Dictionary<string, object?> ToJson() => new Dictionary<string, object?> { ["argument"] = _argument };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CMP_014_a_command_that_throws_inside_Replay_is_labelled_ReplayDiverged_not_InvalidDefinition(bool argument)
    {
        var registry = CommandRegistry.CreateDefault();
        registry.Register("explode", json => new ThrowingCommand(json.ContainsKey("argument") && (bool)json["argument"]!));
        var game = new GameState(7, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Unlocked(), SaveTests.Cards());
        var save = registry.WriteSave(game, "front.json").Replace("\"entries\":[]", "\"entries\":[{\"command\":{\"argument\":" + (argument ? "true" : "false") + ",\"type\":\"explode\"},\"step\":0}]");
        Assert.Contains("explode", save);

        var e = Assert.Throws<SaveLoadException>(() => registry.LoadSave(save, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Cards()));
        Assert.Equal(SaveLoadError.ReplayDiverged, e.Error);
        Assert.IsAssignableFrom(argument ? typeof(ArgumentException) : typeof(InvalidOperationException), e.InnerException);
    }

    [Fact]
    public void CMP_014_a_loaded_game_hashes_to_the_stored_state_hash()
    {
        var game = SaveTests.Played();
        var save = SaveOf(game);
        Assert.Contains("\"stateHash\":\"" + game.ComputeHash() + "\"", save);
        Assert.Equal(game.ComputeHash(), Load(save).ComputeHash());
    }

    [Fact]
    public void CMP_014_a_save_whose_log_still_replays_to_a_different_game_is_rejected_as_a_hash_mismatch()
    {
        // West picks haig (also unlocked) instead of foch: every command is still accepted, but the Brigade has another officer.
        var game = SaveTests.Played();
        var save = WithHeader(SaveOf(game), "\"officer\":\"foch\"", "\"officer\":\"haig\"");
        var run = Registry.ReadLog(save);
        var replayed = GameState.Replay(run.Seed, run.Log, MapImporter.Parse(SaveTests.MapJson), SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Unlocked(), SaveTests.Cards());
        Assert.NotEqual(game.ComputeHash(), replayed.ComputeHash());

        var e = Rejected(() => Load(save), SaveLoadError.HashMismatch);
        Assert.Null(e.InnerException);
    }

    [Fact]
    public void CMP_014_a_save_whose_stored_hash_was_edited_and_log_was_not_is_rejected_as_a_hash_mismatch()
    {
        var game = SaveTests.Played();
        var hash = game.ComputeHash();
        var flipped = (hash[0] == '0' ? "1" : "0") + hash.Substring(1);
        Rejected(() => Load(WithHeader(SaveOf(game), hash, flipped)), SaveLoadError.HashMismatch);
        Rejected(() => Load(WithHeader(SaveOf(game), hash, hash.ToUpperInvariant() + "x")), SaveLoadError.HashMismatch);
    }

    [Fact]
    public void CMP_014_a_stored_hash_that_differs_only_in_letter_case_is_rejected_as_a_hash_mismatch()
    {
        var game = SaveTests.Played();
        var hash = game.ComputeHash();
        Assert.NotEqual(hash, hash.ToUpperInvariant());
        Rejected(() => Load(WithHeader(SaveOf(game), hash, hash.ToUpperInvariant())), SaveLoadError.HashMismatch);
    }

    [Fact]
    public void CMP_014_an_empty_stored_hash_does_not_skip_the_check_and_is_rejected_as_a_hash_mismatch()
    {
        var game = SaveTests.Played();
        Rejected(() => Load(WithHeader(SaveOf(game), "\"" + game.ComputeHash() + "\"", "\"\"")), SaveLoadError.HashMismatch);
    }

    [Fact]
    public void CMP_014_a_corrupted_log_is_still_ReplayDiverged_because_the_hash_is_only_compared_after_a_replay()
    {
        var game = SaveTests.Played();
        var hash = game.ComputeHash();
        var save = WithHeader(SaveOf(game), "\"step\":3}", "\"step\":4}");
        Assert.Contains(hash, save);
        Rejected(() => Load(save), SaveLoadError.ReplayDiverged);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("[]")]
    public void CMP_014_a_save_whose_state_hash_is_not_a_string_is_rejected_as_malformed(string value)
    {
        var game = SaveTests.Played();
        Rejected(() => Load(WithHeader(SaveOf(game), "\"" + game.ComputeHash() + "\"", value)), SaveLoadError.Malformed);
    }

    [Fact]
    public void CMP_014_a_save_with_an_unknown_command_is_malformed()
    {
        Rejected(() => Load(SaveOf(SaveTests.Played()).Replace("\"endTurn\"", "\"fireTheMoon\"")), SaveLoadError.Malformed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"format\":\"weirdwar.log.v1\",\"seed\":\"7\",\"entries\":[]}")]
    [InlineData("{\"format\":\"nope\",\"seed\":\"7\"}")]
    public void CMP_014_text_that_is_not_a_save_is_rejected_as_malformed(string text)
    {
        Rejected(() => Load(text), SaveLoadError.Malformed);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("seed")]
    [InlineData("map")]
    [InlineData("dataVersion")]
    [InlineData("stateHash")]
    [InlineData("unlockedOfficers")]
    [InlineData("entries")]
    public void CMP_014_a_save_missing_a_header_field_is_rejected_as_malformed(string field)
    {
        var d = (Dictionary<string, object?>)WeirdWar.Core.Serialization.Json.Parse(SaveOf(SaveTests.Played()))!;
        d.Remove(field);
        Rejected(() => Load(WeirdWar.Core.Serialization.Json.Write(d)), SaveLoadError.Malformed);
    }

    [Theory]
    [InlineData("\"seed\":\"7\"", "\"seed\":\"-7\"")]
    [InlineData("\"seed\":\"7\"", "\"seed\":7")]
    [InlineData("\"name\":\"front.json\"", "\"name\":\"\"")]
    [InlineData("\"name\":\"front.json\"", "\"name\":5")]
    [InlineData("\"digest\":\"9e42203dc85df636af50dbd2072184e378bafb5e4b3c8c8c1f089dcb0262202b\"", "\"digest\":5")]
    [InlineData("\"dataVersion\":\"c822bd454f94e4a561e1205510f8d6386d607990b33bce1b09b685dc8da4f3a3\"", "\"dataVersion\":null")]
    [InlineData("\"unlockedOfficers\":{\"west\":[\"foch\",\"haig\"]}", "\"unlockedOfficers\":[]")]
    [InlineData("\"west\":[\"foch\",\"haig\"]", "\"west\":\"foch\"")]
    [InlineData("\"west\":[\"foch\",\"haig\"]", "\"west\":[5]")]
    [InlineData("\"west\":[\"foch\",\"haig\"]", "\"west\":[\"a b\"]")]
    [InlineData("\"step\":0", "\"step\":-1")]
    [InlineData("\"step\":0", "\"step\":\"0\"")]
    public void CMP_014_a_save_with_a_wrongly_typed_field_is_rejected_as_malformed(string from, string to)
    {
        var save = SaveOf(SaveTests.Played());
        Assert.Contains(from, save);
        Rejected(() => Load(save.Replace(from, to)), SaveLoadError.Malformed);
    }

    [Fact]
    public void CMP_014_an_officer_list_for_a_Faction_not_on_the_map_is_an_invalid_definition()
    {
        var save = SaveOf(SaveTests.Played()).Replace("\"unlockedOfficers\":{\"west\"", "\"unlockedOfficers\":{\"north\"");
        Rejected(() => Load(save), SaveLoadError.InvalidDefinition);
    }

    [Fact]
    public void TEC_008_loading_does_not_change_the_supplied_map_or_data()
    {
        var map = MapImporter.Parse(SaveTests.MapJson);
        var digest = map.Digest();
        Registry.LoadSave(SaveOf(SaveTests.Played()), map, SectionTypeTable.Parse(SaveTests.TypesJson), ParameterTable.Parse(SaveTests.Params), SaveTests.Cards());
        Assert.Equal(digest, map.Digest());
    }

    [Fact]
    public void CMP_014_supplied_parameters_that_lack_one_are_an_InvalidDefinition_not_a_raw_exception()
    {
        var without = string.Join("\n", SaveTests.Params.Split('\n').Where(l => !l.StartsWith("P-SUP-01 ")));
        Assert.DoesNotContain("P-SUP-01", without);
        var save = SaveOf(SaveTests.Played());

        Rejected(() => Load(save, parameters: without), SaveLoadError.InvalidDefinition);
    }
}
