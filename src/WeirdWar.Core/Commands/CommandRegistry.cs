using System;
using System.Collections.Generic;
using System.Globalization;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Maps command type names to readers, and turns commands and logs to and from JSON text (TEC-008).
    /// An instance, not a global: later Stories register their commands in <see cref="CreateDefault"/>.
    /// </summary>
    public sealed partial class CommandRegistry
    {
        /// <summary>Format tag written into every log. Bump it when the log layout changes.</summary>
        public const string LogFormat = "weirdwar.log.v1";

        /// <summary>Format tag of a save (CMP-014): the log plus the map reference, the data version and the unlocked officers.</summary>
        public const string SaveFormat = "weirdwar.save.v1";

        private readonly Dictionary<string, Func<IReadOnlyDictionary<string, object?>, ICommand>> _readers =
            new Dictionary<string, Func<IReadOnlyDictionary<string, object?>, ICommand>>(StringComparer.Ordinal);

        public static CommandRegistry CreateDefault()
        {
            var r = new CommandRegistry();
            r.Register(AddToTallyCommand.TypeName, AddToTallyCommand.FromJson);
            r.Register(RollIntoTallyCommand.TypeName, RollIntoTallyCommand.FromJson);
            r.Register(EndTurnCommand.TypeName, EndTurnCommand.FromJson);
            r.Register(DistributeSpCommand.TypeName, DistributeSpCommand.FromJson);
            r.Register(MoveBrigadeCommand.TypeName, MoveBrigadeCommand.FromJson);
            r.Register(TransferSectionCommand.TypeName, TransferSectionCommand.FromJson);
            r.Register(UpgradeFobCommand.TypeName, UpgradeFobCommand.FromJson);
            r.Register(PlayCardCommand.TypeName, PlayCardCommand.FromJson);
            r.Register(DiscardCommand.TypeName, DiscardCommand.FromJson);
            r.Register(RollBrigadeCommand.TypeName, RollBrigadeCommand.FromJson);
            r.Register(RerollBrigadeCommand.TypeName, RerollBrigadeCommand.FromJson);
            r.Register(ConfirmBrigadeCommand.TypeName, ConfirmBrigadeCommand.FromJson);
            r.Register(PickOfficerCommand.TypeName, PickOfficerCommand.FromJson);
            r.Register(PlaceBrigadeCommand.TypeName, PlaceBrigadeCommand.FromJson);
            r.Register(EndPlacementCommand.TypeName, EndPlacementCommand.FromJson);
            r.Register(ChooseBattleCommand.TypeName, ChooseBattleCommand.FromJson);
            r.Register(RetreatCommand.TypeName, RetreatCommand.FromJson);
            r.Register(AnswerAutoResolveCommand.TypeName, AnswerAutoResolveCommand.FromJson);
            r.Register(ReinforceCommand.TypeName, ReinforceCommand.FromJson);
            r.Register(BombardCommand.TypeName, BombardCommand.FromJson);
            r.Register(BaseAttackCommand.TypeName, BaseAttackCommand.FromJson);
            r.Register(BattleResultCommand.TypeName, BattleResultCommand.FromJson);
            r.Register(AutoResolveCommand.TypeName, AutoResolveCommand.FromJson);
            r.Register(ForcedMarchContinueCommand.TypeName, ForcedMarchContinueCommand.FromJson);
            return r;
        }

        public void Register(string type, Func<IReadOnlyDictionary<string, object?>, ICommand> reader)
        {
            if (_readers.ContainsKey(type)) throw new ArgumentException("Command type already registered: " + type);
            _readers[type] = reader;
        }

        public bool IsRegistered(string type) => _readers.ContainsKey(type);

        public string WriteCommand(ICommand command) => CommandJson.Canonical(command);

        public ICommand ReadCommand(string json) => FromValue(Json.Parse(json));

        /// <summary>
        /// Writes a run as {"format","seed","entries"}. The seed is a decimal string, because a 64-bit
        /// number does not survive every JSON reader.
        /// </summary>
        public string WriteLog(ulong seed, CommandLog log)
        {
            var entries = new List<object?>();
            foreach (var e in log.Entries)
                entries.Add(new Dictionary<string, object?> { ["step"] = (long)e.Step, ["command"] = CommandJson.ToValue(e.Command) });
            return Json.Write(new Dictionary<string, object?>
            {
                ["format"] = LogFormat,
                ["seed"] = seed.ToString(CultureInfo.InvariantCulture),
                ["entries"] = entries,
            });
        }

        /// <summary>
        /// CMP-014: writes a save as text. The header holds the seed, the map reference (the caller's name for the map and its digest) and the
        /// data version; then the Iron Officers flag and the unlocked officers (game definition, not a log entry) and the accepted commands. The map and the data
        /// files are not embedded. The text is canonical (sorted keys, invariant culture, whole numbers and ids only; TEC-008, TEC-018, TEC-019).
        /// </summary>
        public string WriteSave(GameState state, string mapName)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (string.IsNullOrEmpty(mapName)) throw new ArgumentException("A save needs the name of its map", nameof(mapName));
            if (state.Map == null) throw new ArgumentException("A game with no map cannot be saved", nameof(state));
            var entries = new List<object?>();
            foreach (var e in state.Log.Entries)
                entries.Add(new Dictionary<string, object?> { ["step"] = (long)e.Step, ["command"] = CommandJson.ToValue(e.Command) });
            var unlocked = new Dictionary<string, object?>();
            if (state.OfficerSetup != null)
                foreach (var kv in state.OfficerSetup.Unlocked)
                    unlocked[kv.Key] = new List<object?>(kv.Value);
            var save = new Dictionary<string, object?>
            {
                ["format"] = SaveFormat,
                ["seed"] = state.Seed.ToString(CultureInfo.InvariantCulture),
                ["map"] = new Dictionary<string, object?> { ["name"] = mapName, ["digest"] = state.Map.Digest() },
                ["dataVersion"] = state.DataVersion(),
                ["ironOfficers"] = state.IronOfficers,
                ["stateHash"] = state.ComputeHash(),
                ["unlockedOfficers"] = unlocked,
                ["entries"] = entries,
            };
            // Written only for a scenario game (DEM-007), so other saves are unchanged.
            if (state.FromScenario) save["scenario"] = true;
            return Json.Write(save);
        }

        /// <summary>Reads the seed and the entries of a log or a save. It does not read or check a save's map reference, data version or unlocked officers: <see cref="LoadSave"/> does.</summary>
        public LoggedRun ReadLog(string json)
        {
            if (!(Json.Parse(json) is Dictionary<string, object?> d)) throw new JsonException("A command log must be a JSON object");
            if (!(Require(d, "format") is string format) || format != LogFormat && format != SaveFormat)
                throw new JsonException("Unsupported format (expected '" + LogFormat + "' or '" + SaveFormat + "')");
            if (!(Require(d, "seed") is string seedText)
                || !ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
                throw new JsonException("Field 'seed' must be a decimal string");
            if (!(Require(d, "entries") is List<object?> list)) throw new JsonException("Field 'entries' must be an array");
            var entries = new List<LogEntry>();
            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object?> e)) throw new JsonException("A log entry must be a JSON object");
                var step = RequireLong(e, "step");
                if (step < 0 || step > int.MaxValue) throw new JsonException("Field 'step' out of range");
                entries.Add(new LogEntry((int)step, FromValue(Require(e, "command"))));
            }
            return new LoggedRun(seed, CommandLog.FromEntries(entries));
        }

        private ICommand FromValue(object? value)
        {
            if (!(value is Dictionary<string, object?> d)) throw new JsonException("A command must be a JSON object");
            if (!(Require(d, "type") is string type)) throw new JsonException("Field 'type' must be a string");
            if (!_readers.TryGetValue(type, out var reader)) throw new JsonException("Unknown command type '" + type + "'");
            return reader(d);
        }

        private static object? Require(IReadOnlyDictionary<string, object?> json, string key)
        {
            if (!json.TryGetValue(key, out var v)) throw new JsonException("Missing field '" + key + "'");
            return v;
        }

        /// <summary>Adds the "faction" field (the issuer) unless it is empty. For use by command writers.</summary>
        public static Dictionary<string, object?> WithIssuer(Dictionary<string, object?> json, string issuer)
        {
            if (issuer.Length > 0) json["faction"] = issuer;
            return json;
        }

        /// <summary>Reads the "faction" field, or "" when absent. For use by command readers.</summary>
        public static string OptionalIssuer(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("faction", out var v)) return "";
            if (v is string s) return s;
            throw new JsonException("Field 'faction' must be a string");
        }

        /// <summary>Reads a required whole-number field. For use by command readers.</summary>
        public static long RequireLong(IReadOnlyDictionary<string, object?> json, string key)
        {
            if (Require(json, key) is long l) return l;
            throw new JsonException("Field '" + key + "' must be a whole number");
        }
    }

    /// <summary>A seed and the log of accepted commands that, replayed, rebuild a state.</summary>
    public sealed class LoggedRun
    {
        public LoggedRun(ulong seed, CommandLog log)
        {
            Seed = seed;
            Log = log;
        }

        public ulong Seed { get; }
        public CommandLog Log { get; }
    }
}
