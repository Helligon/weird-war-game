using System;
using System.Collections.Generic;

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

        public int ShooterSectionId { get; }
        public int ShooterUnit { get; }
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
        /// and defence (HIE-013, HIE-014); an Officer takes none yet.</summary>
        public Fixed Damage { get; internal set; }
    }

    /// <summary>Shots as straight lines on the battle plane (HIE-012): no hit chance anywhere.</summary>
    internal static class Ballistics
    {
        /// <summary>Whole tenths of a degree as angle units.</summary>
        private static int AngleUnits(int tenths) => (int)(tenths * (1L << 32) / 3600);

        /// <summary>One shot from <paramref name="origin"/> towards <paramref name="aim"/>, straying up to the spread.</summary>
        public static BattleShot Shoot(BattleState state, BattleSection shooter, int unit, FixedVector2 origin,
            FixedVector2 aim, int spread)
        {
            var to = aim - origin;
            // A Unit standing on the aim point fires the way its Section would.
            if (to.Equals(default)) to = aim - shooter.Position;
            var widest = AngleUnits(spread);
            var stray = state.Random.NextInt(2 * widest + 1) - widest;
            var direction = FixedAngle.Atan2(to.Y, to.X) + FixedAngle.FromRaw(unchecked((uint)stray));

            var shot = new BattleShot(shooter.Id, unit, origin, direction);
            var along = new FixedVector2(direction.Cos(), direction.Sin());
            var weapon = shooter.Weapon;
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

            foreach (var cover in state.Map.Cover)
                if (Nearer(ToBlock(origin, along, cover)))
                {
                    shot.Kind = ShotHitKind.Cover;
                    shot.Cover = cover;
                }

            var radius = state.Settings.TargetRadius;
            foreach (var section in state.Sections)
            {
                // A Section's own Units never block each other.
                if (section == shooter) continue;
                var positions = section.UnitPositions;
                for (var i = 0; i < positions.Count; i++)
                    if (Nearer(ToCircle(origin, along, positions[i], radius)))
                    {
                        shot.Kind = ShotHitKind.Unit;
                        shot.Section = section;
                        shot.Unit = i;
                    }
            }

            foreach (var side in state.Sides)
                foreach (var brigade in side.Brigades)
                    if (Nearer(ToCircle(origin, along, brigade.Officer.Position, radius)))
                    {
                        shot.Kind = ShotHitKind.Officer;
                        shot.Officer = brigade.Officer;
                    }

            shot.End = origin + along * nearest;
            if (shot.Kind == ShotHitKind.Unit || shot.Kind == ShotHitKind.Officer) shot.Damage = Fixed.FromInt(weapon.Damage);
            return shot;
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
