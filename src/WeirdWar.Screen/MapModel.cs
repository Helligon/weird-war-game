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
        public MapHex(int column, int row, TerrainType terrain, bool bridge, bool fogged)
        {
            Column = column;
            Row = row;
            Terrain = terrain;
            Bridge = bridge;
            Fogged = fogged;
        }

        public int Column { get; }
        public int Row { get; }
        public TerrainType Terrain { get; }
        public bool Bridge { get; }
        public bool Fogged { get; }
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

    /// <summary>What the map shows one side (SCR-001, SCR-014): only what its view and visible hexes report.</summary>
    public sealed class MapModel
    {
        private readonly Dictionary<(int, int), MapHex> _byPosition;

        public MapModel(int columns, int rows, IReadOnlyList<MapHex> hexes, IReadOnlyList<MapFlag> flags)
        {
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

        public MapHex At(int column, int row) => _byPosition[(column, row)];

        /// <summary>The map of the side whose turn it is (SCR-014).</summary>
        public static MapModel For(GameState state)
        {
            var faction = state.ActiveFaction!;
            return For(state.FogOfWar!.ViewFor(state, faction), state.FogOfWar.VisibleHexes(state, faction));
        }

        public static MapModel For(FactionView view, IEnumerable<HexCoord> visible)
        {
            var seen = new HashSet<HexCoord>(visible);
            var bridges = new HashSet<HexCoord>(view.Bridges.Select(b => b.Position));
            var hexes = view.Terrain.Select(h =>
            {
                var (column, row) = h.Position.ToOffset();
                return new MapHex(column, row, h.Terrain, bridges.Contains(h.Position), !seen.Contains(h.Position));
            }).ToList();
            var flags = view.Locations.Select(l =>
            {
                var (column, row) = l.Position.ToOffset();
                return new MapFlag(l.Id, column, row, ShortName(l.Type), l.Owner);
            }).ToList();
            return new MapModel(hexes.Max(h => h.Column) + 1, hexes.Max(h => h.Row) + 1, hexes, flags);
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
