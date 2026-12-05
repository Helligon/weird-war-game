using System;
using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>A side of the battlefield. West and East are the lowest and highest X, South and North the lowest and highest Y.</summary>
    public enum BattleEdge { West, East, South, North }

    /// <summary>Tall cover stops every shot; low cover is fired over and adds defence (HIE-017).</summary>
    public enum CoverHeight { Low, Tall }

    /// <summary>A block of cover: a rectangle in line with the map's edges. Distances are in metres.</summary>
    public sealed class CoverObject
    {
        public CoverObject(FixedVector2 min, FixedVector2 max, CoverHeight height = CoverHeight.Tall)
        {
            if (min.X >= max.X || min.Y >= max.Y) throw new ArgumentException("Cover needs its low corner below its high corner.");
            Min = min;
            Max = max;
            Height = height;
        }

        public FixedVector2 Min { get; }
        public FixedVector2 Max { get; }
        public CoverHeight Height { get; }

        /// <summary>How far a point is from the block's edge, from outside or inside (CMD-005).</summary>
        internal Fixed DistanceToEdge(FixedVector2 point)
        {
            var x = Larger(Min.X - point.X, point.X - Max.X);
            var y = Larger(Min.Y - point.Y, point.Y - Max.Y);
            // Both negative: inside, so the nearest edge is the one least far away.
            if (x <= Fixed.Zero && y <= Fixed.Zero) return -Larger(x, y);
            return new FixedVector2(Larger(x, Fixed.Zero), Larger(y, Fixed.Zero)).Length;
        }

        /// <summary>The point of the block nearest a point; the point itself if it is inside.</summary>
        internal FixedVector2 Clamp(FixedVector2 point) => BattleMap.Within(point, Min, Max);

        private static Fixed Larger(Fixed a, Fixed b) => a > b ? a : b;
    }

    /// <summary>The battlefield as immutable data: its bounds, each side's own edge (CMD-011) and its cover.</summary>
    public sealed class BattleMap
    {
        // A range limit, not a tunable: no distance between two points inside it overflows Fixed.
        private const int CoordinateLimit = 16384;

        public BattleMap(FixedVector2 min, FixedVector2 max, BattleEdge firstSideEdge, BattleEdge secondSideEdge,
            params CoverObject[] cover)
        {
            var limit = Fixed.FromInt(CoordinateLimit);
            if (min.X < -limit || min.Y < -limit || max.X > limit || max.Y > limit || min.X >= max.X || min.Y >= max.Y)
                throw new ArgumentException("A battle map needs its low corner below its high corner, within " + CoordinateLimit + ".");
            Min = min;
            Max = max;
            SideEdges = Array.AsReadOnly(new[] { firstSideEdge, secondSideEdge });
            Cover = Array.AsReadOnly((CoverObject[])cover.Clone());
            if (!Cover.All(c => Contains(c.Min) && Contains(c.Max))) throw new ArgumentException("Cover must be on the map.");
        }

        public FixedVector2 Min { get; }
        public FixedVector2 Max { get; }

        /// <summary>Each side's own edge, in setup order.</summary>
        public IReadOnlyList<BattleEdge> SideEdges { get; }

        public IReadOnlyList<CoverObject> Cover { get; }

        public bool Contains(FixedVector2 point) =>
            point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;

        /// <summary>The point of the map nearest a point.</summary>
        internal FixedVector2 Clamp(FixedVector2 point) => Within(point, Min, Max);

        internal static FixedVector2 Within(FixedVector2 point, FixedVector2 min, FixedVector2 max) => new FixedVector2(
            point.X < min.X ? min.X : point.X > max.X ? max.X : point.X,
            point.Y < min.Y ? min.Y : point.Y > max.Y ? max.Y : point.Y);

        /// <summary>The point on an edge straight across from a point on the map.</summary>
        internal FixedVector2 PointOnEdge(FixedVector2 from, BattleEdge edge) => edge switch
        {
            BattleEdge.West => new FixedVector2(Min.X, from.Y),
            BattleEdge.East => new FixedVector2(Max.X, from.Y),
            BattleEdge.South => new FixedVector2(from.X, Min.Y),
            BattleEdge.North => new FixedVector2(from.X, Max.Y),
            _ => throw new ArgumentOutOfRangeException(nameof(edge)),
        };

        /// <summary>The nearest cover whose edge is within <paramref name="distance"/>, the first listed on a tie, or null.</summary>
        internal CoverObject? CoverNear(FixedVector2 point, Fixed distance) =>
            Cover.Where(c => c.DistanceToEdge(point) <= distance).OrderBy(c => c.DistanceToEdge(point)).FirstOrDefault();
    }
}
