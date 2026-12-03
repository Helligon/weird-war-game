using System.Globalization;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Rousing Speech" Card (CRD-030): raises the base morale of one of the player's own Brigades by P-CRD-07 percentage points,
    /// capped at 100 (MOR-016). The target is the Brigade's id. A Brigade already at 100 is rejected. Another Faction's Brigade gets the
    /// same reason as an unknown id, so a rejection tells nothing about a Brigade the player may not see (FOW-003).
    /// </summary>
    internal sealed class RousingSpeechCard : ICardEffect
    {
        public const string CardId = "rousingSpeech";

        private static Brigade? Find(GameState state, FactionState player, string target)
            => int.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                ? state.Brigades.FirstOrDefault(b => b.Id == id && b.Faction == player.Id) : null;

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.BattleRules == null) return "There is no campaign with Brigades to rouse";
            var b = Find(state, player, target);
            if (b == null) return "Rousing Speech needs the id of one of your Brigades as its target (CRD-030)";
            if (state.MoraleOf(b) >= BattleRules.MaxMorale) return "Brigade " + b.Id + " is already at 100% morale (CRD-030, MOR-016)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
            => state.ChangeMorale(Find(state, player, target)!, state.RousingSpeechBonus);
    }
}
