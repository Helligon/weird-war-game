using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>What the top bar says, all from the side's own view (SCR-010, FOW-001).</summary>
    public sealed class TopBarText
    {
        private TopBarText(string turn, string sp, string upkeep, string cp)
        {
            Turn = turn;
            Sp = sp;
            Upkeep = upkeep;
            Cp = cp;
        }

        public string Turn { get; }
        /// <summary>The side's reserve.</summary>
        public string Sp { get; }
        public string Upkeep { get; }
        public string Cp { get; }

        public static string UpkeepFor(int totalSp) => totalSp == 0 ? "UPKEEP 0" : "UPKEEP -" + totalSp;

        public static TopBarText For(FactionView view) => new TopBarText(
            TurnText.ForFaction(view.Faction),
            "SP " + view.Reserve,
            UpkeepFor(view.Upkeep.TotalSp),
            "CP " + view.Cp);
    }
}
