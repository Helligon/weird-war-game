using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Screen
{
    /// <summary>Breaks text at spaces to fit a width in Silkscreen, so that nothing runs off its place (SCR-012).</summary>
    public static class TextWrap
    {
        public static float WidthOf(string text, int textSize) =>
            text.Sum(c => MapLabels.Advance(char.ToUpperInvariant(c))) * textSize / 1000f;

        public static IReadOnlyList<string> Lines(string text, int maxWidth, int textSize)
        {
            var lines = new List<string>();
            var line = "";
            foreach (var word in text.Split(' '))
            {
                var longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && WidthOf(longer, textSize) > maxWidth)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = longer;
            }
            lines.Add(line);
            return lines;
        }
    }
}
