using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The values of routing in a battle (DLV-014, MOR-011).
    ///   P-MOR-02: the rout threshold (MOR-007).
    ///   P-MOR-03: the slope of the rout chance (MOR-008).
    ///   P-MOR-08: how near cover must be, in metres, for a routing Section to detour to it (MOR-012).
    ///   P-VIC-01: the most health an escaped routed Section keeps, as a fraction of full (VIC-003).
    ///   P-VIC-03: the base morale a Brigade loses per escaped routed Section (VIC-009).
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
            CoverDetour = parameters.GetInt("P-MOR-08");
            if (CoverDetour < 0 || CoverDetour > MaxDetour)
                throw new ParameterFormatException("P-MOR-08 = " + CoverDetour + " must be from 0 to " + MaxDetour + " (MOR-012).");
            EscapedHealth = parameters.GetDecimal("P-VIC-01");
            if (EscapedHealth < 0 || EscapedHealth > 1)
                throw new ParameterFormatException("P-VIC-01 must be a fraction from 0 to 1 (TEC-018).");
            EscapedMoraleLoss = parameters.GetInt("P-VIC-03");
            if (EscapedMoraleLoss < 0 || EscapedMoraleLoss > BattleRules.MaxMorale)
                throw new ParameterFormatException("P-VIC-03 = " + EscapedMoraleLoss + " must be from 0 to 100 (VIC-009).");
        }

        // A range limit, not a tunable: the battle map's own coordinate limit.
        private const int MaxDetour = 16384;

        public int Threshold { get; }
        public int Slope { get; }
        public int CoverDetour { get; }
        public decimal EscapedHealth { get; }
        public int EscapedMoraleLoss { get; }

        /// <summary>The most health an escaped Section keeps: P-VIC-01 of full, rounded up to a whole number, at least 1
        /// (VIC-003, DEC-175). Both kinds of battle use this.</summary>
        public static int Cap(int full, decimal share) => Math.Max(1, (int)Math.Ceiling(full * share));

        public int EscapedCap(int full) => Cap(full, EscapedHealth);

        /// <summary>The percent chance to rout at a morale (MOR-007, MOR-008).</summary>
        public int Chance(int morale) => morale >= Threshold ? 0 : Math.Max(0, 100 - Slope * morale);
    }
}
