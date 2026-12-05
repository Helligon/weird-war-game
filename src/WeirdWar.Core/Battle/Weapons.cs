using System;
using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>A weapon as data. Range belongs here and nowhere else (CMD-021).</summary>
    public sealed class Weapon
    {
        internal Weapon(string id, int range, int roundsPerMinute, int spread, int shotsPerFiring, int damage)
        {
            Id = id;
            Range = range;
            RoundsPerMinute = roundsPerMinute;
            Spread = spread;
            ShotsPerFiring = shotsPerFiring;
            Damage = damage;
        }

        public string Id { get; }

        /// <summary>In metres (P-CMD-05).</summary>
        public int Range { get; }

        /// <summary>Firings a minute (CMD-022, P-CMD-06).</summary>
        public int RoundsPerMinute { get; }

        /// <summary>The furthest a shot strays to either side of its aim, in tenths of a degree (CMD-022, P-CMD-07).</summary>
        public int Spread { get; }

        /// <summary>Shots one Unit lets off in one firing, e.g. pellets (HIE-016, P-CMD-11).</summary>
        public int ShotsPerFiring { get; }

        /// <summary>Damage of one shot, at any distance (HIE-016, P-CMD-13).</summary>
        public int Damage { get; }

        /// <summary>Steps from one firing to the next, rounded up so it is never faster than P-CMD-06.</summary>
        internal int FiringInterval(int stepsPerSecond) => (60 * stepsPerSecond + RoundsPerMinute - 1) / RoundsPerMinute;
    }

    /// <summary>What a shot reached first (HIE-012).</summary>
    public enum ShotHitKind { Nothing, Cover, Unit, Officer }

    /// <summary>One shot and what it hit.</summary>
    public sealed class BattleShot
    {
        internal BattleShot(int shooterSectionId, int shooterUnit, FixedVector2 origin, FixedAngle direction)
        {
            ShooterSectionId = shooterSectionId;
            ShooterUnit = shooterUnit;
            Origin = origin;
            Direction = direction;
        }

        /// <summary>The firing Section, or -1 for an Officer's shot.</summary>
        public int ShooterSectionId { get; }

        /// <summary>The firing Unit's place in its Section, or -1 for an Officer's shot.</summary>
        public int ShooterUnit { get; }

        /// <summary>The firing Officer, or -1 for a Section's shot.</summary>
        public int ShooterOfficerId { get; internal set; } = -1;
        public FixedVector2 Origin { get; }
        public FixedAngle Direction { get; }

        /// <summary>Where the shot stopped.</summary>
        public FixedVector2 End { get; internal set; }

        public ShotHitKind Kind { get; internal set; }

        /// <summary>The Section struck, or null.</summary>
        public BattleSection? Section { get; internal set; }

        /// <summary>The struck Unit's place in <see cref="BattleSection.UnitPositions"/>, or -1.</summary>
        public int Unit { get; internal set; } = -1;

        public BattleOfficer? Officer { get; internal set; }
        public CoverObject? Cover { get; internal set; }

        /// <summary>The weapon's damage per shot when a Unit or Officer is struck (HIE-016), otherwise zero. This is before armour
        /// and defence (HIE-013, HIE-014), which an Officer has none of.</summary>
        public Fixed Damage { get; internal set; }

        /// <summary>The share of defence low cover adds for what was struck (HIE-017, P-HIE-05), otherwise zero.</summary>
        public Fixed LowCoverDefence { get; internal set; }
    }

    /// <summary>Shots as straight lines on the battle plane (HIE-012): no hit chance anywhere.</summary>
    internal static class Ballistics
    {
        /// <summary>Whole tenths of a degree as angle units.</summary>
        private static int AngleUnits(int tenths) => (int)(tenths * (1L << 32) / 3600);

        /// <summary>One shot from a Section's Unit at <paramref name="origin"/> towards <paramref name="aim"/>.</summary>
        public static BattleShot Shoot(BattleState state, BattleSection shooter, int unit, FixedVector2 origin,
            FixedVector2 aim, int spread)
        {
            var to = aim - origin;
            // A Unit standing on the aim point fires the way its Section would.
            if (to.Equals(default)) to = aim - shooter.Position;
            // The aim can be the Section's own position too, when an enemy stands on it (CMD-010).
            var way = to.Equals(default) ? shooter.Facing : FixedAngle.Atan2(to.Y, to.X);
            var direction = Stray(state, way, spread);
            return Resolve(state, new BattleShot(shooter.Id, unit, origin, direction), shooter.Weapon, state.SideOf(shooter));
        }

        /// <summary>One shot from an Officer along its aim: the same model (HIE-012).</summary>
        public static BattleShot Shoot(BattleState state, BattleOfficer shooter, FixedAngle aim, int spread)
        {
            var shot = new BattleShot(-1, -1, shooter.Position, Stray(state, aim, spread)) { ShooterOfficerId = shooter.Id };
            var own = state.SideOf(shooter);
            return Resolve(state, shot, shooter.Weapon, own);
        }

        private static FixedAngle Stray(BattleState state, FixedAngle aim, int spread)
        {
            var widest = AngleUnits(spread);
            var stray = state.Random.NextInt(2 * widest + 1) - widest;
            return aim + FixedAngle.FromRaw(unchecked((uint)stray));
        }

        private static BattleShot Resolve(BattleState state, BattleShot shot, Weapon weapon, BattleSide own)
        {
            var origin = shot.Origin;
            var along = new FixedVector2(shot.Direction.Cos(), shot.Direction.Sin());
            var nearest = Fixed.FromInt(weapon.Range);

            // True if this is nearer than all so far. On a tie the first looked at stays: cover, then Sections, then Officers.
            bool Nearer(Fixed? distance)
            {
                if (!(distance is Fixed d) || d > nearest || (d == nearest && shot.Kind != ShotHitKind.Nothing)) return false;
                nearest = d;
                shot.Section = null;
                shot.Unit = -1;
                shot.Officer = null;
                shot.Cover = null;
                return true;
            }

            // Low cover is fired over (HIE-017).
            foreach (var cover in state.Map.Cover.Where(c => c.Height == CoverHeight.Tall))
                if (Nearer(ToBlock(origin, along, cover)))
                {
                    shot.Kind = ShotHitKind.Cover;
                    shot.Cover = cover;
                }

            var radius = state.Settings.TargetRadius;
            foreach (var section in state.Sections)
            {
                // A shot passes through its own side: there is no friendly fire (HIE-018).
                if (state.SideOf(section) == own) continue;
                var positions = section.UnitPositions;
                for (var i = 0; i < positions.Count; i++)
                    if (Nearer(ToCircle(origin, along, positions[i], radius)))
                    {
                        shot.Kind = ShotHitKind.Unit;
                        shot.Section = section;
                        shot.Unit = i;
                    }
            }

            foreach (var side in state.Sides.Where(side => side != own))
                foreach (var brigade in side.Brigades)
                    // The dead stop no shots.
                    if (!brigade.Officer.IsDead
                        && Nearer(ToCircle(origin, along, brigade.Officer.Position, radius)))
                    {
                        shot.Kind = ShotHitKind.Officer;
                        shot.Officer = brigade.Officer;
                    }

            shot.End = origin + along * nearest;
            if (shot.Kind == ShotHitKind.Unit || shot.Kind == ShotHitKind.Officer) shot.Damage = Fixed.FromInt(weapon.Damage);
            FixedVector2? struck = shot.Section?.UnitPositions[shot.Unit] ?? shot.Officer?.Position;
            if (struck is FixedVector2 target && InLowCover(state, origin, along, nearest, target))
                shot.LowCoverDefence = Fixed.FromRatio(state.Settings.LowCoverDefence, 100);
            return shot;
        }

        // Whether low cover protects the target against this shot (HIE-017). Inside a block: any shot from outside it. Next to
        // one (P-CMD-04): a shot that crossed it before stopping, unless the shooter is inside or next to that block too.
        private static bool InLowCover(BattleState state, FixedVector2 origin, FixedVector2 along, Fixed travelled,
            FixedVector2 target)
        {
            var next = Fixed.FromInt(state.Settings.CoverDistance);
            bool Inside(CoverObject c, FixedVector2 point) => c.NearestPoint(point).Equals(point);
            bool NextTo(CoverObject c, FixedVector2 point) => Inside(c, point) || c.DistanceToEdge(point) <= next;
            return state.Map.Cover.Any(c => c.Height == CoverHeight.Low && (Inside(c, target)
                ? !Inside(c, origin)
                : NextTo(c, target) && !NextTo(c, origin) && ToBlock(origin, along, c) is Fixed entered && entered <= travelled));
        }

        /// <summary>How far along the line a circle is first met, or null if it is not.</summary>
        private static Fixed? ToCircle(FixedVector2 origin, FixedVector2 along, FixedVector2 centre, Fixed radius)
        {
            var offset = centre - origin;
            var side = Fixed.Abs(FixedVector2.Cross(offset, along));
            if (side > radius) return null;
            var middle = FixedVector2.Dot(offset, along);
            var half = Fixed.Sqrt(radius * radius - side * side);
            if (middle + half < Fixed.Zero) return null; // behind
            return middle > half ? middle - half : Fixed.Zero;
        }

        /// <summary>How far along the line a block of cover is first met, or null if it is not.</summary>
        private static Fixed? ToBlock(FixedVector2 origin, FixedVector2 along, CoverObject block)
        {
            var enter = Fixed.Zero;
            var leave = Fixed.FromRaw(long.MaxValue);

            // Narrows the stretch of the line inside the block to what is also between this pair of edges.
            bool Between(Fixed from, Fixed step, Fixed low, Fixed high)
            {
                if (step == Fixed.Zero) return from >= low && from <= high;
                var first = (low - from) / step;
                var second = (high - from) / step;
                if (first > second) (first, second) = (second, first);
                if (first > enter) enter = first;
                if (second < leave) leave = second;
                return enter <= leave;
            }

            return Between(origin.X, along.X, block.Min.X, block.Max.X) && Between(origin.Y, along.Y, block.Min.Y, block.Max.Y)
                ? enter
                : (Fixed?)null;
        }
    }
}
