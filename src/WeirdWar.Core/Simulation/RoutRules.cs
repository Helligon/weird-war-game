using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The values of routing in a battle (DLV-014, MOR-011).
    ///   P-MOR-02: the rout threshold (MOR-007).
    ///   P-MOR-03: the slope of the rout chance (MOR-008).
    ///   P-VIC-01: the most health an escaped routed Section keeps, as a fraction of full (VIC-003).
    /// </summary>
    internal sealed class RoutRules
    {
        public RoutRules(ParameterTable parameters)
        {
            Threshold = parameters.GetInt("P-MOR-02");
            if (Threshold < 0 || Threshold > BattleRules.MaxMorale)
                throw new ParameterFormatException("P-MOR-02 = " + Threshold + " must be from 0 to 100 (MOR-007).");
            Slope = parameters.GetInt("P-MOR-03");
            if (Slope < 0 || Slope > 100) throw new ParameterFormatException("P-MOR-03 = " + Slope + " must be from 0 to 100 (MOR-008).");
            EscapedHealth = parameters.GetDecimal("P-VIC-01");
            if (EscapedHealth < 0 || EscapedHealth > 1)
                throw new ParameterFormatException("P-VIC-01 must be a fraction from 0 to 1 (TEC-018).");
        }

        public int Threshold { get; }
        public int Slope { get; }
        public decimal EscapedHealth { get; }

        /// <summary>The percent chance to rout at a morale (MOR-007, MOR-008).</summary>
        public int Chance(int morale) => morale >= Threshold ? 0 : Math.Max(0, 100 - Slope * morale);
    }
}
