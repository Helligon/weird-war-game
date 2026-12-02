using System.Globalization;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Bridgelayer" Card (CRD-019, MAP-054): places a bridge on a single river hex that has no bridge and has passable land on opposite
    /// sides, meaning two neighbours opposite each other that are both passable land (DEC-121). A river hex, bridged or not, is not land.
    /// The target is the hex, "&lt;column,row&gt;" as in the map file. A bridge is terrain, not a location (MAP-054), so nothing else is added.
    /// </summary>
    internal sealed class BridgelayerCard : ICardEffect
    {
        public const string CardId = "bridgelayer";
        private const int MaxCoordinate = 100000; // as the move command's JSON
        private const string Usage = "Bridgelayer needs a hex as its target, like \"4,2\"";

        private static bool TryParse(string target, out HexCoord hex)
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

        private static bool IsPassableLand(GameState state, HexCoord hex) =>
            state.Map!.Contains(hex) && state.Map.TerrainAt(hex) != TerrainType.River && state.TerrainCostFactor(hex) != null;

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (!TryParse(target, out var hex)) return Usage;
            var problem = state.CheckBridge(hex); // river hex, no bridge yet (MAP-054, CRD-019)
            if (problem != null) return problem;
            var around = hex.Neighbours();
            for (var i = 0; i < 3; i++)
                if (IsPassableLand(state, around[i]) && IsPassableLand(state, around[i + 3])) return null;
            return "Hex " + hex + " has no pair of opposite neighbours that are both passable land (CRD-019)";
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryParse(target, out var hex);
            state.AddBridge(hex);
        }
    }
}
