using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Battle limits, read once when the game starts (DLV-014), so a missing or bad value fails at once.
    ///   P-DEP-02: the most Brigades one side may have in a battle (DEP-005).
    ///   P-BIN-01: the SP a voluntary retreat costs (BIN-005).
    /// </summary>
    public sealed class BattleRules
    {
        public BattleRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            MaxBrigadesPerSide = parameters.GetInt("P-DEP-02");
            if (MaxBrigadesPerSide < 1) throw new ParameterFormatException("P-DEP-02 = " + MaxBrigadesPerSide + " must be at least 1 (DEP-005).");
            RetreatSpCost = parameters.GetInt("P-BIN-01");
            if (RetreatSpCost < 0) throw new ParameterFormatException("P-BIN-01 = " + RetreatSpCost + " must not be negative (BIN-005).");
        }

        /// <summary>Most Brigades per side in one battle (P-DEP-02, DEP-005). A side still names at most one reinforcement (BIN-009, BIN-010).</summary>
        public int MaxBrigadesPerSide { get; }

        /// <summary>SP taken for a voluntary retreat (P-BIN-01, BIN-005). A beaten defender's retreat is free (TRN-017).</summary>
        public int RetreatSpCost { get; }
    }
}
