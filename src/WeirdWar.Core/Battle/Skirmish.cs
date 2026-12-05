using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// A standalone battle read from data: the map (BMP-004, BMP-005, BMP-010), both sides at fixed places, the seed
    /// and what the AI does (Data/skirmish.json, DLV-014). A missing value is an error.
    /// </summary>
    public sealed class Skirmish
    {
        private Skirmish(BattleSetup setup, ulong seed, int aiSide, bool aiAttacking)
        {
            Setup = setup;
            Seed = seed;
            AiSide = aiSide;
            AiAttacking = aiAttacking;
        }

        public BattleSetup Setup { get; }
        public ulong Seed { get; }

        /// <summary>The side the AI commands, as an index into the setup's sides (AIO-008).</summary>
        public int AiSide { get; }

        public bool AiAttacking { get; }

        /// <summary>A new battle of this skirmish, with its runner.</summary>
        public BattleRunner Start(BattleSettings settings, SectionTypeTable types, HitRules hits, BattleRules rules) =>
            new BattleRunner(new BattleState(settings, Seed, Setup, types, hits, rules), new BattleAi(AiSide, AiAttacking));

        public static Skirmish LoadShipped(SectionTypeTable types) =>
            Parse(File.ReadAllText(ParameterTable.ShippedPath("skirmish.json")), types);

        /// <summary>Each Section starts at its type's full health.</summary>
        public static Skirmish Parse(string json, SectionTypeTable types)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            var root = Object(Json.Parse(json), "skirmish");
            if (!ulong.TryParse(Get<string>(root, "seed"), NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
                throw new FormatException("Skirmish \"seed\" must be a whole number written as text.");
            var maxSections = Number(root, "P-CMD-02");
            var ai = Object(Get<object>(root, "ai"), "ai");
            var aiSide = Number(ai, "side");
            if (aiSide < 0 || aiSide > 1) throw new FormatException("Skirmish \"side\" of the AI must be 0 or 1.");

            var map = Object(Get<object>(root, "map"), "map");
            var edges = Get<List<object?>>(map, "edges").Select(e => Named<BattleEdge>(e)).ToArray();
            if (edges.Length != 2 || edges[0] == edges[1])
                throw new FormatException("Skirmish \"edges\" must give each side its own edge (BMP-004).");
            var cover = Get<List<object?>>(map, "cover").Select(item => Object(item, "cover"))
                .Select(c => new CoverObject(Point(c, "min"), Point(c, "max"), Named<CoverHeight>(Get<string>(c, "height"))))
                .ToArray();

            var sides = Get<List<object?>>(root, "sides").Select(item => Side(Object(item, "sides"), types)).ToArray();
            if (sides.Length != 2) throw new FormatException("A skirmish has two sides.");
            if (sides.Any(s => s.Brigades.Sum(b => b.Sections.Count) > maxSections))
                throw new FormatException("A side may have at most " + maxSections + " Sections (P-CMD-02).");

            var setup = new BattleSetup(sides[0], sides[1],
                new BattleMap(Point(map, "min"), Point(map, "max"), edges[0], edges[1], cover));
            return new Skirmish(setup, seed, aiSide, Get<bool>(ai, "attacking"));
        }

        private static SideSetup Side(Dictionary<string, object?> side, SectionTypeTable types) =>
            new SideSetup(Get<string>(side, "faction"), Get<List<object?>>(side, "brigades").Select(item =>
            {
                var brigade = Object(item, "brigades");
                var officer = Object(Get<object>(brigade, "officer"), "officer");
                var sections = Get<List<object?>>(brigade, "sections").Select(entry =>
                {
                    var section = Object(entry, "sections");
                    var type = Get<string>(section, "type");
                    return new SectionSetup(type, types.Get(type).Health, Point(section, "at"), Facing(section));
                }).ToArray();
                return new BrigadeSetup(sections, new BattleOfficerSetup(Get<string>(officer, "id"), Point(officer, "at"),
                    Facing(officer), Get<bool>(officer, "player")));
            }), Get<bool>(side, "playerChooses"));

        private static Dictionary<string, object?> Object(object? value, string name) =>
            value as Dictionary<string, object?> ?? throw new FormatException("Skirmish \"" + name + "\" must be an object.");

        private static T Get<T>(Dictionary<string, object?> values, string key) =>
            values.TryGetValue(key, out var value) && value is T typed
                ? typed
                : throw new FormatException("Skirmish data needs \"" + key + "\".");

        private static int Number(Dictionary<string, object?> values, string key) => Whole(Get<object>(values, key), key);

        private static int Whole(object? value, string key) =>
            value is long number && number >= int.MinValue && number <= int.MaxValue
                ? (int)number
                : throw new FormatException("Skirmish \"" + key + "\" must hold whole numbers.");

        private static FixedVector2 Point(Dictionary<string, object?> values, string key)
        {
            var pair = Get<List<object?>>(values, key);
            if (pair.Count != 2) throw new FormatException("Skirmish \"" + key + "\" must be an x and a y.");
            return new FixedVector2(Fixed.FromInt(Whole(pair[0], key)), Fixed.FromInt(Whole(pair[1], key)));
        }

        private static FixedAngle Facing(Dictionary<string, object?> values) => FixedAngle.FromDegrees(Number(values, "facing"));

        private static T Named<T>(object? value) where T : struct, Enum
        {
            foreach (T option in Enum.GetValues(typeof(T)))
                if (value is string name && name == option.ToString().ToLowerInvariant()) return option;
            throw new FormatException("Skirmish data has an unknown " + typeof(T).Name + ".");
        }
    }
}
