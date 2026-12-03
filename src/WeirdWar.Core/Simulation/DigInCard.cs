using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Dig in" Card (CRD-028): places permanent trenches on a hex where one of the player's own Brigades stands. The target is
    /// "&lt;column,row&gt;". The trenches belong to the hex and to no Faction. Its CP cost is P-CRD-10, kept as the Card's cpCost in the
    /// data. Who sees them is in <see cref="FogOfWar.TrenchesInView"/>.
    /// The target must be a passable terrain hex with no HQ, FOB, ST or bridged river (DEC-149). The own-Brigade check comes first, so
    /// a reason never tells anything about a hex the player has no Brigade on.
    /// </summary>
    internal sealed class DigInCard : ICardEffect
    {
        public const string CardId = "digIn";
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
            if (state.Map == null) return "There is no campaign to dig in on";
            if (!TryHex(target, out var hex)) return "Dig in needs a hex as its target, like \"4,2\"";
            if (!state.Brigades.Any(b => b.Faction == player.Id && b.Position == hex)) return "None of your Brigades stands on hex " + hex + " (CRD-028)";
            // The map's own terrain: a river is not passable terrain here, bridged or not (DEC-149).
            if (!state.Map.IsPassable(hex)) return "Hex " + hex + " is not a passable terrain hex (CRD-028)";
            if (state.Locations.Any(l => l.Position == hex)) return "Hex " + hex + " has an HQ, FOB or ST (CRD-028)";
            if (state.HasTrenches(hex)) return "Hex " + hex + " already has trenches (CRD-028)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryHex(target, out var hex);
            state.AddTrenches(hex);
        }
    }
}
