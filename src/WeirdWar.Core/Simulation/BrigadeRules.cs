using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Brigade size limits and the starting SP of a formed Brigade, read from the parameter table once, when the game starts
    /// (DLV-014), so a missing or bad value fails at once and not in the middle of a command.
    ///   P-BRG-01: the most Sections a Brigade may hold, also through transfers (BRG-021). The Card or officer bonus
    ///   (P-BRG-06) is not built yet, so the maximum is exactly this.
    ///   P-BRG-07: the SP a newly formed Brigade starts with (BRG-025), a placeholder until the value is decided.
    /// </summary>
    public sealed class BrigadeRules
    {
        /// <summary>Fewest Sections a Brigade is formed with (BRG-035: 3 to 5). Fixed by the rule, not a data value; only forming checks it (BRG-020).</summary>
        public const int MinFormedSections = 3;

        public BrigadeRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            MaxSections = ReadMaxSections(parameters);
            NewBrigadeSp = parameters.GetInt("P-BRG-07");
            if (NewBrigadeSp < 0) throw new ParameterFormatException("P-BRG-07 = " + NewBrigadeSp + " must not be negative (BRG-025).");
        }

        /// <summary>Reads and checks P-BRG-01 alone, for a caller that has no other Brigade parameters (the map importer, BRG-021).</summary>
        internal static int ReadMaxSections(ParameterTable parameters)
        {
            var max = parameters.GetInt("P-BRG-01");
            if (max < 1) throw new ParameterFormatException("P-BRG-01 = " + max + " must be at least 1 (BRG-021).");
            return max;
        }

        /// <summary>Most Sections in one Brigade (P-BRG-01, BRG-021).</summary>
        public int MaxSections { get; }

        /// <summary>SP a newly formed Brigade starts with (P-BRG-07, BRG-025). It is not taken from the reserve.</summary>
        public int NewBrigadeSp { get; }
    }
}
