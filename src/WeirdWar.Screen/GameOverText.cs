namespace WeirdWar.Screen
{
    public static class GameOverText
    {
        /// <summary>Who won, or that it is a draw (DEC-136), from what the core's view reports. Null while the game goes on (SCR-009).</summary>
        public static string? For(string? winner, bool isDraw) =>
            winner != null ? winner.ToUpperInvariant() + " WINS" : isDraw ? "IT IS A DRAW" : null;
    }
}
