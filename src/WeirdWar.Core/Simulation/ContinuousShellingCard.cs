using System.Globalization;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Continuous Shelling" Card (BOM-022, CRD-010), on the player's own HQ or Artillery Brigade, named by its id. It ends an
    /// HQ's cooldown (BOM-012), or lets a Brigade that has fired this turn fire once more (BOM-023); the Brigade still cannot move
    /// (BOM-011). The next shot still costs SP (BOM-024). With nothing to reload the play is rejected (BOM-031), as it is on a
    /// Brigade that has fought this turn, which could not fire (BOM-033), or has no gun able to fire (BOM-035). Bombers are not built.
    /// </summary>
    internal sealed class ContinuousShellingCard : ICardEffect
    {
        public const string CardId = "continuousShelling";

        private static Brigade? FindBrigade(GameState state, string target)
            => int.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? state.Brigades.FirstOrDefault(b => b.Id == id) : null;

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.BombardRules == null) return "There is no campaign to bombard in";
            var l = state.Locations.FirstOrDefault(x => x.Id == target);
            // FOW-023: a location that is not the player's is answered as a missing one.
            if (l == null || l.Owner != player.Id)
            {
                var b = FindBrigade(state, target);
                // FOW-021: an enemy Brigade gets the same reason as an unknown one.
                if (b == null || b.Faction != player.Id) return "Continuous Shelling needs the id of your HQ or Artillery Brigade as its target, and this is not owned by " + player.Id;
                if (BombardCommand.Guns(b) == 0) return "Brigade " + b.Id + " has no field gun Section (BOM-022)";
                if (!b.HasBombardedIn(state.TurnNumber)) return "Brigade " + b.Id + " has not bombarded this turn (BOM-031)";
                if (b.HasFoughtIn(state.TurnNumber)) return "Brigade " + b.Id + " has fought a battle this turn and cannot bombard (BOM-033)";
                if (!BombardCommand.GunsReady(b, state.TurnNumber).Any()) return "Brigade " + b.Id + " has no gun able to fire (BOM-035)";
                if (b.IsReloadedIn(state.TurnNumber)) return "Brigade " + b.Id + " is already reloaded (BOM-031)";
                return null;
            }
            if (l.Type != LocationType.Hq) return l.Id + " is not an HQ (CRD-010, BOM-022)";
            if (state.TurnNumber >= l.BombardReadyTurn) return l.Id + " is not on cooldown (BOM-012, BOM-031)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var l = state.Locations.FirstOrDefault(x => x.Id == target);
            if (l != null) l.BombardReadyTurn = 0;
            else FindBrigade(state, target)!.ReloadedTurn = state.TurnNumber;
        }
    }
}
