using System;
using System.Collections.Generic;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>Why a save was not loaded (CMP-014).</summary>
    public enum SaveLoadError
    {
        /// <summary>The text is not a save: bad JSON, wrong format tag, a missing or wrongly typed field, or an unknown command.</summary>
        Malformed,
        /// <summary>The supplied map's digest differs from the one in the save's header.</summary>
        MapMismatch,
        /// <summary>The supplied data (parameters, Section types, Cards) has another version than the save's.</summary>
        DataMismatch,
        /// <summary>The supplied inputs cannot start a game (bad parameters, an officer list naming a Faction not on the map, a deck too small).</summary>
        InvalidDefinition,
        /// <summary>Replaying the log diverged (a bad step number or a rejected command).</summary>
        ReplayDiverged,
        /// <summary>The log replayed, but the game it gives has another state hash than the one stored in the save (CMP-014, TEC-008).</summary>
        HashMismatch,
    }

    /// <summary>The only exception <see cref="CommandRegistry.LoadSave"/> throws for a save it cannot load (CMP-014). No game is returned.</summary>
    public sealed class SaveLoadException : Exception
    {
        public SaveLoadException(SaveLoadError error, string message, Exception? inner = null) : base(message, inner) { Error = error; }

        public SaveLoadError Error { get; }
    }

    public sealed partial class CommandRegistry
    {
        /// <summary>
        /// CMP-014: loads a save by replaying its command log (<see cref="GameState.Replay(ulong, CommandLog, HexMap?, SectionTypeTable?, ParameterTable?, OfficerSetup?, CardTable?)"/>),
        /// never by copying state. The caller supplies the map (found by the name in the save, which is not checked), the parameters, the Section types and
        /// the Cards (null for a game without). The unlocked officers (BRG-038) and the Iron Officers flag (CMP-003, OFF-009) come from the save's header. Throws <see cref="SaveLoadException"/>,
        /// and returns no game, when the text is not a save, the map digest or the data version differs from the header's, the replay diverges, or the replayed game's state hash differs from the stored one.
        /// </summary>
        public GameState LoadSave(string text, HexMap map, SectionTypeTable sectionTypes, ParameterTable parameters, CardTable? cards = null)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (sectionTypes == null) throw new ArgumentNullException(nameof(sectionTypes));
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));

            string mapDigest, dataVersion, stateHash;
            bool ironOfficers, fromScenario = false;
            OfficerSetup officers;
            LoggedRun run;
            try
            {
                if (!(Json.Parse(text) is Dictionary<string, object?> d)) throw new JsonException("A save must be a JSON object");
                if (!(Require(d, "format") is string format) || format != SaveFormat)
                    throw new JsonException("Not a save: the format must be '" + SaveFormat + "'");
                if (!(Require(d, "map") is Dictionary<string, object?> m)) throw new JsonException("Field 'map' must be an object");
                if (!(Require(m, "name") is string name) || name.Length == 0) throw new JsonException("Field 'map.name' must be a non-empty string");
                mapDigest = Require(m, "digest") as string ?? throw new JsonException("Field 'map.digest' must be a string");
                dataVersion = Require(d, "dataVersion") as string ?? throw new JsonException("Field 'dataVersion' must be a string");
                stateHash = Require(d, "stateHash") as string ?? throw new JsonException("Field 'stateHash' must be a string");
                if (!(Require(d, "ironOfficers") is bool iron)) throw new JsonException("Field 'ironOfficers' must be true or false");
                ironOfficers = iron;
                if (!(Require(d, "unlockedOfficers") is Dictionary<string, object?> u)) throw new JsonException("Field 'unlockedOfficers' must be an object");
                var unlocked = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
                foreach (var kv in u)
                {
                    if (!(kv.Value is List<object?> ids)) throw new JsonException("Field 'unlockedOfficers' must map each Faction to an array");
                    var list = new List<string>();
                    foreach (var id in ids)
                        list.Add(id as string ?? throw new JsonException("An unlocked officer must be a string"));
                    unlocked[kv.Key] = list;
                }
                officers = new OfficerSetup(unlocked, ironOfficers);
                // DEM-007: absent for a game not set up from a scenario.
                if (d.TryGetValue("scenario", out var sc))
                    fromScenario = sc as bool? ?? throw new JsonException("Field 'scenario' must be true or false");
                run = ReadLog(text);
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException)
            {
                throw new SaveLoadException(SaveLoadError.Malformed, "Not a valid save: " + e.Message, e);
            }

            if (!string.Equals(map.Digest(), mapDigest, StringComparison.Ordinal))
                throw new SaveLoadException(SaveLoadError.MapMismatch, "The save was made on another map: the supplied map's digest differs from the save's.");

            // An empty game on the supplied inputs gives their data version, before any command is replayed.
            // Only building it is an InvalidDefinition (e.g. a missing parameter); a failure inside Replay is a diverged log.
            GameState empty;
            try
            {
                empty = new GameState(run.Seed, map, sectionTypes, parameters, officers, cards);
            }
            catch (Exception e) when (e is MissingParameterException || e is ArgumentException || e is ParameterFormatException || e is MapFormatException || e is InvalidOperationException)
            {
                throw new SaveLoadException(SaveLoadError.InvalidDefinition, "The supplied inputs cannot start this game: " + e.Message, e);
            }
            if (!string.Equals(empty.DataVersion(), dataVersion, StringComparison.Ordinal))
                throw new SaveLoadException(SaveLoadError.DataMismatch, "The save was made with other data: the supplied parameters, Section types or Cards differ from the save's.");
            GameState replayed;
            try
            {
                replayed = GameState.Replay(run.Seed, run.Log, map, sectionTypes, parameters, officers, true, null, cards, fromScenario);
            }
            catch (ReplayDivergenceException e)
            {
                throw new SaveLoadException(SaveLoadError.ReplayDiverged, "The save's log does not replay: " + e.Message, e);
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                throw new SaveLoadException(SaveLoadError.ReplayDiverged, "The save's log does not replay: " + e.Message, e);
            }
            // CMP-014, TEC-008: only a log that replays is compared; the replayed game must hash to the stored value.
            if (!string.Equals(replayed.ComputeHash(), stateHash, StringComparison.Ordinal))
                throw new SaveLoadException(SaveLoadError.HashMismatch, "The save's log replays to another game than the one saved: the state hash differs.");
            return replayed;
        }
    }
}
