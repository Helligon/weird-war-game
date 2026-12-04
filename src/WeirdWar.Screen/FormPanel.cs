using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>One rolled Section as the form shows it (SCR-006).</summary>
    public sealed class RolledRow
    {
        public RolledRow(string name, int spCost, bool held)
        {
            Name = name;
            SpCost = spCost;
            Held = held;
        }

        public string Name { get; }
        public int SpCost { get; }
        public bool Held { get; }
    }

    /// <summary>
    /// The form for a new Brigade at an HQ or FOB (SCR-006): before the roll the Section counts, after it the rolled
    /// Sections. Every figure is the core's (SCR-001).
    /// </summary>
    public sealed class FormPanel
    {
        private FormPanel(string title, IReadOnlyList<int> counts, int count, IReadOnlyList<RolledRow> rows,
            string costText, string rerollText, string officerText)
        {
            Title = title;
            Counts = counts;
            Count = count;
            Rows = rows;
            CostText = costText;
            RerollText = rerollText;
            OfficerText = officerText;
        }

        public string Title { get; }
        /// <summary>The Section counts to pick from; empty once rolled.</summary>
        public IReadOnlyList<int> Counts { get; }
        /// <summary>The count a roll will ask for.</summary>
        public int Count { get; }
        /// <summary>The rolled Sections; empty before the roll.</summary>
        public IReadOnlyList<RolledRow> Rows { get; }
        public bool Rolled => Rows.Count > 0;
        public string CostText { get; }
        public string RerollText { get; }
        public string OfficerText { get; }

        public static FormPanel Before(string place, IReadOnlyList<int> counts, int count) =>
            new FormPanel("FORM AT " + place, counts, count, new RolledRow[0], "", "", "");

        public static FormPanel After(string place, RolledBrigade roll, ICollection<int> held, string officer) => new FormPanel(
            "ROLLED AT " + place, new int[0], roll.Sections.Count,
            roll.Sections.Select((s, i) => new RolledRow(Name(s.TypeId), s.SpCost, held.Contains(i))).ToList(),
            "COST " + roll.SpCost + " SP",
            roll.FreeRerolls > 0 ? "RE-ROLL: FREE (" + roll.FreeRerolls + " LEFT)" : "RE-ROLL: " + roll.RerollCp + " CP",
            "OFFICER: " + Name(officer));

        private static string Name(string id) => id.Replace('-', ' ').ToUpperInvariant();
    }
}
