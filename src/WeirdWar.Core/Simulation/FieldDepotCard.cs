using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Field depot" Card (CRD-023, SUP-014, SUP-026, MAP-015), single-use: places a Supply ST owned by the player on or next to one
    /// of the player's own Brigades, on a passable hex with no location and no enemy Brigade (DEC-124). No location may stand on a river
    /// hex, bridged or not (MED-007). The placement checks are shared with New FOB (<see cref="CardPlacement"/>). The new ST is of the
    /// ordinary Supply type (MAP-015), permanent and capturable like any other (TRN-009), so Income and resupply treat it as any Supply ST.
    /// </summary>
    internal sealed class FieldDepotCard : ICardEffect
    {
        public const string CardId = "fieldDepot";
        private const string Name = "Field depot";
        private const string Prefix = "depot";

        public string? CanPlay(GameState state, FactionState player, string target) =>
            CardPlacement.Check(state, player, Name, Prefix, target, out _);

        public void Apply(GameState state, FactionState player, string target)
        {
            var hex = CardPlacement.HexOf(state, Name, target);
            state.AddLocation(new LocationState(new Location(CardPlacement.Id(Prefix, hex), LocationType.Supply, hex, null), player.Id));
        }
    }
}
