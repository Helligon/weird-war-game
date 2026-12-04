using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>One Section's row in the auto-resolve summary.</summary>
    public sealed class SummarySection
    {
        public SummarySection(string name, string loss, string fate) { Name = name; Loss = loss; Fate = fate; }
        public string Name { get; }
        /// <summary>The health it lost: "-6", or "0".</summary>
        public string Loss { get; }
        /// <summary>"DESTROYED", "ROUTED", or empty.</summary>
        public string Fate { get; }
    }

    /// <summary>One Brigade's column in the auto-resolve summary.</summary>
    public sealed class SummaryColumn
    {
        public SummaryColumn(int slot, int brigadeId, string heading, string name, IReadOnlyList<SummarySection> sections)
        { Slot = slot; BrigadeId = brigadeId; Heading = heading; Name = name; Sections = sections; }
        /// <summary>Which of the four places across the screen, as in <see cref="ResultColumn.Slot"/>.</summary>
        public int Slot { get; }
        public int BrigadeId { get; }
        public string Heading { get; }
        public string Name { get; }
        public IReadOnlyList<SummarySection> Sections { get; }
    }

    /// <summary>
    /// The words of the after-battle summary of an auto-resolve (SCR-007, BIN-023): both sides in full, for both players
    /// to read. Every figure is the core's (SCR-001).
    /// </summary>
    public sealed class SummaryPanel
    {
        private SummaryPanel(string subtitle, string outcome, IReadOnlyList<SummaryColumn> columns)
        { Subtitle = subtitle; Outcome = outcome; Columns = columns; }

        public string Subtitle { get; }
        public string Outcome { get; }
        public IReadOnlyList<SummaryColumn> Columns { get; }

        internal static SummaryPanel For(AutoResolveSummary summary)
        {
            var attacker = summary.Brigades.First(b => b.Attacking).Faction.ToUpperInvariant();
            var defender = summary.Brigades.First(b => !b.Attacking).Faction.ToUpperInvariant();
            var outcome = summary.Outcome == BattleOutcome.AttackerWins ? "ATTACKER WINS: " + attacker
                : summary.Outcome == BattleOutcome.DefenderWins ? "DEFENDER WINS: " + defender
                : "DRAW";
            var columns = summary.Brigades.Select(b => new SummaryColumn(
                (b.Attacking ? 0 : 2) + (b.Reinforcing ? 1 : 0),
                b.BrigadeId,
                b.Faction.ToUpperInvariant() + (b.Reinforcing ? " JOINED" : b.Attacking ? " ATTACKER" : " DEFENDER"),
                b.Label,
                b.Sections.Select(s => new SummarySection(FormPanel.Name(s.TypeId),
                    s.HealthLost == 0 ? "0" : "-" + s.HealthLost,
                    s.Destroyed ? "DESTROYED" : s.Routed ? "ROUTED" : "")).ToList())).ToList();
            return new SummaryPanel(attacker + " ATTACKED " + defender, outcome, columns);
        }
    }
}
