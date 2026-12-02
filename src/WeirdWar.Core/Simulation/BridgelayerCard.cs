using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Bridgelayer" Card (CRD-019, MAP-054): places a bridge on a single river hex that has no bridge and has passable land on opposite
    /// sides, meaning two neighbours opposite each other that are both passable land (DEC-121). A river hex, bridged or not, is not land.
    /// The target is "&lt;brigade id&gt; &lt;column,row&gt;" as for the other placement Cards: the hex MUST be on or next to one of the
    /// player's own Brigades. The bridge records the Faction that built it (MAP-057), which has no other effect. A bridge is terrain, not a location (MAP-054), so nothing else is added.
    /// </summary>
    internal sealed class BridgelayerCard : ICardEffect
    {
        public const string CardId = "bridgelayer";
        private static bool IsPassableLand(GameState state, HexCoord hex) =>
            state.Map!.Contains(hex) && state.Map.TerrainAt(hex) != TerrainType.River && state.TerrainCostFactor(hex) != null;

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null) return "There is no campaign to play Bridgelayer in";
            var near = CardPlacement.CheckNear(state, player, "Bridgelayer", "CRD-019", target, out var hex); // on or next to an own Brigade
            if (near != null) return near;
            var problem = state.CheckBridge(hex); // river hex, no bridge yet (MAP-054, CRD-019)
            if (problem != null) return problem;
            var around = hex.Neighbours();
            for (var i = 0; i < 3; i++)
                if (IsPassableLand(state, around[i]) && IsPassableLand(state, around[i + 3])) return null;
            return "Hex " + hex + " has no pair of opposite neighbours that are both passable land (CRD-019)";
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            state.AddBridge(CardPlacement.HexOf(state, "Bridgelayer", target), player.Id);
        }
    }
}
