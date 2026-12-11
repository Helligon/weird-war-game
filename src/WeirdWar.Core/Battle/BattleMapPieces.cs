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
    /// has strips of alternative pieces, and a map takes one piece from each strip. A location or trenches add fixed pieces
    /// of defences in the second side's half: the defender is the second side (BMP-008). The pieces are authored with the
    /// sides on the data's two edges; the map is kept 108 by 80 and the pieces turned to put them on others (DEP-007).
    /// </summary>
    public sealed class BattleMapPieces
    {
        // The edges in the order a quarter turn anticlockwise takes one to the next.
        private static readonly BattleEdge[] Turning = { BattleEdge.West, BattleEdge.South, BattleEdge.East, BattleEdge.North };

        // Keeps the map's draws off the stream a battle of the same seed rolls from. Not a tunable.
        private const ulong MapStream = 0x6D61702D70696563UL;

        private readonly FixedVector2 _min;
        private readonly FixedVector2 _max;
        private readonly BattleEdge[] _edges;
        private readonly Dictionary<TerrainType, CoverObject[][][]> _terrain;

        private readonly Dictionary<string, Defence> _defences;
        private readonly Dictionary<LocationType, string[]> _locations;
        private readonly string[] _trenched;

        private readonly int _deploymentPercent;

        // Keeps the Scattered draws off the map's and the battle's streams. Not a tunable.
        private const ulong ScatterStream = 0x7363617474657265UL;

        private readonly PatternSizes _patterns;

        // Keeps the choice of pattern off the other draws of the same seed. Not a tunable.
        private const ulong ChoiceStream = 0x63686F6F73657061UL;

        // P-DEP-01, in percent: the matching pattern's weight and each of the other three's.
        private readonly int _matchWeight;
        private readonly int _otherWeight;

        private BattleMapPieces(int matchWeight, int otherWeight, PatternSizes patterns, int deploymentPercent, FixedVector2 min, FixedVector2 max, BattleEdge[] edges,
            Dictionary<TerrainType, CoverObject[][][]> terrain, Dictionary<string, Defence> defences,
            Dictionary<LocationType, string[]> locations, string[] trenched)
        {
            _matchWeight = matchWeight;
            _otherWeight = otherWeight;
            _patterns = patterns;
            _deploymentPercent = deploymentPercent;
            _defences = defences;
            _locations = locations;
            _trenched = trenched;
            _min = min;
            _max = max;
            _edges = edges;
            _terrain = terrain;
        }

        /// <summary>
        /// The map for a battle in a hex of this terrain (BMP-001), each side on its own edge (BMP-004). The same terrain
        /// and battle seed give the same map (BMP-009). The second side is the defender: it gets the defences of the
        /// location on the hex (BMP-002, BMP-008, MAP-005) and the trenches of a trenched hex (CRD-028). The location itself
        /// is off the map (BMP-007).
        /// </summary>
        /// <param name="attackerEdge">The first side's edge, the second side's being opposite (DEP-007), or null for the
        /// data's. The map keeps its size whichever it is; for north and south its pieces are turned and spread over it.</param>
        public BattleMap Generate(TerrainType terrain, ulong seed, LocationType? location = null, bool trenched = false,
            BattleEdge? attackerEdge = null)
        {
            if (!_terrain.TryGetValue(terrain, out var strips))
                throw new ArgumentException("There are no battle map pieces for " + terrain + " terrain.", nameof(terrain));
            var random = new SeededRandom(new SeededRandom(seed ^ MapStream).NextUInt64());
            var names = location is LocationType type ? _locations[type] : Array.Empty<string>();
            // Union: a piece the location already has is not placed twice.
            var defences = names.Union(trenched ? _trenched : Array.Empty<string>()).Select(n => _defences[n]).ToArray();
            var cover = strips.SelectMany(strip => strip[random.NextInt(strip.Length)])
                .Concat(defences.SelectMany(d => d.Cover)).ToArray();
            var turns = attackerEdge is BattleEdge edge
                ? (Array.IndexOf(Turning, edge) - Array.IndexOf(Turning, _edges[0]) + 4) % 4 : 0;

            (FixedVector2 Min, FixedVector2 Max) Turned(FixedVector2 min, FixedVector2 max)
            {
                for (var i = 0; i < turns; i++)
                    (min, max) = (new FixedVector2(-max.Y, min.X), new FixedVector2(-min.Y, max.X));
                return (min, max);
            }

            // North and south: the pieces are turned a quarter, which swaps width and depth, and then stretched back over
            // the unturned map, so that each lies the same fraction of the way between the sides' edges (DEP-007).
            var sideways = turns % 2 == 0;
            var turnedBounds = Turned(_min, _max);
            var width = (_max.X - _min.X).Raw;
            var depth = (_max.Y - _min.Y).Raw;

            (FixedVector2 Min, FixedVector2 Max) Placed(FixedVector2 min, FixedVector2 max)
            {
                var turned = Turned(min, max);
                if (sideways) return turned;
                // The block keeps its size in metres; only its centre is moved, and kept on the map.
                var size = turned.Max - turned.Min;
                long Centre(long low, long high, long fromLow, long fromSize, long toLow, long toSize) =>
                    toLow + ((low + high) / 2 - fromLow) * toSize / fromSize;
                long Low(long centre, long length, long mapLow, long mapSize)
                {
                    var low = centre - length / 2;
                    var high = mapLow + mapSize - length;
                    return low > high ? high : low < mapLow ? mapLow : low;
                }
                var cx = Centre(turned.Min.X.Raw, turned.Max.X.Raw, turnedBounds.Min.X.Raw, depth, _min.X.Raw, width);
                var cy = Centre(turned.Min.Y.Raw, turned.Max.Y.Raw, turnedBounds.Min.Y.Raw, width, _min.Y.Raw, depth);
                var x = Low(cx, size.X.Raw, _min.X.Raw, width);
                var y = Low(cy, size.Y.Raw, _min.Y.Raw, depth);
                return (new FixedVector2(Fixed.FromRaw(x), Fixed.FromRaw(y)),
                    new FixedVector2(Fixed.FromRaw(x + size.X.Raw), Fixed.FromRaw(y + size.Y.Raw)));
            }

            return new BattleMap(_min, _max, Turning[(Array.IndexOf(Turning, _edges[0]) + turns) % 4],
                Turning[(Array.IndexOf(Turning, _edges[1]) + turns) % 4], _deploymentPercent,
                defences.SelectMany(d => d.Areas).Select(a => Placed(a.Min, a.Max))
                    .Select(a => new DefenceArea(a.Min, a.Max)).ToArray(),
                cover.Select(c => { var t = Placed(c.Min, c.Max); return new CoverObject(t.Min, t.Max, c.Height); }).ToArray());
        }

        /// <summary>
        /// The pattern an Overextended Brigade is placed in, drawn with the P-DEP-01 weights (DEP-003): the one matching
        /// the battle map's terrain has the main weight (BMP-003). Trenches match before the terrain under them. No terrain
        /// is a road, town or woods yet, so nothing matches Caught on the march. The same arguments give the same pattern.
        /// </summary>
        /// <param name="side">The side's place in setup order.</param>
        public DeploymentPattern ChoosePattern(TerrainType terrain, bool trenched, int side, ulong seed)
        {
            var match = trenched ? DeploymentPattern.Bunched
                : terrain == TerrainType.River ? DeploymentPattern.Split
                : terrain == TerrainType.Open ? DeploymentPattern.Scattered
                : throw new ArgumentException("No deployment pattern matches " + terrain + " terrain.", nameof(terrain));
            var draw = new SeededRandom(new SeededRandom(seed ^ ChoiceStream ^ (ulong)side).NextUInt64()).NextInt(100);
            if (draw < _matchWeight) return match;
            var others = Enum.GetValues(typeof(DeploymentPattern)).Cast<DeploymentPattern>().Where(p => p != match).ToArray();
            return others[(draw - _matchWeight) / _otherWeight];
        }

        /// <summary>
        /// Where an Overextended Brigade starts, in a pattern laid along its side's own edge, inside its deployment zone
        /// (DEP-002). The same map, side, pattern, count and seed give the same places; only Scattered uses the seed.
        /// No piece marks a town, river or road in a zone, so Split is two groups with a gap along the edge.
        /// </summary>
        /// <param name="side">The side's place in setup order.</param>
        /// <param name="count">How many places: one for each Section and Officer.</param>
        public IReadOnlyList<FixedVector2> PatternPlaces(BattleMap map, int side, DeploymentPattern pattern, int count, ulong seed)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var zone = map.DeploymentZone(side) ?? throw new InvalidOperationException("This map has no deployment zones.");
            var alongY = map.SideEdges[side] == BattleEdge.West || map.SideEdges[side] == BattleEdge.East;
            // Everything below is measured from the zone's low corner: along the side's edge, and away from it.
            var length = alongY ? zone.Max.Y - zone.Min.Y : zone.Max.X - zone.Min.X;
            var depth = alongY ? zone.Max.X - zone.Min.X : zone.Max.Y - zone.Min.Y;
            Fixed Halved(Fixed value) => Fixed.FromRaw(value.Raw / 2);
            FixedVector2 At(Fixed along, Fixed across) => alongY
                ? new FixedVector2(zone.Min.X + across, zone.Min.Y + along)
                : new FixedVector2(zone.Min.X + along, zone.Min.Y + across);

            // A square grid of places, as near square as the count allows, centred half way into the zone.
            IEnumerable<FixedVector2> Cluster(int size, Fixed centre)
            {
                var wide = 1;
                while (wide * wide < size) wide++;
                var rows = (size + wide - 1) / wide;
                var spacing = Fixed.FromInt(_patterns.BunchedSpacing);
                var low = centre - Halved(Fixed.FromRaw(spacing.Raw * (wide - 1)));
                var near = Halved(depth) - Halved(Fixed.FromRaw(spacing.Raw * (rows - 1)));
                return Enumerable.Range(0, size).Select(i => At(
                    low + Fixed.FromRaw(spacing.Raw * (i % wide)), near + Fixed.FromRaw(spacing.Raw * (i / wide))));
            }

            switch (pattern)
            {
                case DeploymentPattern.CaughtOnTheMarch:
                {
                    var spacing = Fixed.FromInt(_patterns.ColumnSpacing);
                    var first = Halved(length - Fixed.FromRaw(spacing.Raw * (count - 1)));
                    return Enumerable.Range(0, count)
                        .Select(i => At(first + Fixed.FromRaw(spacing.Raw * i), Halved(depth))).ToArray();
                }
                case DeploymentPattern.Scattered:
                {
                    var random = new SeededRandom(new SeededRandom(seed ^ ScatterStream ^ (ulong)side).NextUInt64());
                    Fixed Upto(Fixed high) => Fixed.FromRaw(random.NextInt(checked((int)high.Raw + 1)));
                    // One place in each equal stretch of the edge, kept half the gap from its ends, so none are near.
                    var stretch = Fixed.FromRaw(length.Raw / count);
                    var gap = Fixed.FromInt(_patterns.ScatteredGap);
                    var places = Enumerable.Range(0, count).Select(i => At(
                        Fixed.FromRaw(stretch.Raw * i) + Halved(gap) + Upto(stretch - gap), Upto(depth))).ToArray();
                    // Which Section lands in which stretch is random too.
                    for (var i = count - 1; i > 0; i--)
                    {
                        var j = random.NextInt(i + 1);
                        (places[i], places[j]) = (places[j], places[i]);
                    }
                    return places;
                }
                case DeploymentPattern.Bunched:
                    return Cluster(count, Halved(length)).ToArray();
                case DeploymentPattern.Split:
                {
                    var first = (count + 1) / 2;
                    // The centres are the data's gap plus the wider half's width apart. The gap between the halves is then
                    // the data's, or half a spacing more when one half is narrower than the other.
                    var wide = 1;
                    while (wide * wide < first) wide++;
                    var apart = Fixed.FromInt(_patterns.SplitGap + _patterns.BunchedSpacing * (wide - 1));
                    return Cluster(first, Halved(length - apart))
                        .Concat(Cluster(count - first, Halved(length + apart))).ToArray();
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(pattern));
            }
        }

        public static BattleMapPieces LoadShipped() =>
            Parse(File.ReadAllText(ParameterTable.ShippedPath("battle-pieces.json")));

        /// <summary>Every piece is checked here, so bad data fails at load and not on the seed that picks it.</summary>
        public static BattleMapPieces Parse(string json)
        {
            try { return Read(json); }
            catch (ArgumentException e) { throw new FormatException("Battle map pieces: " + e.Message, e); }
        }

        private static BattleMapPieces Read(string json)
        {
            var root = Object(Json.Parse(json));
            var edges = List(root, "edges").Select(Named<BattleEdge>).ToArray();
            if (edges.Length != 2 || (Array.IndexOf(Turning, edges[0]) + 2) % 4 != Array.IndexOf(Turning, edges[1]))
                throw new FormatException("Battle map pieces must give the sides opposite edges (BMP-004, DEP-007).");
            var terrain = Object(Field(root, "terrain")).ToDictionary(
                entry => Named<TerrainType>(entry.Key),
                entry => Items(entry.Value).Select(strip => Items(strip).Select(piece =>
                    Items(piece).Select(Block).ToArray()).ToArray()).ToArray());
            if (terrain.Values.Any(strips => strips.Any(strip => strip.Length == 0)))
                throw new FormatException("Every strip of battle map pieces needs at least one piece.");

            var data = Object(Field(root, "defences"));
            var defences = Object(Field(data, "pieces")).ToDictionary(entry => entry.Key, entry =>
            {
                var piece = Object(entry.Value);
                return new Defence(List(piece, "cover").Select(Block).ToArray(), List(piece, "areas").Select(Area).ToArray());
            });
            string[] Names(object? value) => Items(value).Select(name => name is string n && defences.ContainsKey(n)
                ? n : throw new FormatException("Battle map pieces name an unknown defence piece.")).ToArray();
            var byLocation = Object(Field(data, "locations"));
            var locations = Enum.GetValues(typeof(LocationType)).Cast<LocationType>()
                .ToDictionary(type => type, type => Names(Field(byLocation, type.ToString().ToLowerInvariant())));

            // The map's own checks cover the bounds and that every block and area is on the map.
            var min = Point(root, "min");
            var max = Point(root, "max");
            if (!(Field(root, "P-DEP-06") is long depth) || depth < 1 || depth > 50)
                throw new FormatException("Battle map pieces need \"P-DEP-06\": a whole percentage from 1 to 50 (DEP-009).");
            _ = new BattleMap(min, max, edges[0], edges[1], (int)depth, defences.Values.SelectMany(d => d.Areas).ToArray(),
                terrain.Values.SelectMany(strips => strips).SelectMany(strip => strip).SelectMany(piece => piece)
                    .Concat(defences.Values.SelectMany(d => d.Cover)).ToArray());
            var sizes = Object(Field(root, "patterns"));
            int Size(string key) => Field(sizes, key) is long metres && metres >= 1 && metres <= 1000
                ? (int)metres : throw new FormatException("Battle map pieces: \"" + key + "\" must be a whole number of metres.");
            var patterns = new PatternSizes(Size("column-spacing"), Size("scattered-gap"), Size("bunched-spacing"), Size("split-gap"));
            if (!(Field(root, "P-CMD-02") is long most) || most < 1 || most > 100)
                throw new FormatException("Battle map pieces need \"P-CMD-02\": the most Sections a side, from 1 to 100.");
            // The map is not turned, so the sides may lie along either axis (DEP-007).
            CheckFit(patterns, (int)most + 1, (max.Y - min.Y).Raw, (max.X - min.X).Raw, (int)depth);
            CheckFit(patterns, (int)most + 1, (max.X - min.X).Raw, (max.Y - min.Y).Raw, (int)depth);
            var weights = Object(Field(root, "P-DEP-01"));
            if (!(Field(weights, "match") is long match) || !(Field(weights, "other") is long other)
                || match < 0 || match > 100 || other < 0 || other > 100 || match + 3 * other != 100)
                throw new FormatException("Battle map pieces: \"P-DEP-01\" must be a match and three other percentages adding to 100.");
            return new BattleMapPieces((int)match, (int)other, patterns, (int)depth, min, max, edges, terrain, defences, locations, Names(Field(data, "trenched")));
        }

        // Every pattern of the largest Brigade must lie inside a zone, or the seed that picks it would fail (DEP-002).
        // Smaller Brigades need less room. Length is along a side's edge, across is between the edges.
        private static void CheckFit(PatternSizes sizes, int count, long length, long across, int percent)
        {
            var depth = across * percent / 100;
            long Metres(int value) => Fixed.FromInt(value).Raw;
            int Wide(int places)
            {
                var wide = 1;
                while (wide * wide < places) wide++;
                return wide;
            }
            void Fits(string key, bool fits)
            {
                if (!fits) throw new FormatException("Battle map pieces: \"" + key + "\" is too large for " + count
                    + " places in a deployment zone.");
            }

            var wide = Wide(count);
            var rows = (count + wide - 1) / wide;
            Fits("column-spacing", Metres(sizes.ColumnSpacing) * (count - 1) <= length);
            Fits("scattered-gap", Metres(sizes.ScatteredGap) <= length / count);
            Fits("bunched-spacing", Metres(sizes.BunchedSpacing) * (wide - 1) <= length
                && Metres(sizes.BunchedSpacing) * (rows - 1) <= depth);
            Fits("split-gap", Metres(sizes.SplitGap)
                + 2 * Metres(sizes.BunchedSpacing) * (Wide((count + 1) / 2) - 1) <= length);
        }

        private static DefenceArea Area(object? value)
        {
            var area = Object(value);
            return new DefenceArea(Point(area, "min"), Point(area, "max"));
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

        private sealed class Defence
        {
            public Defence(CoverObject[] cover, DefenceArea[] areas)
            {
                Cover = cover;
                Areas = areas;
            }

            public CoverObject[] Cover { get; }
            public DefenceArea[] Areas { get; }
        }
    }
}
