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

        /// <summary>The nearest point of the block: the point itself when inside it.</summary>
        internal FixedVector2 NearestPoint(FixedVector2 from) => new FixedVector2(
            from.X < Min.X ? Min.X : from.X > Max.X ? Max.X : from.X,
            from.Y < Min.Y ? Min.Y : from.Y > Max.Y ? Max.Y : from.Y);

        private static Fixed Larger(Fixed a, Fixed b) => a > b ? a : b;
    }

    /// <summary>A rectangle of defences, e.g. a trench: a Section in it with no orders holds (DAI-003).</summary>
    public sealed class DefenceArea
    {
        public DefenceArea(FixedVector2 min, FixedVector2 max)
        {
            if (min.X >= max.X || min.Y >= max.Y) throw new ArgumentException("Defences need their low corner below their high corner.");
            Min = min;
            Max = max;
        }

        public FixedVector2 Min { get; }
        public FixedVector2 Max { get; }

        internal bool Contains(FixedVector2 point) =>
            point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;
    }

    /// <summary>The rectangle a side deploys in (DEP-009).</summary>
    public sealed class DeploymentZone
    {
        internal DeploymentZone(FixedVector2 min, FixedVector2 max)
        {
            Min = min;
            Max = max;
        }

        public FixedVector2 Min { get; }
        public FixedVector2 Max { get; }

        internal bool Contains(FixedVector2 point) =>
            point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;
    }

    /// <summary>The battlefield as immutable data: its bounds, each side's own edge (CMD-011), its cover, its defences and its deployment zones.</summary>
    public sealed class BattleMap
    {
        // A range limit, not a tunable: no distance between two points inside it overflows Fixed.
        private const int CoordinateLimit = 16384;

        public BattleMap(FixedVector2 min, FixedVector2 max, BattleEdge firstSideEdge, BattleEdge secondSideEdge,
            params CoverObject[] cover)
            : this(min, max, firstSideEdge, secondSideEdge, Array.Empty<DefenceArea>(), cover) { }

        public BattleMap(FixedVector2 min, FixedVector2 max, BattleEdge firstSideEdge, BattleEdge secondSideEdge,
            IReadOnlyList<DefenceArea> defences, params CoverObject[] cover)
            : this(min, max, firstSideEdge, secondSideEdge, 0, defences, cover) { }

        /// <param name="deploymentPercent">The depth of each side's deployment zone (DEP-009, P-DEP-06), as a percentage of
        /// the distance from its edge to the far side; 0 for a map without zones.</param>
        public BattleMap(FixedVector2 min, FixedVector2 max, BattleEdge firstSideEdge, BattleEdge secondSideEdge,
            int deploymentPercent, IReadOnlyList<DefenceArea> defences, params CoverObject[] cover)
        {
            // At most half, so two facing zones never overlap.
            if (deploymentPercent < 0 || deploymentPercent > 50)
                throw new ArgumentException("A deployment zone is 0 to 50 percent of the map's depth.");
            DeploymentPercent = deploymentPercent;
            var limit = Fixed.FromInt(CoordinateLimit);
            if (min.X < -limit || min.Y < -limit || max.X > limit || max.Y > limit || min.X >= max.X || min.Y >= max.Y)
                throw new ArgumentException("A battle map needs its low corner below its high corner, within " + CoordinateLimit + ".");
            Min = min;
            Max = max;
            SideEdges = Array.AsReadOnly(new[] { firstSideEdge, secondSideEdge });
            Cover = Array.AsReadOnly((CoverObject[])cover.Clone());
            if (!Cover.All(c => Contains(c.Min) && Contains(c.Max))) throw new ArgumentException("Cover must be on the map.");
            Defences = Array.AsReadOnly(defences.ToArray());
            if (!Defences.All(d => Contains(d.Min) && Contains(d.Max))) throw new ArgumentException("Defences must be on the map.");
        }

        public FixedVector2 Min { get; }
        public FixedVector2 Max { get; }

        /// <summary>Each side's own edge, in setup order.</summary>
        public IReadOnlyList<BattleEdge> SideEdges { get; }

        public IReadOnlyList<CoverObject> Cover { get; }

        public IReadOnlyList<DefenceArea> Defences { get; }

        public bool Contains(FixedVector2 point) =>
            point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;

        public int DeploymentPercent { get; }

        /// <summary>The strip along a side's own edge that it deploys in (DEP-009), or null on a map without zones.</summary>
        /// <param name="side">The side's place in setup order.</param>
        public DeploymentZone? DeploymentZone(int side)
        {
            var edge = SideEdges[side];
            if (DeploymentPercent == 0) return null;
            var across = edge == BattleEdge.West || edge == BattleEdge.East ? Max.X - Min.X : Max.Y - Min.Y;
            var depth = Fixed.FromRaw(across.Raw * DeploymentPercent / 100);
            return edge switch
            {
                BattleEdge.West => new DeploymentZone(Min, new FixedVector2(Min.X + depth, Max.Y)),
                BattleEdge.East => new DeploymentZone(new FixedVector2(Max.X - depth, Min.Y), Max),
                BattleEdge.South => new DeploymentZone(Min, new FixedVector2(Max.X, Min.Y + depth)),
                _ => new DeploymentZone(new FixedVector2(Min.X, Max.Y - depth), Max),
            };
        }

        /// <summary>
        /// Where a side's Sections start before any placement: evenly spaced along its edge, half way into its zone, so a
        /// side that places nothing can still fight. A battle's setup takes its positions from here.
        /// </summary>
        public IReadOnlyList<FixedVector2> DefaultDeployment(int side, int count)
        {
            var zone = DeploymentZone(side) ?? throw new InvalidOperationException("This map has no deployment zones.");
            var alongY = SideEdges[side] == BattleEdge.West || SideEdges[side] == BattleEdge.East;
            return Enumerable.Range(0, count).Select(i =>
            {
                Fixed Spread(Fixed low, Fixed high) => low + Fixed.FromRaw((high - low).Raw * (2 * i + 1) / (2 * count));
                Fixed Middle(Fixed low, Fixed high) => low + Fixed.FromRaw((high - low).Raw / 2);
                return alongY
                    ? new FixedVector2(Middle(zone.Min.X, zone.Max.X), Spread(zone.Min.Y, zone.Max.Y))
                    : new FixedVector2(Spread(zone.Min.X, zone.Max.X), Middle(zone.Min.Y, zone.Max.Y));
            }).ToArray();
        }

        /// <summary>Where a reinforcement appears: evenly spaced along the edge itself (DEP-006, DEP-007).</summary>
        public IReadOnlyList<FixedVector2> EdgePlaces(BattleEdge edge, int count) =>
            Enumerable.Range(0, count).Select(i =>
            {
                Fixed Spread(Fixed low, Fixed high) => low + Fixed.FromRaw((high - low).Raw * (2 * i + 1) / (2 * count));
                return PointOnEdge(new FixedVector2(Spread(Min.X, Max.X), Spread(Min.Y, Max.Y)), edge);
            }).ToArray();

        internal bool IsOnEdge(FixedVector2 point) =>
            Contains(point) && (point.X == Min.X || point.X == Max.X || point.Y == Min.Y || point.Y == Max.Y);

        /// <summary>
        /// Where a protector stands: <paramref name="distance"/> from its ward, on the line to the enemy nearest the
        /// ward, the first listed on a tie, and never off the map (CMD-010, DAI-005). There must be an enemy.
        /// </summary>
        internal FixedVector2 ProtectPlace(FixedVector2 ward, Fixed distance, IReadOnlyList<FixedVector2> enemies)
        {
            // OrderBy is stable.
            var towards = enemies.OrderBy(e => (e - ward).Length).First() - ward;
            var length = towards.Length;
            if (length == Fixed.Zero) return ward;
            var place = ward + new FixedVector2(BattleSection.Part(towards.X, length, distance), BattleSection.Part(towards.Y, length, distance));
            return new FixedVector2(
                place.X < Min.X ? Min.X : place.X > Max.X ? Max.X : place.X,
                place.Y < Min.Y ? Min.Y : place.Y > Max.Y ? Max.Y : place.Y);
        }

        /// <summary>The cover whose edge is nearest a point, the first listed on a tie, or null.</summary>
        internal CoverObject? NearestCover(FixedVector2 point) =>
            Cover.OrderBy(c => c.DistanceToEdge(point)).FirstOrDefault();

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
