using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// A read-only question of the map, for what is drawn (PCH-015): does tall cover stand on the straight line between two
    /// points? It uses the same ray-against-block maths as a shot (Ballistics), and low cover never counts (HIE-017).
    /// It changes nothing, so the battle state and its hash are untouched.
    /// </summary>
    public static class CoverSight
    {
        /// <summary>True if tall cover stands between the two points, or either point is inside it.</summary>
        public static bool TallCoverBetween(BattleMap map, FixedVector2 from, FixedVector2 to)
        {
            // A ray from one point along (to - from) reaches the other at 1, whatever the distance.
            var along = to - from;
            return map.Cover.Where(c => c.Height == CoverHeight.Tall)
                .Any(c => Ballistics.ToBlock(from, along, c) is Fixed reached && reached <= Fixed.One);
        }
    }
}
