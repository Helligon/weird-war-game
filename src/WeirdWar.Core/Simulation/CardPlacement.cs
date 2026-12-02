using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The placement rule the Field depot and New FOB Cards share (CRD-023, DEC-124, MED-007). The target is
    /// "&lt;brigade id&gt; &lt;column,row&gt;" (the hex, as in the map file). The hex MUST be on or next to one of the player's own Brigades,
    /// passable, with no location and no enemy Brigade, and MUST NOT be a river hex, bridged or not.
    /// </summary>
    internal static class CardPlacement
    {
        private const int MaxCoordinate = 100000; // as the move command's JSON

        /// <summary>The id of a location made by a Card on <paramref name="hex"/>, such as "depot-6-4".</summary>
        public static string Id(string prefix, HexCoord hex)
        {
            var (c, r) = hex.ToOffset();
            return prefix + "-" + c.ToString(CultureInfo.InvariantCulture) + "-" + r.ToString(CultureInfo.InvariantCulture);
        }

        private static string? TryParse(GameState state, string cardName, string target, out Brigade? brigade, out HexCoord hex)
        {
            brigade = null; hex = default;
            var usage = cardName + " needs the id of one of your Brigades and a hex as its target, like \"3 4,2\"";
            var parts = target.Split(' ');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return usage;
            var pair = parts[1].Split(',');
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out var c)
                || !int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var r)
                || c > MaxCoordinate || r > MaxCoordinate) return usage;
            hex = HexCoord.FromOffset(c, r);
            brigade = state.Brigades.FirstOrDefault(b => b.Id == id);
            return brigade == null ? "There is no Brigade " + id : null;
        }

        /// <summary>The hex of a target, which MUST already have passed <see cref="Check"/>.</summary>
        public static HexCoord HexOf(GameState state, string cardName, string target)
        {
            TryParse(state, cardName, target, out _, out var hex);
            return hex;
        }

        /// <summary>
        /// Null if the target names one of the player's own Brigades and a hex on or next to it, otherwise the reason it does not
        /// (CRD-019, CRD-023). Does not change the state.
        /// </summary>
        public static string? CheckNear(GameState state, FactionState player, string cardName, string ruleId, string target, out HexCoord hex)
        {
            var problem = TryParse(state, cardName, target, out var brigade, out hex);
            if (problem != null) return problem;
            if (brigade!.Faction != player.Id) return "Brigade " + brigade.Id + " belongs to " + brigade.Faction + ", not " + player.Id;
            if (brigade.Position.DistanceTo(hex) > 1) return "Hex " + hex + " is not on or next to Brigade " + brigade.Id + " (" + ruleId + ")";
            return null;
        }

        /// <summary>Null if the target is a valid placement, otherwise the reason it is not. Does not change the state.</summary>
        public static string? Check(GameState state, FactionState player, string cardName, string idPrefix, string target, out HexCoord placed)
        {
            placed = default;
            if (state.Map == null) return "There is no campaign to play " + cardName + " in";
            var problem = CheckNear(state, player, cardName, "CRD-023", target, out placed);
            if (problem != null) return problem;
            var hex = placed;
            if (!state.Map.Contains(hex)) return "Hex " + hex + " is beyond the map edge";
            if (state.Map.TerrainAt(hex) == TerrainType.River) return "Hex " + hex + " is a river hex: no location may stand on one, bridged or not (MED-007)";
            if (state.TerrainCostFactor(hex) == null) return "Hex " + hex + " is impassable " + state.Map.TerrainAt(hex).ToString().ToLowerInvariant() + " (CRD-023)";
            if (state.Locations.Any(l => l.Position == hex)) return "Hex " + hex + " already has a location (CRD-023)";
            if (state.Brigades.Any(b => b.Faction != player.Id && b.Position == hex)) return "Hex " + hex + " is held by an enemy Brigade (CRD-023)";
            if (state.Locations.Any(l => l.Id == Id(idPrefix, hex))) return "A location called " + Id(idPrefix, hex) + " already exists";
            return null;
        }
    }
}
