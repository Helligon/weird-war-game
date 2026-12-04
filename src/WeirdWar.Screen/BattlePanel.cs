using System.Collections.Generic;

namespace WeirdWar.Screen
{
    /// <summary>
    /// What the side panel shows during a battle (SCR-007). There is no auto-resolve offer: there is no resolver. Every
    /// choice is the core's (SCR-001).
    /// </summary>
    public sealed class BattlePanel
    {
        public BattlePanel(IReadOnlyList<string> lines, string? fight, string? retreat, IReadOnlyList<string> reinforcements, bool restart)
        {
            Lines = lines;
            FightText = fight;
            RetreatText = retreat;
            Reinforcements = reinforcements;
            Restart = restart;
        }

        public IReadOnlyList<string> Lines { get; }
        /// <summary>The Fight button's words, when the defender chooses (BIN-005).</summary>
        public string? FightText { get; }
        /// <summary>The Retreat button's words, when the core offers a retreat.</summary>
        public string? RetreatText { get; }
        /// <summary>The Brigades that may join, then "NO REINFORCEMENT"; empty outside a reinforcement choice.</summary>
        public IReadOnlyList<string> Reinforcements { get; }
        /// <summary>The battle cannot be settled on screen, so only a restart is offered.</summary>
        public bool Restart { get; }
    }
}
