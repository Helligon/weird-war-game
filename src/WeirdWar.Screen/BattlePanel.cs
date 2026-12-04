using System.Collections.Generic;

namespace WeirdWar.Screen
{
    /// <summary>What the side panel shows during a battle (SCR-007). Every choice is the core's (SCR-001).</summary>
    public sealed class BattlePanel
    {
        public BattlePanel(IReadOnlyList<string> lines, string? fight, string? retreat, IReadOnlyList<string> reinforcements,
            string? offer = null, string? accept = null, string? insist = null, string? resolve = null)
        {
            Lines = lines;
            FightText = fight;
            RetreatText = retreat;
            Reinforcements = reinforcements;
            OfferText = offer;
            AcceptText = accept;
            InsistText = insist;
            ResolveText = resolve;
        }

        public IReadOnlyList<string> Lines { get; }
        /// <summary>The Fight button's words, when the defender chooses (BIN-005).</summary>
        public string? FightText { get; }
        /// <summary>The Retreat button's words, when the core offers a retreat.</summary>
        public string? RetreatText { get; }
        /// <summary>The Brigades that may join, then "NO REINFORCEMENT"; empty outside a reinforcement choice.</summary>
        public IReadOnlyList<string> Reinforcements { get; }
        /// <summary>The Offer auto-resolve button's words, when the defender chooses (BIN-005).</summary>
        public string? OfferText { get; }
        /// <summary>The attacker's two answers to an offer (BIN-004), otherwise null.</summary>
        public string? AcceptText { get; }
        public string? InsistText { get; }
        /// <summary>The Resolve button's words, when an agreed battle is still to be settled, otherwise null.</summary>
        public string? ResolveText { get; }
    }
}
