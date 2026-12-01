namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Gain SP" Card (RES-007): no target and no play condition. It puts P-RES-07 SP into the player's reserve, not into a Brigade.
    /// The amount is read from the data when the game starts (DLV-014). RES-008: the effect never gives CP.
    /// </summary>
    internal sealed class GainSpCard : ICardEffect
    {
        public const string CardId = "gainSp";

        public string? CanPlay(GameState state, FactionState player, string target) => null;

        public void Apply(GameState state, FactionState player, string target) => player.Reserve += state.GainSpAmount;
    }
}
