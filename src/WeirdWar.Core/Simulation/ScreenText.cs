using System;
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
        /// they leave empty removed, sides, locations, Cards and officers named rather than given by id, and its own Brigades named as
        /// their labels are (SCR-020). Any other Brigade id, an enemy's or an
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
            // Locations are named, not given by id. Anyone else's reads the same, so a refusal reveals nothing (FOW-021).
            text = Regex.Replace(text, @"\bno location " + LocationId, "no such location");
            text = Regex.Replace(text, "\"?" + LocationId + "\"?", m =>
            {
                var at = state.Locations.FirstOrDefault(l => l.Id == m.Groups[1].Value);
                return at == null || at.Owner != faction ? "that location" : "your " + Place(at.Type);
            });
            text = Regex.Replace(text, @"\bno (\w+) Card\b", m => state.Cards != null && state.Cards.TryGet(m.Groups[1].Value, out var card)
                ? "no " + card.Name + " Card" : m.Value);
            text = Regex.Replace(text, @"\bno Card \w+", "no such Card");
            // What is left in quotes after a Section type or officer is its id: "iron-anna".
            text = Regex.Replace(text, "\"([A-Za-z][\\w-]*)\"", m => m.Groups[1].Value.Replace('-', ' ').ToUpperInvariant());
            // Sides are named as the screen names them: "EAST".
            foreach (var side in state.Factions)
                text = Regex.Replace(text, @"(?<![\w-])" + Regex.Escape(side.Id) + @"(?![\w-])", side.Id.ToUpperInvariant());
            return text.StartsWith("that ", StringComparison.Ordinal) || text.StartsWith("your ", StringComparison.Ordinal)
                ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }

        // A location id of the map or of a Card (CardPlacement): "hq-east", "fob-3-4".
        private const string LocationId = @"(?<![\w-])((?:hq|fob|depot|supply|command|major)(?:-[a-z0-9]+)+)(?![\w-])";

        private static string Place(LocationType type) => type == LocationType.Hq ? "HQ" : type == LocationType.Fob ? "FOB" : "ST";

        /// <summary>An own or identified Brigade's label (SCR-020, SCR-021): "1ST INF".</summary>
        public static string Label(int number, BrigadeTitle title)
        {
            var tens = number % 100;
            var suffix = tens >= 11 && tens <= 13 ? "TH" : number % 10 == 1 ? "ST" : number % 10 == 2 ? "ND" : number % 10 == 3 ? "RD" : "TH";
            var name = title == BrigadeTitle.Infantry ? "INF" : title == BrigadeTitle.Artillery ? "ART" : title == BrigadeTitle.Heavy ? "HVY"
                : title == BrigadeTitle.Combined ? "COMB" : title == BrigadeTitle.Support ? "SUP" : title == BrigadeTitle.Strange ? "STR" : "";
            // A Brigade with no Sections has no title (BRG-030).
            return number.ToString(CultureInfo.InvariantCulture) + suffix + (name.Length == 0 ? "" : " " + name);
        }
    }
}
