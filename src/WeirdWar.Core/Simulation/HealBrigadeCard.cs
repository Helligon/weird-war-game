using System.Globalization;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Heal Brigade" Card (CRD-001, BRG-041): heals one of the player's own Brigades anywhere on the map by the Card's
    /// <see cref="CardType.HealShare"/> (50%, a fraction from the Card data, TEC-018) of its maximum total health, rounded up, spread over
    /// its Sections by <see cref="BaseRules.Spread"/> (BRG-041, DEC-134), so no Section goes above its maximum. The target is the Brigade's
    /// id. Interim choices from the Story: an enemy Brigade is rejected, as the repair Cards do. Playing it on a Brigade at full health is
    /// also rejected (as the repair Cards are), which the Card text does not say. No random draw.
    /// </summary>
    internal sealed class HealBrigadeCard : ICardEffect
    {
        public const string CardId = "healBrigade";

        private static Brigade? Find(GameState state, string target)
            => int.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? state.Brigades.FirstOrDefault(b => b.Id == id) : null;

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.SectionTypes == null || state.Cards == null) return "There is no campaign with Brigades to heal";
            var b = Find(state, target);
            if (b == null) return "Heal Brigade needs the id of one of your Brigades as its target";
            if (b.Faction != player.Id) return "Brigade " + b.Id + " belongs to " + b.Faction + ", not " + player.Id + " (CRD-010)";
            if (b.Sections.Sum(s => s.Health) >= BaseRules.MaxTotal(b, state.SectionTypes)) return "Brigade " + b.Id + " is already at full health";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var b = Find(state, target)!;
            state.Cards!.TryGet(CardId, out var card);
            var amount = (int)System.Math.Ceiling(card.HealShare * BaseRules.MaxTotal(b, state.SectionTypes!));
            BaseRules.Spread(b, state.SectionTypes!, amount);
        }
    }
}
