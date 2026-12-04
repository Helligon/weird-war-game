using System.Text;
using System.Text.RegularExpressions;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>Every refusal the core can word, as the screen shows it (SCR-012, DEC-154).</summary>
public class ScreenTextTests
{
    private static string CoreSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "WeirdWar.Core", "Commands"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "WeirdWar.Core");
    }

    // What a variable in a reason holds, by its name.
    private static string Sample(string code, string location) =>
        Regex.IsMatch(code, @"LocationId|locationId|\bl\.Id\b|\bId\(") ? location
        : Regex.IsMatch(code, @"BrigadeId|\b(b|brigade|mover|defender|onFrom|onEnd)\.Id\b|^\s*id\b") ? "1"
        : Regex.IsMatch(code, "CardId|cardId") ? "gainSp"
        : Regex.IsMatch(code, "[Oo]fficer|leader") ? "iron-anna"
        : Regex.IsMatch(code, "Issuer|[Ff]action") ? "east"
        : "7";

    // Each source line that returns a message, with its variables filled in.
    private static IEnumerable<string> Reasons(string location)
    {
        var files = new[] { "Commands", "Simulation" }
            .SelectMany(d => Directory.GetFiles(Path.Combine(CoreSource(), d), "*.cs"))
            .Where(f => !f.EndsWith("ScreenText.cs", StringComparison.Ordinal));
        foreach (var line in files.SelectMany(File.ReadAllLines))
        {
            // The message starts with a literal, or with a variable joined to one.
            var start = Regex.Match(line, "(\\breturn\\b|=>|\\?|:|\\(null,)\\s*(?=\\(?\\$?\"|[A-Za-z_][\\w.!]*(\\([^()\"]*\\))?\\s*\\+\\s*\")");
            if (!start.Success || line.Contains("Exception") || line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
            var text = new StringBuilder();
            var end = start.Index + start.Length;
            var worded = false;
            foreach (Match literal in Regex.Matches(line.Substring(end), "\"((?:\\\\.|[^\"\\\\])*)\""))
            {
                var gap = line.Substring(end, start.Index + start.Length + literal.Index - end);
                if (gap.Any(char.IsLetter)) text.Append(Sample(gap, location));
                text.Append(Regex.Unescape(literal.Groups[1].Value));
                worded |= literal.Groups[1].Value.Any(char.IsLetter);
                end = start.Index + start.Length + literal.Index + literal.Length;
            }
            // A reason is a sentence; a bare word is a key or a name, and "=" marks the hash's own text.
            if (worded && text.ToString().Contains(' ') && !text.ToString().Contains('=')) yield return text.ToString();
        }
    }

    [Theory]
    [InlineData("hq-east")]
    [InlineData("hq-west")]
    [InlineData("supply-west")]
    [InlineData("fob-3-4")]
    [InlineData("depot-6-4")]
    public void SCR_012_no_core_refusal_keeps_a_rule_id_or_an_internal_id(string location)
    {
        var game = DemoGame.Start();
        var reasons = Reasons(location).ToList();
        Assert.True(reasons.Count > 120, "Only " + reasons.Count + " reasons were found");

        Assert.All(reasons, reason =>
        {
            var shown = ScreenText.Refusal(game, "east", reason);
            Assert.DoesNotMatch(@"\b[A-Z]{3}-\d{3}\b", shown);
            Assert.DoesNotMatch(@"\b(hq|fob|depot|supply|command|major)-\w", shown);
            Assert.DoesNotMatch(@"\bBrigades? \d|iron-anna|gainSp", shown);
            Assert.DoesNotMatch(@"(?<![\w-])(east|west)(?![\w-])", shown);
        });
    }

    [Theory]
    [InlineData("hq-east is still reloading (BOM-012, P-BOM-04)", "Your HQ is still reloading (P-BOM-04)")]
    [InlineData("There is no location hq-west, or it is not owned by east", "There is no such location, or it is not owned by EAST")]
    [InlineData("\"hq-west\" is not an HQ or FOB of east (BRG-008)", "That location is not an HQ or FOB of EAST")]
    [InlineData("There is no free hex at supply-east or next to it (BRG-026)", "There is no free hex at that location or next to it")]
    [InlineData("east has no gainSp Card in hand", "EAST has no Gain SP Card in hand")]
    [InlineData("The officer \"iron-anna\" is not available to east (BRG-007)", "The officer IRON ANNA is not available to EAST")]
    public void SCR_012_locations_cards_and_officers_are_named_not_given_by_id(string reason, string expected)
        => Assert.Equal(expected, ScreenText.Refusal(DemoGame.Start(), "east", reason));

    [Fact]
    public void SCR_020_BRG_030_a_Brigade_with_no_Sections_is_not_labelled_Strange()
    {
        Assert.Equal("1ST", ScreenText.Label(1, BrigadeTitle.None));
        Assert.Equal("1ST STR", ScreenText.Label(1, BrigadeTitle.Strange));
    }
}
