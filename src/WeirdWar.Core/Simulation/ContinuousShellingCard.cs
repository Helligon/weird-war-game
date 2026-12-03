using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Continuous Shelling" Card, HQ part (BOM-022, CRD-010): reloads one of the player's own HQs, ending its cooldown (BOM-012).
    /// The target is the HQ's id. The next shot still costs SP (BOM-024) and starts the cooldown again. On an HQ that is not reloading
    /// it may be played and does nothing (the Story's interim). Artillery Brigades and Bombers are not built yet.
    /// </summary>
    internal sealed class ContinuousShellingCard : ICardEffect
    {
        public const string CardId = "continuousShelling";

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.BombardRules == null) return "There is no campaign to bombard in";
            var l = state.Locations.FirstOrDefault(x => x.Id == target);
            if (l == null) return "Continuous Shelling needs the id of your HQ as its target";
            if (l.Owner != player.Id) return l.Id + " is not owned by " + player.Id + " (CRD-010, BOM-022)";
            if (l.Type != LocationType.Hq) return l.Id + " is not an HQ (CRD-010, BOM-022)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var l = state.Locations.First(x => x.Id == target);
            // Only a cooldown still running is cleared, so on a loaded HQ nothing changes.
            if (state.TurnNumber < l.BombardReadyTurn) l.BombardReadyTurn = 0;
        }
    }
}
