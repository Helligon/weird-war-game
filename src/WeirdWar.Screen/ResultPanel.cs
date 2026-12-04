using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>One Section's row in the result form: its health now and the loss typed so far.</summary>
    public sealed class ResultSection
    {
        public ResultSection(int index, string name, int health, int loss) { Index = index; Name = name; Health = health; Loss = loss; }
        /// <summary>The Section's place in its Brigade, from 0.</summary>
        public int Index { get; }
        public string Name { get; }
        public int Health { get; }
        public int Loss { get; }
    }

    /// <summary>One Brigade's column in the result form.</summary>
    public sealed class ResultColumn
    {
        public ResultColumn(int slot, int brigadeId, string heading, string name, IReadOnlyList<ResultSection> sections)
        { Slot = slot; BrigadeId = brigadeId; Heading = heading; Name = name; Sections = sections; }
        /// <summary>Which of the four places across the form: attacker, its reinforcement, defender, its reinforcement.</summary>
        public int Slot { get; }
        public int BrigadeId { get; }
        public string Heading { get; }
        public string Name { get; }
        public IReadOnlyList<ResultSection> Sections { get; }
    }

    /// <summary>
    /// The battle result form's words (SCR-007): a neutral screen listing every Section of every Brigade in the battle.
    /// It holds no values: health and what is in the battle come from the core (SCR-001, DLV-014).
    /// </summary>
    public sealed class ResultPanel
    {
        private ResultPanel(string subtitle, IReadOnlyList<ResultColumn> columns, IReadOnlyList<string> outcomes, int? outcome)
        { Subtitle = subtitle; Columns = columns; Outcomes = outcomes; Outcome = outcome; }

        public string Subtitle { get; }
        public IReadOnlyList<ResultColumn> Columns { get; }
        /// <summary>The outcome buttons' words, in <see cref="BattleOutcome"/> order.</summary>
        public IReadOnlyList<string> Outcomes { get; }
        public int? Outcome { get; }
        /// <summary>An outcome is picked, so the result can be confirmed.</summary>
        public bool Ready => Outcome != null;

        internal static ResultPanel For(BattleResultQuery result, BattleOutcome? outcome,
            IReadOnlyDictionary<(int Brigade, int Section), int> losses)
        {
            var attacker = result.Brigades.First(b => b.Attacking).Faction.ToUpperInvariant();
            var defender = result.Brigades.First(b => !b.Attacking).Faction.ToUpperInvariant();
            var columns = result.Brigades.Select(b => new ResultColumn(
                (b.Attacking ? 0 : 2) + (b.Reinforcing ? 1 : 0),
                b.BrigadeId,
                b.Faction.ToUpperInvariant() + (b.Reinforcing ? " JOINED" : b.Attacking ? " ATTACKER" : " DEFENDER"),
                b.Label,
                b.Sections.Select((s, i) => new ResultSection(i, FormPanel.Name(s.TypeId), s.Health,
                    losses.TryGetValue((b.BrigadeId, i), out var loss) ? loss : 0)).ToList())).ToList();
            return new ResultPanel(attacker + " ATTACKED " + defender, columns,
                new[] { attacker + " WINS", defender + " WINS", "DRAW" }, (int?)outcome);
        }
    }
}
