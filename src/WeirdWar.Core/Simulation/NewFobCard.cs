using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "New FOB" Card (MAP-011, CRD-023), single-use: places an FOB owned by the player, with no ST under it. The hex MUST meet the
    /// placement rule the Field depot shares (<see cref="CardPlacement"/>) and also lie within the player's territory (MAP-011). The target
    /// is "&lt;brigade id&gt; &lt;column,row&gt;". The FOB is a location of type FOB, so Income (MAP-031), resupply (MAP-008) and territory
    /// (MAP-016) treat it as any FOB. It costs the Card's own CP, not the rising upgrade cost (MAP-011), and does not count as an upgrade.
    /// </summary>
    internal sealed class NewFobCard : ICardEffect
    {
        public const string CardId = "newFob";
        private const string Name = "New FOB";
        private const string Prefix = "fob";

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            var problem = CardPlacement.Check(state, player, Name, Prefix, target, out var hex);
            if (problem != null) return problem;
            if (state.Territory == null || !state.Territory.HexesOf(state, player.Id).Contains(hex))
                return "Hex " + hex + " is outside the territory of " + player.Id + " (MAP-011)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var hex = CardPlacement.HexOf(state, Name, target);
            state.AddLocation(new LocationState(new Location(CardPlacement.Id(Prefix, hex), LocationType.Fob, hex, null), player.Id, state.BaseRules!.MaxHealth(LocationType.Fob))); // MAP-012: full health.
        }
    }
}
