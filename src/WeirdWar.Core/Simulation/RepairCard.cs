using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Hasty Repairs" and "Fortified Position" Cards (MAP-040, CRD-010): restore a share of the maximum health of one of the player's
    /// own HQs or FOBs. The share is the Card's <see cref="CardType.RepairShare"/> from the Card data (25% and 50%, stored as fractions,
    /// TEC-018). The target is the location's id. The base MUST be owned by the player, have health (HQ or FOB, MAP-032) and be below its
    /// maximum (DEC-134). Rounding up, at least 1, and the cap at the maximum are the Feature's interim. An enemy base is rejected: the
    /// rules do not say, and "restore an HQ's or FOB's health" is read as the player's own.
    /// </summary>
    internal sealed class RepairCard : ICardEffect
    {
        public const string HastyRepairsId = "hastyRepairs";
        public const string FortifiedPositionId = "fortifiedPosition";

        private readonly string _cardId;

        public RepairCard(string cardId) { _cardId = cardId; }

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.BaseRules == null || state.Cards == null) return "There is no campaign with bases to repair";
            var l = state.Locations.FirstOrDefault(x => x.Id == target);
            // FOW-023: one reason for a missing location and for one that is not the player's.
            if (l == null || l.Owner != player.Id) return "A repair Card needs the id of one of your HQs or FOBs as its target, and this is not owned by " + player.Id + " (CRD-010, MAP-040)";
            if (!BaseRules.HasHealth(l.Type)) return l.Id + " has no health to restore (MAP-032, MAP-040)";
            if (l.Health >= state.BaseRules.MaxHealth(l.Type)) return l.Id + " is already at full health (MAP-040)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var l = state.Locations.First(x => x.Id == target);
            state.Cards!.TryGet(_cardId, out var card);
            var max = state.BaseRules!.MaxHealth(l.Type);
            l.Health = System.Math.Min(max, l.Health + state.BaseRules.RepairAmount(l.Type, card.RepairShare));
        }
    }
}
