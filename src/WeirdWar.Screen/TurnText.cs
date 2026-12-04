using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    public static class TurnText
    {
        /// <summary>Whose turn it is, as the top bar words it (SCR-001, SCR-010).</summary>
        public static string For(GameState state) => ForFaction(state.ActiveFaction!);

        public static string ForFaction(string faction) => faction.ToUpperInvariant() + "'S TURN";
    }
}
