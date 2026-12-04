using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>Text for the screen made from the core's own (SCR-012). It changes no state.</summary>
    public static class ScreenText
    {
        // A rule or decision id such as BOM-007. A parameter id (P-BOM-01) has two digits, so it does not match and stays.
        private const string Id = @"\b[A-Z]{3}-\d{3}\b";

        /// <summary>
        /// A <see cref="CommandResult.Reason"/> as <paramref name="faction"/>'s screen shows it (SCR-012): rule ids and the brackets
        /// they leave empty removed, and its own Brigades named as their labels are (SCR-020). Any other Brigade id, an enemy's or an
        /// unknown one, reads the same, so a refusal still reveals nothing (FOW-021).
        /// </summary>
        public static string Refusal(GameState state, string faction, string reason)
        {
            string Name(string id)
            {
                var b = state.Brigades.FirstOrDefault(x => x.Faction == faction && x.Id.ToString(CultureInfo.InvariantCulture) == id);
                return b == null ? "that Brigade" : Label(b.Number, state.BrigadeTitles!.TitleOf(b));
            }

            var text = Regex.Replace(reason, @" ?\(([^()]*)\)", m =>
            {
                if (!Regex.IsMatch(m.Groups[1].Value, Id)) return m.Value;
                var kept = m.Groups[1].Value.Split(',').Select(p => p.Trim()).Where(p => !Regex.IsMatch(p, "^" + Id + "$")).ToList();
                return kept.Count == 0 ? "" : " (" + string.Join(", ", kept) + ")";
            });
            text = Regex.Replace(text, @"\bBrigades (\d+) and (\d+)", m => Name(m.Groups[1].Value) + " and " + Name(m.Groups[2].Value));
            // "There is no Brigade 5" has no Brigade to name.
            text = Regex.Replace(text, @"\bno (enemy )?Brigade \d+", "no such $1Brigade");
            text = Regex.Replace(text, @"\bBrigade (\d+)", m => Name(m.Groups[1].Value));
            // The side's own HQ is named, not given by its id.
            foreach (var hq in state.Locations.Where(l => l.Owner == faction && l.Type == LocationType.Hq))
                text = Regex.Replace(text, "^" + Regex.Escape(hq.Id) + @"(?![\w-])", "Your HQ");
            return text.StartsWith("that ", System.StringComparison.Ordinal) ? "T" + text.Substring(1) : text;
        }

        /// <summary>An own or identified Brigade's label (SCR-020, SCR-021): "1ST INF".</summary>
        public static string Label(int number, BrigadeTitle title)
        {
            var tens = number % 100;
            var suffix = tens >= 11 && tens <= 13 ? "TH" : number % 10 == 1 ? "ST" : number % 10 == 2 ? "ND" : number % 10 == 3 ? "RD" : "TH";
            var name = title == BrigadeTitle.Infantry ? "INF" : title == BrigadeTitle.Artillery ? "ART" : title == BrigadeTitle.Heavy ? "HVY"
                : title == BrigadeTitle.Combined ? "COMB" : title == BrigadeTitle.Support ? "SUP" : "STR";
            return number.ToString(CultureInfo.InvariantCulture) + suffix + " " + name;
        }
    }
}
