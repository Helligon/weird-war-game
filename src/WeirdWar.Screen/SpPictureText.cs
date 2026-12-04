using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>What the panel over the upkeep figure says, all from the side's own view (SCR-025, FOW-001).</summary>
    public static class SpPictureText
    {
        public static IReadOnlyList<string> Lines(FactionView view, BrigadeTitles titles)
        {
            var lines = new List<string> { "NEXT INCOME" };
            lines.AddRange(view.Income.Select(i => "  " + LogText.PlaceOf(i.Type) + " +" + i.Sp));
            lines.Add("UPKEEP");
            lines.AddRange(view.Upkeep.ByBrigade.Select(paid =>
            {
                var b = view.OwnBrigades.Single(x => x.Id == paid.BrigadeId);
                var title = titles.TitleOf(b.Sections.Select(s => s.TypeId).ToList());
                return "  " + ScreenText.Label(b.Number, title) + " " + (paid.Sp == 0 ? "0" : "-" + paid.Sp);
            }));
            var net = view.Income.Sum(i => i.Sp) - view.Upkeep.TotalSp;
            lines.Add("NET CHANGE, ALL SP " + (net > 0 ? "+" : "") + net);
            lines.Add("UPKEEP COMES OUT OF EACH BRIGADE'S");
            lines.Add("OWN SP, NOT THE RESERVE.");
            return lines;
        }
    }
}
