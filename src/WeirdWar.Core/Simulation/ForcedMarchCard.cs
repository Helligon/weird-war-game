using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Forced march" Card (CRD-022, P-CRD-06): one move of up to P-CRD-06 hexes, played all at once. The target is
    /// "&lt;brigade id&gt; &lt;column,row&gt; ..." (the hexes entered, in order, as in the map file). The path rules are the move command's
    /// (adjacent hexes, map edge, impassable terrain and enemy-held hexes: TRN-023, TRN-024; no ending on an occupied hex: TRN-020),
    /// and a Brigade in a pending battle cannot move (TRN-037). Being next to an enemy has no effect (TRN-003). A Forced march does not yet
    /// end in an attack (CRD-022, BT1-320), so an enemy's hex still blocks it.
    /// Plain readings, for Alex to check: the hexes cost no SP ("free of SP" in the Card table), and they are not added to the hexes moved this
    /// turn, so they never count toward the Slow cap (P-SUP-10).
    /// </summary>
    internal sealed class ForcedMarchCard : ICardEffect
    {
        public const string CardId = "forcedMarch";
        private const int MaxCoordinate = 100000; // as the move command's JSON

        private static string? TryParse(GameState state, string target, out Brigade? brigade, out List<HexCoord> path)
        {
            brigade = null; path = new List<HexCoord>();
            const string usage = "Forced march needs the id of one of your Brigades and the hexes to enter as its target, like \"3 4,2 5,2\"";
            var parts = target.Split(' ');
            if (parts.Length < 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return usage;
            for (var i = 1; i < parts.Length; i++)
            {
                var pair = parts[i].Split(',');
                if (pair.Length != 2
                    || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out var c)
                    || !int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var r)
                    || c > MaxCoordinate || r > MaxCoordinate) return usage;
                path.Add(HexCoord.FromOffset(c, r));
            }
            brigade = state.Brigades.FirstOrDefault(b => b.Id == id);
            return brigade == null ? "There is no Brigade " + id : null;
        }

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null) return "There is no campaign to play Forced march in";
            var problem = TryParse(state, target, out var brigade, out var path);
            if (problem != null) return problem;
            var mover = brigade!;
            if (mover.Faction != player.Id) return "Brigade " + mover.Id + " belongs to " + mover.Faction + ", not " + player.Id;
            if (state.Battles.Any(x => x.Involves(mover.Id)))
                return "Brigade " + mover.Id + " is in a battle that has started and cannot move (TRN-037)";
            var most = state.ForcedMarchHexes;
            if (path.Count > most) return "Forced march moves up to " + most + " hexes (P-CRD-06) and this path has " + path.Count;

            var from = mover.Position;
            foreach (var hex in path)
            {
                if (from.DistanceTo(hex) != 1) return "Hex " + hex + " is not next to " + from;
                if (!state.Map.Contains(hex)) return "Hex " + hex + " is beyond the map edge (TRN-023)";
                if (state.TerrainCostFactor(hex) == null) return "Hex " + hex + " is impassable " + state.Map.TerrainAt(hex).ToString().ToLowerInvariant() + " (TRN-023, TRN-024)";
                if (state.Brigades.Any(b => b.Id != mover.Id && b.Faction != mover.Faction && b.Position == hex)) return "Hex " + hex + " is held by an enemy Brigade (TRN-023)";
                from = hex;
            }
            var onEnd = state.Brigades.FirstOrDefault(b => b.Id != mover.Id && b.Position == from);
            if (onEnd != null) return "Hex " + from + " is held by Brigade " + onEnd.Id + "; two Brigades cannot share a hex (TRN-020)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryParse(state, target, out var brigade, out var path);
            brigade!.Position = path[path.Count - 1];
        }
    }
}
