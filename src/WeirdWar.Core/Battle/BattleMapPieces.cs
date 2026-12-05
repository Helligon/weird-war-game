using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The hand-made greybox pieces battle maps are built from (BMP-009, Data/battle-pieces.json, DLV-014). Each terrain
    /// has strips of alternative pieces, and a map takes one piece from each strip.
    /// </summary>
    public sealed class BattleMapPieces
    {
        private readonly FixedVector2 _min;
        private readonly FixedVector2 _max;
        private readonly BattleEdge[] _edges;
        private readonly Dictionary<TerrainType, CoverObject[][][]> _terrain;

        private BattleMapPieces(FixedVector2 min, FixedVector2 max, BattleEdge[] edges,
            Dictionary<TerrainType, CoverObject[][][]> terrain)
        {
            _min = min;
            _max = max;
            _edges = edges;
            _terrain = terrain;
        }

        /// <summary>
        /// The map for a battle in a hex of this terrain (BMP-001), each side on its own edge (BMP-004). The same terrain
        /// and battle seed give the same map (BMP-009).
        /// </summary>
        public BattleMap Generate(TerrainType terrain, ulong seed)
        {
            if (!_terrain.TryGetValue(terrain, out var strips))
                throw new ArgumentException("There are no battle map pieces for " + terrain + " terrain.", nameof(terrain));
            var random = new SeededRandom(seed);
            var cover = strips.SelectMany(strip => strip[random.NextInt(strip.Length)]).ToArray();
            return new BattleMap(_min, _max, _edges[0], _edges[1], cover);
        }

        public static BattleMapPieces LoadShipped() =>
            Parse(File.ReadAllText(ParameterTable.ShippedPath("battle-pieces.json")));

        public static BattleMapPieces Parse(string json)
        {
            var root = Object(Json.Parse(json));
            var edges = List(root, "edges").Select(Named<BattleEdge>).ToArray();
            if (edges.Length != 2 || edges[0] == edges[1])
                throw new FormatException("Battle map pieces must give each side its own edge (BMP-004).");
            var terrain = Object(Field(root, "terrain")).ToDictionary(
                entry => Named<TerrainType>(entry.Key),
                entry => Items(entry.Value).Select(strip => Items(strip).Select(piece =>
                    Items(piece).Select(Block).ToArray()).ToArray()).ToArray());
            if (terrain.Values.Any(strips => strips.Any(strip => strip.Length == 0)))
                throw new FormatException("Every strip of battle map pieces needs at least one piece.");
            return new BattleMapPieces(Point(root, "min"), Point(root, "max"), edges, terrain);
        }

        private static CoverObject Block(object? value)
        {
            var block = Object(value);
            return new CoverObject(Point(block, "min"), Point(block, "max"), Named<CoverHeight>(Field(block, "height")));
        }

        private static Dictionary<string, object?> Object(object? value) =>
            value as Dictionary<string, object?> ?? throw new FormatException("Battle map pieces: expected an object.");

        private static List<object?> Items(object? value) =>
            value as List<object?> ?? throw new FormatException("Battle map pieces: expected a list.");

        private static object? Field(Dictionary<string, object?> values, string key) =>
            values.TryGetValue(key, out var value) ? value : throw new FormatException("Battle map pieces need \"" + key + "\".");

        private static List<object?> List(Dictionary<string, object?> values, string key) => Items(Field(values, key));

        private static FixedVector2 Point(Dictionary<string, object?> values, string key)
        {
            var pair = List(values, key);
            if (pair.Count != 2 || !(pair[0] is long x) || !(pair[1] is long y))
                throw new FormatException("Battle map pieces: \"" + key + "\" must be a whole x and y.");
            return new FixedVector2(Fixed.FromInt(checked((int)x)), Fixed.FromInt(checked((int)y)));
        }

        private static T Named<T>(object? value) where T : struct, Enum
        {
            foreach (T option in Enum.GetValues(typeof(T)))
                if (value is string name && name == option.ToString().ToLowerInvariant()) return option;
            throw new FormatException("Battle map pieces have an unknown " + typeof(T).Name + ".");
        }
    }
}
