using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>Which side of the setup won, or neither (VIC-001, VIC-007).</summary>
    public enum BattleWinner { First, Second, Draw }

    /// <summary>How a battle ended. Applying it to the campaign is not done here.</summary>
    public sealed class BattleReport
    {
        internal BattleReport(BattleWinner winner, IEnumerable<BrigadeReport> brigades)
        {
            Winner = winner;
            Brigades = brigades.ToList().AsReadOnly();
        }

        public BattleWinner Winner { get; }

        /// <summary>Every Brigade: the first side's, then the second's, each in setup order.</summary>
        public IReadOnlyList<BrigadeReport> Brigades { get; }
    }

    public sealed class BrigadeReport
    {
        internal BrigadeReport(int side, int brigade, BattleBrigade from, int moralePerEscape)
        {
            Side = side;
            Brigade = brigade;
            Survivors = from.Sections.Where(s => !s.IsDestroyed).ToList().AsReadOnly();
            OfficerSurvived = !from.Officer.IsDead;
            BaseMoraleLost = checked(from.Sections.Count(s => s.HasEscaped) * moralePerEscape);
        }

        /// <summary>The side's place in <see cref="BattleState.Sides"/>.</summary>
        public int Side { get; }

        /// <summary>The Brigade's place in its side.</summary>
        public int Brigade { get; }

        /// <summary>Sections not destroyed, escaped ones included (VIC-003).</summary>
        public IReadOnlyList<BattleSection> Survivors { get; }

        public bool OfficerSurvived { get; }

        /// <summary>Base morale lost to Sections that routed and escaped (VIC-009, P-VIC-03).</summary>
        public int BaseMoraleLost { get; }
    }
}
