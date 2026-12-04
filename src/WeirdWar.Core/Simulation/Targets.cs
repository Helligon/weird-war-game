using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A hex a base can attack now, and the command to send for it.</summary>
    public sealed class BaseAttackTarget
    {
        internal BaseAttackTarget(HexCoord hex, BaseAttackCommand command) { Hex = hex; Command = command; }
        public HexCoord Hex { get; }
        public BaseAttackCommand Command { get; }
    }

    /// <summary>
    /// The valid targets for bombardment and base attacks (SCR-005, SCR-004, SCR-001). Each is judged by the turn checks and the
    /// command's own validation, so the rules live in one place. Only hexes in the Faction's view are tried, so nothing unseen
    /// shows (FOW-003, BOM-007). Lists are sorted by (Q, R). Queries: they change nothing and draw nothing (DLV-013, TEC-008).
    /// </summary>
    public static class Targets
    {
        /// <summary>The hexes an HQ can bombard now (BOM-007, BOM-013, BOM-029).</summary>
        public static IReadOnlyList<HexCoord> Bombardment(GameState state, string faction, string locationId)
            => Bombardable(state, faction, hex => new BombardCommand(faction, locationId, hex));

        /// <summary>The hexes a Brigade can bombard now (BOM-008, BOM-023, BOM-033).</summary>
        public static IReadOnlyList<HexCoord> Bombardment(GameState state, string faction, int brigadeId)
            => Bombardable(state, faction, hex => new BombardCommand(faction, null, hex, brigadeId));

        /// <summary>The enemy Brigades an HQ or FOB can attack now (MAP-036, MAP-043, MAP-044).</summary>
        public static IReadOnlyList<BaseAttackTarget> BaseAttack(GameState state, string faction, string locationId)
        {
            var visible = new HashSet<HexCoord>(Visible(state, faction));
            return state.Brigades.Where(b => b.Faction != faction && visible.Contains(b.Position))
                .OrderBy(b => b.Position.Q).ThenBy(b => b.Position.R).ThenBy(b => b.Id)
                .Select(b => new BaseAttackTarget(b.Position, new BaseAttackCommand(faction, locationId, b.Id)))
                .Where(t => Accepts(state, t.Command))
                .ToList();
        }

        /// <summary>The most SP the resupply command would move to a Brigade now, or 0 if it is refused (SUP-028, P-SUP-08).</summary>
        public static int Resupply(GameState state, string faction, int brigadeId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!Accepts(state, new DistributeSpCommand(faction, brigadeId, 1))) return 0;
            var brigade = state.Brigades.Single(b => b.Id == brigadeId);
            return Math.Min(state.Supply!.CapacityOf(brigade) - brigade.SP, state.Factions.Single(f => f.Id == faction).Reserve);
        }

        private static IReadOnlyList<HexCoord> Bombardable(GameState state, string faction, Func<HexCoord, BombardCommand> command)
            => Visible(state, faction).Where(hex => Accepts(state, command(hex))).ToList();

        private static IReadOnlyList<HexCoord> Visible(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return state.FogOfWar?.VisibleHexes(state, faction) ?? Array.Empty<HexCoord>();
        }

        private static bool Accepts(GameState state, ICommand command) => (state.CheckTurn(command) ?? command.Validate(state)) == null;
    }
}
