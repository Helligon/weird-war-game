using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>Why a battle log was not replayed.</summary>
    public enum BattleLogError
    {
        /// <summary>Not a battle log: bad JSON, a missing or wrong field, or a command that cannot be read.</summary>
        Malformed,
        /// <summary>The supplied data has another version than the log's.</summary>
        DataMismatch,
        /// <summary>The log was read but does not replay: a bad step or a rejected command.</summary>
        ReplayDiverged,
    }

    /// <summary>The exception <see cref="BattleLogFile.Replay"/> throws for a log it cannot replay.</summary>
    public sealed class BattleLogException : Exception
    {
        public BattleLogException(BattleLogError error, string message, Exception? inner = null) : base(message, inner) { Error = error; }

        public BattleLogError Error { get; }
    }

    /// <summary>
    /// A battle as text (MUL-015, as CMP-014 for the campaign): a header with the seed, the map and the data version,
    /// then the sides as they entered, the steps taken and the accepted commands. The data files are not embedded.
    /// Numbers are the raw fixed-point and angle values (MUL-016). The text is canonical.
    /// </summary>
    public static class BattleLogFile
    {
        private const string Format = "weirdwar.battlelog.v1";

        public static string Write(BattleState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var map = state.Map;
            return Json.Write(new Dictionary<string, object?>
            {
                ["format"] = Format,
                ["seed"] = state.Seed.ToString(CultureInfo.InvariantCulture),
                ["dataVersion"] = state.DataVersion,
                ["map"] = new Dictionary<string, object?>
                {
                    ["min"] = Point(map.Min),
                    ["max"] = Point(map.Max),
                    ["edges"] = map.SideEdges.Select(e => e.ToString()).ToList(),
                    ["P-DEP-06"] = map.DeploymentPercent,
                    ["cover"] = map.Cover.Select(c => new object[] { Point(c.Min), Point(c.Max), c.Height.ToString() }).ToList(),
                    ["defences"] = map.Defences.Select(d => new object[] { Point(d.Min), Point(d.Max) }).ToList(),
                },
                ["sides"] = state.Setup.Sides.Select(Side).ToList(),
                ["steps"] = state.Step,
                ["entries"] = state.Log.Select(e => new Dictionary<string, object?>
                {
                    ["step"] = e.Step,
                    ["command"] = e.Command.Canonical,
                }).ToList(),
            });
        }

        private static Dictionary<string, object?> Side(SideSetup side)
        {
            var json = new Dictionary<string, object?>
            {
                ["faction"] = side.FactionId,
                ["playerChooses"] = side.PlayerChooses,
                ["brigades"] = side.Brigades.Select(Brigade).ToList(),
            };
            // Written only when there is one, so earlier logs are unchanged.
            if (side.Reinforcement != null) json["reinforcement"] = Brigade(side.Reinforcement);
            return json;
        }

        private static Dictionary<string, object?> Brigade(BrigadeSetup brigade) => new Dictionary<string, object?>
        {
            ["moraleBonus"] = brigade.DefenderBonus.MoralePoints,
            ["defenceBonus"] = brigade.DefenderBonus.DefencePoints,
            // Null where the setup gave none, so P-MOR-01 applies.
            ["baseMorale"] = brigade.BaseMorale,
            ["supply"] = brigade.Supply.ToString(),
            ["officer"] = new Dictionary<string, object?>
            {
                ["id"] = brigade.Officer.OfficerId,
                ["position"] = Point(brigade.Officer.Position),
                ["facing"] = (long)brigade.Officer.Facing.Raw,
                ["player"] = brigade.Officer.PlayerControlled,
            },
            ["sections"] = brigade.Sections.Select(s => new Dictionary<string, object?>
            {
                ["type"] = s.TypeId,
                ["health"] = s.Health,
                ["position"] = Point(s.Position),
                ["facing"] = (long)s.Facing.Raw,
            }).ToList(),
        };

        /// <summary>
        /// The battle rebuilt from the log and the data, by replaying it (<see cref="BattleState.Replay"/>). Throws
        /// <see cref="BattleLogException"/>, and returns no battle, if it cannot.
        /// </summary>
        public static BattleState Replay(string text, BattleSettings settings, SectionTypeTable types, HitRules hits,
            BattleRules rules)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            ulong seed;
            string dataVersion;
            BattleSetup setup;
            int steps;
            List<BattleLogEntry> entries;
            try
            {
                var log = Object(Json.Parse(text));
                if (Text(log, "format") != Format) throw new FormatException("The format must be '" + Format + "'.");
                seed = ulong.Parse(Text(log, "seed"), NumberStyles.None, CultureInfo.InvariantCulture);
                dataVersion = Text(log, "dataVersion");
                var map = ReadMap(Object(Field(log, "map")));
                var sides = List(Field(log, "sides")).Select(s => ReadSide(Object(s))).ToList();
                if (sides.Count != 2) throw new FormatException("A battle has two sides.");
                setup = new BattleSetup(sides[0], sides[1], map);
                steps = Int(Field(log, "steps"));
                if (steps < 0) throw new FormatException("\"steps\" must not be negative.");
                entries = List(Field(log, "entries")).Select(Object)
                    .Select(e => new BattleLogEntry(Int(Field(e, "step")), ReadCommand(Text(e, "command")))).ToList();
            }
            catch (Exception e) when (IsBadInput(e))
            {
                throw new BattleLogException(BattleLogError.Malformed, "Not a valid battle log: " + e.Message, e);
            }

            // An unstarted battle on the supplied data gives its version, before any command is replayed.
            BattleState empty;
            try
            {
                empty = new BattleState(settings, seed, setup, types, hits, rules);
            }
            catch (Exception e) when (IsBadInput(e))
            {
                // Other data may not even be able to build these forces; either way they do not match.
                throw new BattleLogException(BattleLogError.DataMismatch, "The supplied data cannot start this battle: " + e.Message, e);
            }
            if (empty.DataVersion != dataVersion)
                throw new BattleLogException(BattleLogError.DataMismatch, "The log was made with other data.");

            try
            {
                return BattleState.Replay(settings, seed, setup, types, hits, rules, entries, steps);
            }
            catch (ReplayDivergenceException e)
            {
                throw new BattleLogException(BattleLogError.ReplayDiverged, "The log does not replay: " + e.Message, e);
            }
        }

        // What reading text and building from it can throw for a bad value.
        private static bool IsBadInput(Exception e) => e is JsonException || e is FormatException || e is ArgumentException
            || e is OverflowException || e is IndexOutOfRangeException || e is KeyNotFoundException;

        private static long[] Point(FixedVector2 point) => new[] { point.X.Raw, point.Y.Raw };

        private static BattleMap ReadMap(Dictionary<string, object?> map)
        {
            var edges = List(Field(map, "edges")).Select(e => (BattleEdge)Enum.Parse(typeof(BattleEdge), (e as string)!)).ToList();
            if (edges.Count != 2) throw new FormatException("A map has an edge for each of two sides.");
            var cover = List(Field(map, "cover")).Select(List)
                .Select(c => new CoverObject(ReadPoint(c[0]), ReadPoint(c[1]), ReadHeight(c[2]))).ToArray();
            var defences = List(Field(map, "defences")).Select(List)
                .Select(d => new DefenceArea(ReadPoint(d[0]), ReadPoint(d[1]))).ToArray();
            return new BattleMap(ReadPoint(Field(map, "min")), ReadPoint(Field(map, "max")), edges[0], edges[1], Int(Field(map, "P-DEP-06")),
                defences, cover);
        }

        private static SideSetup ReadSide(Dictionary<string, object?> side) =>
            new SideSetup(Text(side, "faction"), List(Field(side, "brigades")).Select(Object).Select(ReadBrigade),
                Flag(side, "playerChooses"),
                side.TryGetValue("reinforcement", out var late) ? ReadBrigade(Object(late)) : null);

        private static BrigadeSetup ReadBrigade(Dictionary<string, object?> brigade)
        {
            var officer = Object(Field(brigade, "officer"));
            var sections = List(Field(brigade, "sections")).Select(Object).Select(s => new SectionSetup(
                Text(s, "type"), Int(Field(s, "health")), ReadPoint(Field(s, "position")), ReadAngle(Field(s, "facing"))));
            return new BrigadeSetup(sections,
                new BattleOfficerSetup(Text(officer, "id"), ReadPoint(Field(officer, "position")), ReadAngle(Field(officer, "facing")),
                    Flag(officer, "player")),
                new DefenderBonus(Int(Field(brigade, "moraleBonus")), Int(Field(brigade, "defenceBonus"))),
                Field(brigade, "baseMorale") is object morale ? Int(morale) : (int?)null, ReadSupply(Text(brigade, "supply")));
        }

        private static SupplyState ReadSupply(string text) => text switch
        {
            nameof(SupplyState.Overextended) => SupplyState.Overextended,
            nameof(SupplyState.Supplied) => SupplyState.Supplied,
            nameof(SupplyState.WellSupplied) => SupplyState.WellSupplied,
            _ => throw new FormatException("Unknown supply state."),
        };

        private static CoverHeight ReadHeight(object? value) => value as string switch
        {
            nameof(CoverHeight.Low) => CoverHeight.Low,
            nameof(CoverHeight.Tall) => CoverHeight.Tall,
            _ => throw new FormatException("Cover must be Low or Tall."),
        };

        // The reverse of each command's Canonical text.
        private static IBattleCommand ReadCommand(string text)
        {
            var words = text.Split(' ');
            var id = Number(words[1]);
            IBattleCommand command = words[0] switch
            {
                "move" => ReadMove(id, words),
                "fire" => new FireCommand(id, ReadPair(words[2])),
                "stop" => new StopCommand(id),
                "clearwaypoints" => new ClearWaypointsCommand(id),
                "target" => new TargetCommand(id, Number(words[2])),
                "targetground" => ReadTargetGround(id, words[2].Split(',')),
                "protect" => new ProtectCommand(id, Number(words[2])),
                "fallback" => new FallBackCommand(id),
                "place" => new PlaceSectionCommand(id, ReadPair(words[2])),
                "deployed" => new FinishDeployingCommand(id),
                "chooseofficer" => new ChooseOfficerCommand(id),
                "officerhandover" => new OfficerHandOverCommand(id),
                "officertakeback" => new OfficerTakeBackCommand(id),
                "officermove" => new OfficerMoveCommand(id, ReadAngle(words[2]), words.Length > 3),
                "officerstop" => new OfficerStopCommand(id),
                "officeraim" => new OfficerAimCommand(id, ReadAngle(words[2])),
                "officerfire" => new OfficerFireCommand(id),
                "officerwaypoints" => ReadOfficerWaypoints(id, words),
                "officerhold" => new OfficerHoldCommand(id),
                "officerclearwaypoints" => new OfficerClearWaypointsCommand(id),
                "officerfallback" => new OfficerFallBackCommand(id),
                "officertarget" => new OfficerTargetCommand(id, Number(words[2])),
                "officertargetground" => ReadOfficerTargetGround(id, words[2].Split(',')),
                "officerprotect" => new OfficerProtectCommand(id, Number(words[2])),
                _ => throw new FormatException("Unknown command \"" + text + "\"."),
            };
            // Anything extra or oddly written does not come back the same.
            return command.Canonical == text ? command : throw new FormatException("Unreadable command \"" + text + "\".");
        }

        private static IBattleCommand ReadMove(int id, string[] words)
        {
            var (sprint, points) = ReadWaypoints(words);
            return new MoveCommand(id, sprint, points);
        }

        private static IBattleCommand ReadOfficerWaypoints(int id, string[] words)
        {
            var (sprint, points) = ReadWaypoints(words);
            return new OfficerWaypointsCommand(id, sprint, points);
        }

        private static (bool Sprint, FixedVector2[] Points) ReadWaypoints(string[] words)
        {
            var sprint = words.Length > 2 && words[2] == "sprint";
            return (sprint, words.Skip(sprint ? 3 : 2).Select(ReadPair).ToArray());
        }

        private static IBattleCommand ReadTargetGround(int id, string[] area) =>
            new TargetGroundCommand(id, new FixedVector2(Raw(area[0]), Raw(area[1])), Raw(area[2]));

        private static IBattleCommand ReadOfficerTargetGround(int id, string[] area) =>
            new OfficerTargetGroundCommand(id, new FixedVector2(Raw(area[0]), Raw(area[1])), Raw(area[2]));

        private static FixedVector2 ReadPair(string text)
        {
            var parts = text.Split(',');
            return new FixedVector2(Raw(parts[0]), Raw(parts[1]));
        }

        private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

        private static Fixed Raw(string text) => Fixed.FromRaw(long.Parse(text, CultureInfo.InvariantCulture));

        private static FixedAngle ReadAngle(string text) => FixedAngle.FromRaw(uint.Parse(text, CultureInfo.InvariantCulture));

        private static FixedAngle ReadAngle(object? value) => FixedAngle.FromRaw(checked((uint)Long(value)));

        private static FixedVector2 ReadPoint(object? value)
        {
            var parts = List(value);
            return new FixedVector2(Fixed.FromRaw(Long(parts[0])), Fixed.FromRaw(Long(parts[1])));
        }

        private static object? Field(Dictionary<string, object?> d, string name) =>
            d.TryGetValue(name, out var value) ? value : throw new FormatException("Missing field \"" + name + "\".");

        private static string Text(Dictionary<string, object?> d, string name) =>
            Field(d, name) as string ?? throw new FormatException("Field \"" + name + "\" must be text.");

        private static bool Flag(Dictionary<string, object?> d, string name) =>
            Field(d, name) is bool value ? value : throw new FormatException("Field \"" + name + "\" must be true or false.");

        private static Dictionary<string, object?> Object(object? value) =>
            value as Dictionary<string, object?> ?? throw new FormatException("Expected a JSON object.");

        private static List<object?> List(object? value) =>
            value as List<object?> ?? throw new FormatException("Expected a JSON array.");

        private static long Long(object? value) => value is long number ? number : throw new FormatException("Expected a whole number.");

        private static int Int(object? value) => checked((int)Long(value));
    }
}
