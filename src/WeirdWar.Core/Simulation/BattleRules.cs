using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Battle limits and morale values, read once when the game starts (DLV-014), so a missing or bad value fails at once.
    ///   P-DEP-02: the most Brigades one side may have in a battle (DEP-005).
    ///   P-BIN-01: the SP a voluntary retreat costs (BIN-005).
    ///   P-MOR-01: the base morale of a Brigade, out of 100 (MOR-002).
    ///   P-MOR-07: the percentage points a win adds to base morale and a loss takes off (MOR-015),
    ///             also taken off for a voluntary retreat (P-BIN-02, BIN-005).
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
            DefaultMorale = parameters.GetInt("P-MOR-01");
            if (DefaultMorale < 0 || DefaultMorale > MaxMorale)
                throw new ParameterFormatException("P-MOR-01 = " + DefaultMorale + " must be from 0 to " + MaxMorale + " (MOR-002, MOR-016).");
            MoraleChange = parameters.GetInt("P-MOR-07");
            if (MoraleChange < 0) throw new ParameterFormatException("P-MOR-07 = " + MoraleChange + " must not be negative (MOR-015).");
            _parameters = parameters;
        }

        private readonly ParameterTable _parameters;

        /// <summary>The rout values. Read when a battle starts, not with the campaign, which has no use for them.</summary>
        internal RoutRules Rout() => new RoutRules(_parameters);

        /// <summary>P-VIC-03: the base morale a Brigade loses per escaped routed Section (VIC-009). Read when first needed.</summary>
        internal int EscapedMoraleLoss()
        {
            var points = _parameters.GetInt("P-VIC-03");
            if (points < 0 || points > MaxMorale) throw new ParameterFormatException("P-VIC-03 = " + points + " must be from 0 to 100 (VIC-009).");
            return points;
        }

        /// <summary>Morale is a percentage, capped at 100 (MOR-016).</summary>
        public const int MaxMorale = 100;

        /// <summary>A Brigade's base morale until a battle changes it (P-MOR-01, MOR-002).</summary>
        public int DefaultMorale { get; }

        /// <summary>Percentage points of base morale a win adds and a loss takes off (P-MOR-07, MOR-015).</summary>
        public int MoraleChange { get; }

        /// <summary>Most Brigades per side in one battle (P-DEP-02, DEP-005). A side still names at most one reinforcement (BIN-009, BIN-010).</summary>
        public int MaxBrigadesPerSide { get; }

        /// <summary>SP taken for a voluntary retreat (P-BIN-01, BIN-005). A beaten defender's retreat is free (TRN-017).</summary>
        public int RetreatSpCost { get; }
    }
}
