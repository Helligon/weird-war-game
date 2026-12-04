using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A hex a Brigade can move to or attack, and the path to send as the move command.</summary>
    public sealed class ReachedHex
    {
        internal ReachedHex(HexCoord hex, IReadOnlyList<HexCoord> path) { Hex = hex; Path = path; }
        public HexCoord Hex { get; }
        public IReadOnlyList<HexCoord> Path { get; }
    }

    /// <summary>What one Brigade can do with a move order now (SCR-015). Each list is sorted by (Q, R).</summary>
    public sealed class BrigadeReach
    {
        internal BrigadeReach(IReadOnlyList<ReachedHex> moves, IReadOnlyList<ReachedHex> attacks) { Moves = moves; Attacks = attacks; }
        /// <summary>The hexes a move can end on. This can include the Brigade's own hex, by a path out and back.</summary>
        public IReadOnlyList<ReachedHex> Moves { get; }
        /// <summary>The hexes of the enemy Brigades an order can attack (TRN-008).</summary>
        public IReadOnlyList<ReachedHex> Attacks { get; }
    }

    /// <summary>
    /// The hexes a Brigade can move to or attack (SCR-015, SCR-001). Every path is judged by the move command's own checks and walk,
    /// so the movement rules live in one place. Enemies the Faction cannot see are treated as not there (TRN-041, FOW-003): an order
    /// along a returned path may then stop short. A query: it changes nothing and draws nothing (DLV-013, TEC-008).
    /// </summary>
    public static class Reach
    {
        public static BrigadeReach Of(GameState state, string faction, int brigadeId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var moves = new Dictionary<HexCoord, (long Cost, HexCoord[] Path)>();
            var attacks = new Dictionary<HexCoord, (long Cost, HexCoord[] Path)>();
            var mover = state.Brigades.FirstOrDefault(b => b.Id == brigadeId && b.Faction == faction);
            // The turn, phase and game-over checks are the same for every path (TRN-005, TRN-006).
            if (mover != null && state.CheckTurn(new MoveBrigadeCommand(faction, brigadeId, new HexCoord[0])) == null)
            {
                // The cheapest way found into each hex, extended one hex per round. A dearer but shorter way was extended in an
                // earlier round, so the Slow cap (P-SUP-10) loses nothing. Costs are never negative (the limp costs 0) and a hex is
                // extended again only when it gets strictly cheaper, so the rounds end.
                var cheapest = new Dictionary<HexCoord, long> { [mover.Position] = 0 };
                var frontier = new List<(HexCoord Hex, HexCoord[] Path)> { (mover.Position, new HexCoord[0]) };
                while (frontier.Count > 0)
                {
                    var next = new Dictionary<HexCoord, HexCoord[]>();
                    foreach (var from in frontier)
                        foreach (var hex in from.Hex.Neighbours())
                        {
                            var path = from.Path.Append(hex).ToArray();
                            var probe = new MoveBrigadeCommand(faction, brigadeId, path).Probe(state);
                            if (probe == null) continue;
                            var (cost, canEnd, isAttack) = probe.Value;
                            if (isAttack) { Keep(attacks, hex, cost, path); continue; }
                            if (canEnd) Keep(moves, hex, cost, path);
                            if (cheapest.TryGetValue(hex, out var known) && known <= cost) continue;
                            cheapest[hex] = cost;
                            next[hex] = path;
                        }
                    frontier = next.Select(n => (n.Key, n.Value)).ToList();
                }
            }
            return new BrigadeReach(Sorted(moves), Sorted(attacks));
        }

        // Cheapest in SP first; at equal cost the first found, which has the fewest hexes.
        private static void Keep(Dictionary<HexCoord, (long Cost, HexCoord[] Path)> found, HexCoord hex, long cost, HexCoord[] path)
        {
            if (!found.TryGetValue(hex, out var kept) || cost < kept.Cost) found[hex] = (cost, path);
        }

        private static List<ReachedHex> Sorted(Dictionary<HexCoord, (long Cost, HexCoord[] Path)> found)
            => found.OrderBy(f => f.Key.Q).ThenBy(f => f.Key.R).Select(f => new ReachedHex(f.Key, Array.AsReadOnly(f.Value.Path))).ToList();
    }
}
