using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Which side the players take before a fought battle opens (BIN-029, SCR-007): a neutral screen both look at.
    /// </summary>
    public sealed class SideChoicePanel
    {
        private SideChoicePanel(string subtitle, IReadOnlyList<string> sides) { Subtitle = subtitle; Sides = sides; }

        public string Subtitle { get; }

        /// <summary>The two buttons' words: the attacker, then the defender.</summary>
        public IReadOnlyList<string> Sides { get; }

        internal static SideChoicePanel For(BattleResultQuery battle)
        {
            var attacker = battle.Brigades.First(b => b.Attacking).Faction.ToUpperInvariant();
            var defender = battle.Brigades.First(b => !b.Attacking).Faction.ToUpperInvariant();
            return new SideChoicePanel(attacker + " ATTACKED " + defender,
                new[] { "PLAY " + attacker + " (ATTACKER)", "PLAY " + defender + " (DEFENDER)" });
        }
    }
}
