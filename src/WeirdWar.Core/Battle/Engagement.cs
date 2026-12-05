using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>A circle of ground to fire into (CMD-009). The radius is in metres.</summary>
    public sealed class GroundArea
    {
        internal GroundArea(FixedVector2 centre, Fixed radius)
        {
            Centre = centre;
            Radius = radius;
        }

        public FixedVector2 Centre { get; }
        public Fixed Radius { get; }

        internal string Canonical =>
            string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", Centre.X.Raw, Centre.Y.Raw, Radius.Raw);
    }

    /// <summary>
    /// What Sections and uncontrolled Officers do on their own: moving when they have no orders, and firing with or
    /// without an engagement order. A Section is in reach when it can hit from where it stands. Shots follow the ordinary model (HIE-012), so
    /// anything in the way is hit.
    /// </summary>
    internal static class Engagement
    {
        // How finely a point's distance from an area's centre is drawn: a resolution, not a tunable.
        private const int DistanceSteps = 1000;

        public static void Fire(BattleState state, BattleSection section)
        {
            if (section.IsDestroyed || section.CannotFire(state.Step) != null) return;
            if (Aim(state, section) is FixedVector2 aim) section.Fire(state, aim);
        }

        /// <summary>
        /// One step of default movement (DAI-001): into nearby cover if that needs no backing away, otherwise
        /// towards the nearest enemy until it is in range. Orders (DAI-002), defences (DAI-003) and routing stop it.
        /// </summary>
        public static void Advance(BattleState state, BattleSection section)
        {
            if (section.IsDestroyed || section.IsRouting || section.HasEscaped || !section.HasNoOrders || section.HoldsByDefault)
                return;
            var enemies = Enemies(state, state.SideOf(section)).SelectMany(e => e.Points).ToList();
            if (enemies.Count == 0) return;
            var enemy = enemies.OrderBy(p => (p - section.Position).Length).First();
            var inRange = InReach(section, enemies) != null;
            // In cover it stays while it can fire, and leaves only to close: no hopping to other cover.
            if (section.Cover != null)
            {
                if (!inRange) section.Advance(enemy, null);
                return;
            }
            var nearby = Fixed.FromInt(state.Settings.NearbyCoverDistance);
            // The cover already being made for comes first, so that cover passed on the way does not turn it back.
            // Ordering keeps the map's order on a tie. Out of range, cover it is already walking over is passed.
            var cover = state.Map.Cover
                .Select(c => (Block: c, Point: c.NearestPoint(section.Position)))
                .Where(c => (c.Point - section.Position).Length <= nearby
                    && (c.Point.Equals(section.Position) ? inRange : !BacksAway(section.Position, c.Point, enemy)))
                .OrderBy(c => c.Block == section.HeadingFor ? 0 : 1)
                .ThenBy(c => (c.Point - section.Position).Length)
                .FirstOrDefault();
            if (cover.Block == null)
            {
                if (!inRange) section.Advance(enemy, null);
            }
            else if (cover.Point.Equals(section.Position)) section.TakeCover(cover.Block);
            else section.Advance(cover.Point, cover.Block);
        }

        // Whether any part of the straight walk leads away from the enemy: it does if the end of it does.
        private static bool BacksAway(FixedVector2 from, FixedVector2 to, FixedVector2 enemy) =>
            FixedVector2.Dot(to - from, enemy - to) < Fixed.Zero;

        /// <summary>
        /// One step of an uncontrolled Officer's movement without waypoints. Ordered to Protect, it keeps in front of
        /// that Section at P-CMD-15 (CMD-018, CMD-010); with a Target or Target ground order it stays, as a Section does.
        /// Otherwise it protects the nearest friendly Section at P-DAI-02 (DAI-005). With none left it stays.
        /// </summary>
        public static void Advance(BattleState state, BattleOfficer officer)
        {
            if (officer.IsPlayerControlled || officer.IsDead) return;
            // An order whose Section is gone is no order (DAI-006).
            var ward = Present(officer.Protected);
            var distance = state.Settings.ProtectDistance;
            if (ward == null)
            {
                if (officer.GroundTarget != null || Present(officer.Target) != null) return;
                // Ordering keeps setup order on a tie.
                ward = state.SideOf(officer).Brigades.SelectMany(brigade => brigade.Sections)
                    .Where(s => !s.IsDestroyed && !s.HasEscaped)
                    .OrderBy(s => (s.Position - officer.Position).Length)
                    .FirstOrDefault();
                distance = state.Settings.OfficerProtectDistance;
            }
            if (ward != null)
                officer.Follow(ward.Position, distance, state.EnemiesOf(state.SideOf(officer)),
                    Fixed.FromInt(state.Settings.CoverDistance));
        }

        /// <summary>
        /// An uncontrolled Officer fires at what it was ordered to (CMD-018), or else at the nearest enemy it can reach
        /// from here (DAI-005, CMD-010).
        /// </summary>
        public static void Fire(BattleState state, BattleOfficer officer)
        {
            if (officer.IsPlayerControlled || officer.IsDead || officer.CannotFire(state.Step) != null) return;
            if (!(Aim(state, officer) is FixedVector2 aim)) return;
            var to = aim - officer.Position;
            // An enemy on the same point is hit whichever way the Officer faces.
            if (!to.Equals(default)) officer.Facing = FixedAngle.Atan2(to.Y, to.X);
            officer.Fire(state);
        }

        private static BattleSection? Present(BattleSection? section) =>
            section == null || section.IsDestroyed || section.HasEscaped ? null : section;

        private static FixedVector2? Aim(BattleState state, BattleOfficer officer)
        {
            FixedVector2? Nearest(IEnumerable<FixedVector2> points) => InReach(officer.Position, officer.Weapon, points);
            FixedVector2? Any() => Nearest(Enemies(state, state.SideOf(officer)).SelectMany(enemy => enemy.Points));
            // Out of reach, only a holding Officer fires at others (DAI-004).
            FixedVector2? Holding() => officer.Order == SectionOrder.Holding ? Any() : null;

            if (Present(officer.Target) is BattleSection target) return Nearest(target.UnitPositions) ?? Holding();
            if (officer.GroundTarget is GroundArea area)
                return Nearest(new[] { area.Centre }) == null ? Holding() : PointIn(state, area);
            return Any();
        }

        // Each firing goes at a new point in the area, from the seeded random source (MUL-015).
        private static FixedVector2 PointIn(BattleState state, GroundArea area)
        {
            var angle = FixedAngle.FromRaw(unchecked((uint)(state.Random.NextInt(1 << 16) << 16)));
            var distance = Fixed.FromRaw(area.Radius.Raw * state.Random.NextInt(DistanceSteps + 1) / DistanceSteps);
            return area.Centre + new FixedVector2(angle.Cos(), angle.Sin()) * distance;
        }

        private static FixedVector2? Aim(BattleState state, BattleSection section)
        {
            // An order whose Section is gone is no order, and the default applies (DAI-006).
            if (section.Target != null && !section.Target.IsDestroyed && !section.Target.HasEscaped)
                return InReach(section, section.Target.UnitPositions) ?? WhileHolding(state, section);

            if (section.GroundTarget is GroundArea area)
            {
                if (InReach(section, new[] { area.Centre }) == null) return WhileHolding(state, section);
                return PointIn(state, area);
            }

            if (section.Protected == null || section.Protected.IsDestroyed || section.Protected.HasEscaped)
                return Default(state, section);
            // CMD-010: the nearest enemy, Section or Officer, that can be reached from here.
            return InReach(section, Enemies(state, state.SideOf(section)).SelectMany(enemy => enemy.Points));
        }

        // A holding Section that cannot reach what it was ordered at still fires at enemies in range (DAI-004).
        private static FixedVector2? WhileHolding(BattleState state, BattleSection section) =>
            section.Order == SectionOrder.Holding ? Default(state, section) : null;

        // DAI-006: the nearest enemy in range, preferring one that is attacking.
        private static FixedVector2? Default(BattleState state, BattleSection section)
        {
            var enemies = Enemies(state, state.SideOf(section)).ToList();
            return InReach(section, enemies.Where(e => section.IsAttackedBy(e.Attacker, state.Step)).SelectMany(e => e.Points))
                ?? InReach(section, enemies.SelectMany(e => e.Points));
        }

        // Each enemy Section and living Officer: where it can be aimed at, and its number as an attacker.
        private static IEnumerable<(int Attacker, IEnumerable<FixedVector2> Points)> Enemies(BattleState state, BattleSide own)
        {
            foreach (var brigade in state.Sides.Where(side => side != own).SelectMany(side => side.Brigades))
            {
                foreach (var enemy in brigade.Sections)
                    yield return (enemy.Id, enemy.UnitPositions);
                if (!brigade.Officer.IsDead)
                    yield return (BattleSection.OfficerAttacker(brigade.Officer.Id), new[] { brigade.Officer.Position });
            }
        }

        private static FixedVector2? InReach(BattleSection section, IEnumerable<FixedVector2> points) =>
            InReach(section.Position, section.Weapon, points);

        /// <summary>The nearest of the points within weapon range, the first on a tie, or null.</summary>
        private static FixedVector2? InReach(FixedVector2 from, Weapon weapon, IEnumerable<FixedVector2> points)
        {
            var range = Fixed.FromInt(weapon.Range);
            FixedVector2? nearest = null;
            var best = Fixed.Zero;
            foreach (var point in points)
            {
                var distance = (point - from).Length;
                if (distance > range || (nearest != null && distance >= best)) continue;
                nearest = point;
                best = distance;
            }
            return nearest;
        }
    }
}
