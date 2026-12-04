using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Forced march" Card (CRD-022, P-CRD-06): one move of up to P-CRD-06 hexes, played all at once. The target is
    /// "&lt;brigade id&gt; &lt;column,row&gt; ..." (the hexes entered, in order, as in the map file). The path rules are the move command's
    /// (adjacent hexes, map edge, impassable terrain and enemy-held hexes: TRN-023, TRN-024; no ending on an occupied hex: TRN-020).
    /// A path that runs into an enemy the player cannot see halts before it with no battle, and the Card is still spent (CRD-031, TRN-041).
    /// The unspent hexes are kept on the Brigade until the turn ends, for ForcedMarchContinueCommand (CRD-031). The Brigade spots from every hex entered (FOW-013).
    /// Nothing is played while a battle is unsettled (BIN-014). Being next to an enemy has no effect (TRN-003). A path whose last hex holds an
    /// enemy is an attack (CRD-022, TRN-008): the Brigade walks to the hex before it and the battle starts. The enemy hex is one of the
    /// P-CRD-06 hexes, the attack costs no SP, and the hex before it may not hold a friendly Brigade.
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
            if (mover.Faction != player.Id) return "There is no Brigade " + mover.Id; // FOW-021
            var most = state.ForcedMarchHexes;
            if (mover.HasFoughtIn(state.TurnNumber)) return Fought(mover);
            if (mover.HasBombardedIn(state.TurnNumber)) return Bombarded(mover);
            if (path.Count > most) return "Forced march moves up to " + most + " hexes (P-CRD-06) and this path has " + path.Count;
            return CheckPath(state, mover, path);
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryParse(state, target, out var brigade, out var path);
            var walked = March(state, brigade!, path);
            // CRD-031: only a halt leaves hexes to use. A later halt replaces what an earlier one left (DEC-146).
            if (walked != null) KeepUnspent(state, brigade!, state.ForcedMarchHexes - walked.Value);
        }

        internal static void KeepUnspent(GameState state, Brigade mover, int hexes)
        {
            mover.MarchTurn = state.TurnNumber;
            mover.MarchHexesLeft = hexes;
        }

        /// <summary>Why the mover may not march this path, or null; TRN-031 and the length are the caller's to check. Shared by the Card and the further order (CRD-031).</summary>
        internal static string? CheckPath(GameState state, Brigade mover, IReadOnlyList<HexCoord> path)
        {
            var problemOnPath = Walk(state, mover, path, out var walked, out _, out _);
            if (problemOnPath != null) return problemOnPath;
            // The Brigade ends, or attacks from, the last hex it walks to.
            var end = walked.Count > 0 ? walked[walked.Count - 1] : mover.Position;
            var onEnd = state.Brigades.FirstOrDefault(b => b.Id != mover.Id && b.Faction == mover.Faction && b.Position == end);
            if (onEnd != null) return "Hex " + end + " is held by Brigade " + onEnd.Id + "; two Brigades cannot share a hex (TRN-008, TRN-020)";
            return null;
        }

        internal static string Fought(Brigade mover) => "Brigade " + mover.Id + " has fought a battle this turn and cannot move again (TRN-031)";

        internal static string Bombarded(Brigade mover) => "Brigade " + mover.Id + " has bombarded this turn and cannot move again (BOM-011)";

        /// <summary>Moves a checked path. Returns the hexes walked when an unseen enemy halted it (CRD-031), else null.</summary>
        internal static int? March(GameState state, Brigade mover, IReadOnlyList<HexCoord> path)
        {
            Walk(state, mover, path, out var walked, out var foe, out var halt);
            if (halt >= 0) // CRD-031, TRN-041: stop before the unseen enemy; no battle, no reroute
            {
                foe = null;
                walked.RemoveRange(halt, walked.Count - halt);
            }
            foreach (var hex in walked)
            {
                mover.Position = hex;
                state.UpdateKnowledge(mover.Faction); // FOW-013: spot from every hex entered, not only the last
            }
            if (foe != null) state.StartBattle(mover.Id, foe.Id); // CRD-022, TRN-008
            return halt >= 0 ? walked.Count : (int?)null;
        }

        /// <summary>
        /// The single walk along the path, used by CanPlay and Apply. It changes nothing. Reads the path as if enemies the player
        /// cannot see were not there (FOW-003): gives the hexes entered, the seen enemy attacked if any, and the index of the first hex
        /// holding an unseen enemy (-1 for none), where Apply cuts the walk. Returns why the path is refused, or null.
        /// </summary>
        private static string? Walk(GameState state, Brigade mover, IReadOnlyList<HexCoord> path, out List<HexCoord> walked, out Brigade? foe, out int halt)
        {
            walked = new List<HexCoord>(); foe = null; halt = -1;
            var from = mover.Position;
            for (var i = 0; i < path.Count; i++)
            {
                var hex = path[i];
                if (from.DistanceTo(hex) != 1) return "Hex " + hex + " is not next to " + from;
                if (!state.Map!.Contains(hex)) return "Hex " + hex + " is beyond the map edge (TRN-023)";
                if (state.TerrainCostFactor(hex) == null) return "Hex " + hex + " is impassable " + state.Map.TerrainAt(hex).ToString().ToLowerInvariant() + " (TRN-023, TRN-024)";
                var enemy = EnemyAt(state, mover, hex);
                if (enemy != null)
                {
                    if (state.IsHidden(mover.Faction, hex)) { if (halt < 0) halt = i; } // TRN-041: judged as the order is given
                    // TRN-008: an enemy on the last hex is the attack's target. Anywhere else it blocks (TRN-023).
                    else if (i != path.Count - 1) return "Hex " + hex + " is held by an enemy Brigade (TRN-023)";
                    else
                    {
                        foe = enemy;
                        break;
                    }
                }
                walked.Add(hex);
                from = hex;
            }
            return null;
        }

        private static Brigade? EnemyAt(GameState state, Brigade mover, HexCoord hex)
            => state.Brigades.FirstOrDefault(b => b.Faction != mover.Faction && b.Position == hex);
    }
}
