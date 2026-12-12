using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>One hex as the map shows it.</summary>
    public sealed class MapHex
    {
        public MapHex(int column, int row, TerrainType terrain, bool bridge, bool fogged, bool trenches = false)
        {
            Column = column;
            Row = row;
            Terrain = terrain;
            Bridge = bridge;
            Fogged = fogged;
            Trenches = trenches;
        }

        public int Column { get; }
        public int Row { get; }
        public TerrainType Terrain { get; }
        public bool Bridge { get; }
        public bool Fogged { get; }
        /// <summary>Trenches the side sees or remembers (SCR-026, CRD-028).</summary>
        public bool Trenches { get; }
    }

    /// <summary>The flag of an HQ, FOB or Strategic Territory (SCR-018).</summary>
    public sealed class MapFlag
    {
        public MapFlag(string id, int column, int row, string name, string? owner)
        {
            Id = id;
            Column = column;
            Row = row;
            Name = name;
            Owner = owner;
        }

        public string Id { get; }
        public int Column { get; }
        public int Row { get; }
        public string Name { get; }
        /// <summary>The owner as the side last saw it; null when neutral.</summary>
        public string? Owner { get; }
    }

    /// <summary>A Brigade's figure and label (SCR-019 to SCR-022).</summary>
    public sealed class MapBrigade
    {
        public MapBrigade(int column, int row, string faction, string name, bool enemyMark, bool remembered,
            string? fullName = null)
        {
            FullName = fullName ?? name;
            Column = column;
            Row = row;
            Faction = faction;
            Name = name;
            Label = MapLabels.Fit(name);
            EnemyMark = enemyMark;
            Remembered = remembered;
        }

        public int Column { get; }
        public int Row { get; }
        public string Faction { get; }
        /// <summary>The label in full.</summary>
        public string Name { get; }
        /// <summary>The name with its title spelled out, as hovering shows it (SCR-022).</summary>
        public string FullName { get; }
        /// <summary>The label as the map shows it, shortened if need be (SCR-022).</summary>
        public string Label { get; }
        /// <summary>An identified enemy (SCR-021, FOW-017).</summary>
        public bool EnemyMark { get; }
        /// <summary>An enemy shown at its last known hex (FOW-020): drawn faded under an eye (SCR-021).</summary>
        public bool Remembered { get; }
    }

    /// <summary>What the map shows one side (SCR-001, SCR-014): only what its view and visible hexes report,
    /// or everything while the reveal key is on.</summary>
    public sealed class MapModel
    {
        private readonly Dictionary<(int, int), MapHex> _byPosition;

        public MapModel(int columns, int rows, IReadOnlyList<MapHex> hexes, IReadOnlyList<MapFlag> flags,
            IReadOnlyList<MapBrigade> brigades)
        {
            Brigades = brigades;
            Columns = columns;
            Rows = rows;
            Hexes = hexes;
            Flags = flags;
            _byPosition = hexes.ToDictionary(h => (h.Column, h.Row));
        }

        public int Columns { get; }
        public int Rows { get; }
        public IReadOnlyList<MapHex> Hexes { get; }
        public IReadOnlyList<MapFlag> Flags { get; }

        public IReadOnlyList<MapBrigade> Brigades { get; }

        public bool Occupied(int column, int row) => Brigades.Any(b => b.Column == column && b.Row == row);

        public MapHex At(int column, int row) => _byPosition[(column, row)];

        /// <summary>
        /// The map of one side, by default the side whose turn it is, or the whole map with no fog while the reveal key is on
        /// (SCR-008, SCR-014).
        /// </summary>
        public static MapModel For(GameState state, bool reveal = false, string? viewer = null)
        {
            if (reveal) return Revealed(state);
            var faction = viewer ?? state.ActiveFaction!;
            var view = state.FogOfWar!.ViewFor(state, faction);
            var seen = new HashSet<HexCoord>(state.FogOfWar.VisibleHexes(state, faction));

            var brigades = view.OwnBrigades.Select(b => Titled(b.Position, faction, b.Number,
                state.BrigadeTitles!.TitleOf(b.Sections.Select(s => s.TypeId).ToList()))).ToList();
            // FOW-020: one with no hex is not drawn.
            foreach (var enemy in view.EnemyBrigades)
                if (enemy.Position is HexCoord at)
                    // SCR-021: a spotted one has its Faction name and number only (FOW-012).
                    brigades.Add(enemy.IsEnemy
                        ? Titled(at, enemy.Faction, enemy.Number!.Value, enemy.Title!.Value, true, !seen.Contains(at))
                        : Brigade(at, enemy.Faction, enemy.Label.ToUpperInvariant(), false, !seen.Contains(at)));

            return Build(view.Terrain, view.Bridges.Select(b => b.Position), view.Trenches, seen.Contains, view.Locations, brigades);
        }

        // The reveal data is for drawing the revealed view and nothing else.
        private static MapModel Revealed(GameState state)
        {
            var all = state.FogOfWar!.UnfoggedViewOf(state);
            var brigades = all.Brigades.Select(b => Titled(b.Position, b.Faction, b.Number, b.Title)).ToList();
            return Build(all.Terrain, all.Bridges, all.Trenches, _ => true, all.Locations, brigades);
        }

        // A Brigade with no Sections has no title to spell out (BRG-030).
        private static MapBrigade Titled(HexCoord at, string faction, int number, BrigadeTitle title,
            bool enemyMark = false, bool remembered = false)
        {
            var name = ScreenText.Label(number, title);
            return Brigade(at, faction, name, enemyMark, remembered,
                title == BrigadeTitle.None ? name : BrigadePanel.TitleFor(number, title));
        }

        private static MapBrigade Brigade(HexCoord at, string faction, string name, bool enemyMark = false, bool remembered = false,
            string? fullName = null)
        {
            var (column, row) = at.ToOffset();
            return new MapBrigade(column, row, faction, name, enemyMark, remembered, fullName);
        }

        private static MapModel Build(IReadOnlyList<ViewHex> terrain, IEnumerable<HexCoord> bridgeHexes,
            IEnumerable<HexCoord> trenchHexes, Func<HexCoord, bool> visible,
            IReadOnlyList<ViewLocation> locations, IReadOnlyList<MapBrigade> brigades)
        {
            var bridges = new HashSet<HexCoord>(bridgeHexes);
            var trenches = new HashSet<HexCoord>(trenchHexes);
            var hexes = terrain.Select(h =>
            {
                var (column, row) = h.Position.ToOffset();
                return new MapHex(column, row, h.Terrain, bridges.Contains(h.Position), !visible(h.Position),
                    trenches.Contains(h.Position));
            }).ToList();
            var flags = locations.Select(l =>
            {
                var (column, row) = l.Position.ToOffset();
                return new MapFlag(l.Id, column, row, ShortName(l.Type), l.Owner);
            }).ToList();
            return new MapModel(hexes.Max(h => h.Column) + 1, hexes.Max(h => h.Row) + 1, hexes, flags, brigades);
        }

        public static string ShortName(LocationType type) => type switch
        {
            LocationType.Hq => "HQ",
            LocationType.Fob => "FOB",
            LocationType.Supply => "SUPPLY",
            LocationType.Command => "CMD",
            LocationType.Major => "MAJOR",
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
    }
}
