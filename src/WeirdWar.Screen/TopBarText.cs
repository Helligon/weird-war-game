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

        private const int MostNamed = 10;

        public string Turn { get; }
        /// <summary>The side's reserve.</summary>
        public string Sp { get; }
        public string Upkeep { get; }
        public string Cp { get; }

        public static string UpkeepFor(int totalSp) => totalSp == 0 ? "UPKEEP 0" : "UPKEEP -" + totalSp;

        /// <summary>
        /// The Brigades the projection says will suffer desertion (UPK-012, SCR-010), to be highlighted beside the upkeep
        /// figure. Null when there are none. Over four, the titles are dropped so that each is still named; past what the bar
        /// holds, the rest are counted.
        /// </summary>
        public static string? Desertion(FactionView view, BrigadeTitles titles)
        {
            var deserting = view.OwnBrigades.Where(b => view.Upkeep.DesertingBrigades.Contains(b.Id)).ToList();
            if (deserting.Count == 0) return null;
            var names = deserting.Take(MostNamed).Select(b => ScreenText.Label(b.Number,
                deserting.Count <= 4 ? titles.TitleOf(b.Sections.Select(s => s.TypeId).ToList()) : BrigadeTitle.None));
            return "DESERTING: " + string.Join(", ", names)
                + (deserting.Count > MostNamed ? " + " + (deserting.Count - MostNamed) + " MORE" : "");
        }

        public static TopBarText For(FactionView view) => new TopBarText(
            TurnText.ForFaction(view.Faction),
            "SP " + view.Reserve,
            UpkeepFor(view.Upkeep.TotalSp),
            "CP " + view.Cp);
    }
}
