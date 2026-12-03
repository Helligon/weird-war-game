using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Retreat hexes and retreat movement (TRN-017, TRN-019, TRN-021, TRN-022, TRN-023, TRN-014), voluntary or after a
    /// defeat. A retreat hex is one of the adjacent hexes away from the attack; the Brigade ends there, or further along the
    /// same straight line when friendly Brigades are in the way. Nothing here takes SP, and nothing here decides when a retreat
    /// happens. <see cref="To"/> and <see cref="AfterDefeat"/> may only be called from inside a command's Apply (DLV-013).
    /// </summary>
    internal static class Retreat
    {
        /// <summary>The usable retreat hexes of a defender attacked from <paramref name="attackFrom"/>, in neighbour order (TRN-017, TRN-023).</summary>
        internal static IReadOnlyList<HexCoord> UsableHexes(GameState state, Brigade defender, HexCoord attackFrom)
            // TRN-017: neither the hex the attack came from (distance 0) nor one next to it (distance 1).
            => defender.Position.Neighbours()
                .Where(n => n.DistanceTo(attackFrom) > 1 && Line(state, defender, n) != null)
                .ToList();

        /// <summary>Why <paramref name="faction"/> may not pick this hex for a voluntary retreat, or null when it may (TRN-019).</summary>
        internal static string? CheckPick(GameState state, string faction, Brigade defender, HexCoord attackFrom, HexCoord pick)
        {
            if (faction != defender.Faction) return "Only the defender picks the retreat hex (TRN-019)";
            if (!UsableHexes(state, defender, attackFrom).Contains(pick)) return "Hex " + pick + " is not a usable retreat hex (TRN-017)";
            return null;
        }

        /// <summary>Moves the defender through a usable retreat hex to the first free hex of that line (TRN-021), spotting from each hex entered (FOW-013).</summary>
        internal static void To(GameState state, Brigade defender, HexCoord pick)
        {
            foreach (var hex in Line(state, defender, pick)!)
            {
                defender.Position = hex;
                state.UpdateKnowledge(defender.Faction);
            }
        }

        /// <summary>
        /// A beaten defender's retreat (TRN-013): to a usable hex picked from the seeded source (TRN-019), free (TRN-017).
        /// With no usable hex it is destroyed (TRN-014).
        /// </summary>
        internal static void AfterDefeat(GameState state, Brigade defender, HexCoord attackFrom)
        {
            var usable = UsableHexes(state, defender, attackFrom);
            if (usable.Count == 0) state.WipeOut(defender);
            else To(state, defender, usable[state.Random.NextInt(usable.Count)]);
        }

        /// <summary>
        /// The hexes entered when retreating through the adjacent hex <paramref name="first"/>: straight on while a friendly
        /// Brigade holds the hex (TRN-021), ending on the first free one (TRN-020). Null when an impassable hex, the map edge
        /// or an enemy comes first (TRN-022, TRN-023).
        /// </summary>
        private static List<HexCoord>? Line(GameState state, Brigade defender, HexCoord first)
        {
            var dq = first.Q - defender.Position.Q;
            var dr = first.R - defender.Position.R;
            var line = new List<HexCoord>();
            for (var hex = first; ; hex = new HexCoord(hex.Q + dq, hex.R + dr))
            {
                if (state.TerrainCostFactor(hex) == null) return null; // off the map included
                var holder = state.Brigades.FirstOrDefault(b => b.Position == hex);
                if (holder != null && holder.Faction != defender.Faction) return null;
                line.Add(hex);
                if (holder == null) return line;
            }
        }
    }
}
