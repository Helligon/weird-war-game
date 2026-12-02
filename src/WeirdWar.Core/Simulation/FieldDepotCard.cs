using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Field depot" Card (CRD-023, SUP-014, SUP-026, MAP-015), single-use: places a Supply ST owned by the player on or next to one
    /// of the player's own Brigades, on a passable hex with no location and no enemy Brigade (DEC-124). No location may stand on a river
    /// hex, bridged or not (MED-007). The target is "&lt;brigade id&gt; &lt;column,row&gt;" (the hex, as in the map file). The new ST is of the
    /// ordinary Supply type (MAP-015), permanent and capturable like any other (TRN-009), so Income and resupply treat it as any Supply ST.
    /// </summary>
    internal sealed class FieldDepotCard : ICardEffect
    {
        public const string CardId = "fieldDepot";
        private const int MaxCoordinate = 100000; // as the move command's JSON

        private static string Id(HexCoord hex)
        {
            var (c, r) = hex.ToOffset();
            return "depot-" + c.ToString(CultureInfo.InvariantCulture) + "-" + r.ToString(CultureInfo.InvariantCulture);
        }

        private static string? TryParse(GameState state, string target, out Brigade? brigade, out HexCoord hex)
        {
            brigade = null; hex = default;
            const string usage = "Field depot needs the id of one of your Brigades and a hex as its target, like \"3 4,2\"";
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

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null) return "There is no campaign to play Field depot in";
            var problem = TryParse(state, target, out var brigade, out var hex);
            if (problem != null) return problem;
            if (brigade!.Faction != player.Id) return "Brigade " + brigade.Id + " belongs to " + brigade.Faction + ", not " + player.Id;
            if (brigade.Position.DistanceTo(hex) > 1) return "Hex " + hex + " is not on or next to Brigade " + brigade.Id + " (CRD-023)";
            if (!state.Map.Contains(hex)) return "Hex " + hex + " is beyond the map edge";
            if (state.Map.TerrainAt(hex) == TerrainType.River) return "Hex " + hex + " is a river hex: no location may stand on one, bridged or not (MED-007)";
            if (state.TerrainCostFactor(hex) == null) return "Hex " + hex + " is impassable " + state.Map.TerrainAt(hex).ToString().ToLowerInvariant() + " (CRD-023)";
            if (state.Locations.Any(l => l.Position == hex)) return "Hex " + hex + " already has a location (CRD-023)";
            if (state.Brigades.Any(b => b.Faction != player.Id && b.Position == hex)) return "Hex " + hex + " is held by an enemy Brigade (CRD-023)";
            if (state.Locations.Any(l => l.Id == Id(hex))) return "A location called " + Id(hex) + " already exists";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryParse(state, target, out _, out var hex);
            state.AddLocation(new LocationState(new Location(Id(hex), LocationType.Supply, hex, null), player.Id));
        }
    }
}
