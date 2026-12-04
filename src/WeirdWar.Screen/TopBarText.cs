using System.Linq;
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

        /// <summary>
        /// The Brigades the projection says will suffer desertion (UPK-012, SCR-010), to be highlighted beside the upkeep
        /// figure. Null when there are none. Too many names for the bar are counted instead.
        /// </summary>
        public static string? Desertion(FactionView view, BrigadeTitles titles)
        {
            var names = view.OwnBrigades.Where(b => view.Upkeep.DesertingBrigades.Contains(b.Id))
                .Select(b => ScreenText.Label(b.Number, titles.TitleOf(b.Sections.Select(s => s.TypeId).ToList())))
                .ToList();
            if (names.Count == 0) return null;
            return "DESERTING: " + (names.Count <= 4 ? string.Join(", ", names) : names.Count + " BRIGADES");
        }

        public static TopBarText For(FactionView view) => new TopBarText(
            TurnText.ForFaction(view.Faction),
            "SP " + view.Reserve,
            UpkeepFor(view.Upkeep.TotalSp),
            "CP " + view.Cp);
    }
}
