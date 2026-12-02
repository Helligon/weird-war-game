using System.Globalization;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>One Recon reveal (FOW-005): the revealing Faction, the chosen hex, and the last turn number it lasts to (FOW-008). In the hash while it lasts.</summary>
    public sealed class ReconReveal
    {
        /// <summary>
        /// P-FOW-02 (decided): a reveal lasts for the rest of the turn it is played and through the enemy's next turn, so it ends one turn
        /// later. Turn numbers count every Faction's turn (EndTurnCommand), so the enemy's next turn is the next number.
        /// </summary>
        internal const int ExtraTurns = 1;

        internal ReconReveal(string faction, HexCoord centre, int untilTurn) { Faction = faction; Centre = centre; UntilTurn = untilTurn; }
        public string Faction { get; }
        public HexCoord Centre { get; }

        /// <summary>The turn number whose end ends the reveal.</summary>
        public int UntilTurn { get; }
    }

    /// <summary>
    /// The "Recon" Card (FOW-005, FOW-008): reveals a chosen hex and its on-map neighbours to the player for the rest of this turn and the
    /// enemy's next turn. The target is "&lt;column,row&gt;". Any hex on the map may be chosen: FOW-005 sets no range and no sight condition.
    /// The reveal is the player's only (FOW-003). It is not a Brigade's sight, so it never identifies a Brigade (FOW-012, FOW-017).
    /// </summary>
    internal sealed class ReconCard : ICardEffect
    {
        public const string CardId = "recon";
        private const int MaxCoordinate = 100000; // as the move command's JSON

        private static bool TryHex(string target, out HexCoord hex)
        {
            hex = default;
            var pair = target.Split(',');
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out var c)
                || !int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var r)
                || c > MaxCoordinate || r > MaxCoordinate) return false;
            hex = HexCoord.FromOffset(c, r);
            return true;
        }

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null) return "There is no campaign to play Recon in";
            if (!TryHex(target, out var hex)) return "Recon needs a hex as its target, like \"4,2\"";
            if (!state.Map.Contains(hex)) return "Hex " + hex + " is not on the map (FOW-005)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryHex(target, out var hex);
            state.AddReconReveal(player.Id, hex);
        }
    }
}
