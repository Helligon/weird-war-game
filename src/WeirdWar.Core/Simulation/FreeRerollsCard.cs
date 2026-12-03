namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Free re-rolls" Card (BRG-024): no target and no play condition. It gives the player P-BRG-08 free re-rolls, which the next
    /// re-roll commands while forming a Brigade use up before any CP is charged (BRG-003). Interim (Story CD2-272): playing it again adds
    /// more, and any left at confirm are lost. The count is read from the data when the game starts (DLV-014).
    /// </summary>
    internal sealed class FreeRerollsCard : ICardEffect
    {
        public const string CardId = "freeRerolls";

        public string? CanPlay(GameState state, FactionState player, string target) => null;

        public void Apply(GameState state, FactionState player, string target) => player.FreeRerolls += state.FreeRerollsPerCard;
    }
}
