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
    /// The firing that engagement orders do on their own. A Section is in reach when it can hit from where it
    /// stands: no order here moves a Section towards an enemy. Shots follow the ordinary model (HIE-012), so
    /// anything in the way is hit.
    /// </summary>
    internal static class Engagement
    {
        // How finely a point's distance from an area's centre is drawn: a resolution, not a tunable.
        private const int DistanceSteps = 1000;

        public static void Fire(BattleState state, BattleSection section)
        {
            if (section.IsDestroyed || section.CannotFire(state.Step) != null) return;
            if (Aim(state, section) is FixedVector2 aim && !aim.Equals(section.Position)) section.Fire(state, aim);
        }

        private static FixedVector2? Aim(BattleState state, BattleSection section)
        {
            if (section.Target != null)
                return section.Target.IsDestroyed ? null : InReach(section, section.Target.UnitPositions);

            if (section.GroundTarget is GroundArea area)
            {
                if (InReach(section, new[] { area.Centre }) == null) return null;
                // Each firing goes at a new point in the area, from the seeded random source (MUL-015).
                var angle = FixedAngle.FromRaw(unchecked((uint)(state.Random.NextInt(1 << 16) << 16)));
                var distance = Fixed.FromRaw(area.Radius.Raw * state.Random.NextInt(DistanceSteps + 1) / DistanceSteps);
                return area.Centre + new FixedVector2(angle.Cos(), angle.Sin()) * distance;
            }

            if (section.Protected == null || section.Protected.IsDestroyed || section.Protected.HasEscaped) return null;
            // CMD-010: the nearest enemy, Section or Officer, that can be reached from here.
            var own = state.SideOf(section);
            var enemies = state.Sides.Where(side => side != own).SelectMany(side => side.Brigades).SelectMany(brigade =>
                brigade.Sections.SelectMany(s => s.UnitPositions)
                    .Concat(brigade.Officer.IsDead ? Enumerable.Empty<FixedVector2>() : new[] { brigade.Officer.Position }));
            return InReach(section, enemies);
        }

        /// <summary>The nearest of the points within weapon range, the first on a tie, or null.</summary>
        private static FixedVector2? InReach(BattleSection section, IEnumerable<FixedVector2> points)
        {
            var range = Fixed.FromInt(section.Weapon.Range);
            FixedVector2? nearest = null;
            var best = Fixed.Zero;
            foreach (var point in points)
            {
                var distance = (point - section.Position).Length;
                if (distance > range || (nearest != null && distance >= best)) continue;
                nearest = point;
                best = distance;
            }
            return nearest;
        }
    }
}
