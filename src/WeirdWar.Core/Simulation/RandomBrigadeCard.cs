namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Random small Brigade" Card (BRG-008, BRG-042, BRG-043): playing it draws P-CRD-09 random Sections, which become the Faction's
    /// one pending roll (BRG-039) with no location. The target is not used. The Card stays in the hand and is used up only when the
    /// Brigade is confirmed (CRD-025). The re-roll and confirm are the forming commands (BRG-037), where the officer and the HQ or FOB
    /// are chosen (interim: the officer at confirm, as for a rolled Brigade).
    /// </summary>
    internal sealed class RandomBrigadeCard : ICardEffect
    {
        public const string CardId = "randomBrigade";

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            if (player.PendingRoll != null) return player.Id + " already has a rolled Brigade waiting; confirm it first (BRG-039, BRG-043)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
            => player.PendingRoll = new PendingRoll("", state.DrawSectionTypes(state.RandomBrigadeSections), CardId);
    }
}
