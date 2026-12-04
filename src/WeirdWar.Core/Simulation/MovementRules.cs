using System;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Movement values read from the parameter table once, when the game starts (DLV-014), so a missing or bad value
    /// fails at once and not in the middle of a command.
    ///   P-SUP-10: the most hexes a Brigade with a Slow Section may move in one turn, in total (TAG-010, SUP-024, SUP-025).
    ///   P-TRN-02: the SP an attack costs on top of the hexes walked, at least 1 (TRN-036).
    ///   P-DEM-04: the most hexes any Brigade may move in one turn. Demo only: absent or "off" is no limit (DEM-008).
    /// </summary>
    public sealed class MovementRules
    {
        public MovementRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            SlowCap = parameters.GetInt("P-SUP-10");
            if (SlowCap < 1) throw new ParameterFormatException("P-SUP-10 = " + SlowCap + " must be at least 1 (SUP-024).");
            AttackCost = parameters.GetInt("P-TRN-02");
            if (AttackCost < 1) throw new ParameterFormatException("P-TRN-02 = " + AttackCost + " must be at least 1 (TRN-036).");
            if (parameters.Ids.Contains("P-DEM-04") && parameters.Get("P-DEM-04") != "off")
            {
                TurnCap = parameters.GetInt("P-DEM-04");
                if (TurnCap < 1) throw new ParameterFormatException("P-DEM-04 = " + TurnCap + " must be at least 1 or off (DEM-008).");
            }
        }

        /// <summary>SP an attack costs on top of the walk (P-TRN-02, TRN-036).</summary>
        public int AttackCost { get; }

        /// <summary>Hexes per turn for a Brigade with a Slow Section (P-SUP-10).</summary>
        public int SlowCap { get; }

        /// <summary>Hexes per turn for every Brigade (P-DEM-04, DEM-008), or null for no limit.</summary>
        public int? TurnCap { get; }
    }
}
