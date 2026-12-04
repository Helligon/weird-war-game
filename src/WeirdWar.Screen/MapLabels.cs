using System.Linq;

namespace WeirdWar.Screen
{
    /// <summary>The size of a Brigade's label on the map and how a long one is shortened (SCR-022).</summary>
    public static class MapLabels
    {
        public const int TextSize = ScreenLayout.PanelTextSize;

        /// <summary>The hex width, less the label's drop shadow.</summary>
        public const int MaxWidth = HexLayout.Width - 2;

        /// <summary>The width of a capitalised text in Silkscreen at <see cref="TextSize"/>.</summary>
        public static float WidthOf(string text) => text.Sum(Advance) * TextSize / 1000f;

        /// <summary>The font's advance for a character, in thousandths of the text size. An EditMode test compares them with the font.</summary>
        public static int Advance(char c) =>
            " (),;[]".IndexOf(c) >= 0 ? 500
            : "!'.:I".IndexOf(c) >= 0 ? 375
            : "\"-/1<=>EFLTZ\\^".IndexOf(c) >= 0 ? 625
            : "$&023456789?ABCDGHJKOPQRSU_".IndexOf(c) >= 0 ? 750
            : 875;

        /// <summary>
        /// The label as the map shows it: letters come off the longest word without a number, which is then ended with
        /// a full stop, so the number stays.
        /// </summary>
        public static string Fit(string label, int zoom = 1)
        {
            // A zoomed hex is wider and the text is not, so more of a label fits (SCR-016).
            var max = MaxWidth + HexLayout.Width * (zoom - 1);
            if (WidthOf(label) <= max) return label;
            var words = label.Split(' ');
            var cut = new bool[words.Length];
            string Joined() => string.Join(" ", words.Select((w, i) => cut[i] ? w + "." : w));
            while (WidthOf(Joined()) > max)
            {
                var longest = Enumerable.Range(0, words.Length)
                    .Where(i => words[i].Length > 1 && !words[i].Any(char.IsDigit))
                    .OrderByDescending(i => words[i].Length)
                    .DefaultIfEmpty(-1)
                    .First();
                if (longest < 0) break;
                words[longest] = words[longest].Substring(0, words[longest].Length - 1);
                cut[longest] = true;
            }
            var text = Joined();
            if (WidthOf(text) <= max) return text;
            while (WidthOf(text + ".") > max) text = text.Substring(0, text.Length - 1);
            return text + ".";
        }
    }
}
