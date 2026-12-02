using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Brigade size limits and the starting SP of a formed Brigade, read from the parameter table once, when the game starts
    /// (DLV-014), so a missing or bad value fails at once and not in the middle of a command.
    ///   P-BRG-01 as "min=3 max=5": the fewest and most Sections a Brigade is formed with (BRG-035), and the most it may
    ///   hold, also through transfers (BRG-021). The Card or officer bonus (P-BRG-06) is not built yet, so the maximum is exactly this.
    ///   P-BRG-07: the SP a newly formed Brigade starts with (BRG-025), a placeholder until the value is decided.
    /// </summary>
    public sealed class BrigadeRules
    {
        public BrigadeRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var sections = ReadSections(parameters);
            MinFormedSections = sections.Min;
            MaxSections = sections.Max;
            NewBrigadeSp = parameters.GetInt("P-BRG-07");
            if (NewBrigadeSp < 0) throw new ParameterFormatException("P-BRG-07 = " + NewBrigadeSp + " must not be negative (BRG-025).");
        }

        /// <summary>Reads and checks P-BRG-01 alone, for a caller that has no other Brigade parameters (the map importer, BRG-021).</summary>
        internal static (int Min, int Max) ReadSections(ParameterTable parameters)
        {
            var v = parameters.GetKeyedInts("P-BRG-01", "min", "max");
            if (v["min"] < 1) throw new ParameterFormatException("P-BRG-01: min = " + v["min"] + " must be at least 1 (BRG-035).");
            if (v["max"] < v["min"]) throw new ParameterFormatException("P-BRG-01: max = " + v["max"] + " must be at least min = " + v["min"] + " (BRG-021, BRG-035).");
            return (v["min"], v["max"]);
        }

        /// <summary>Fewest Sections a Brigade is formed with (P-BRG-01 min, BRG-035). Only forming checks it (BRG-020).</summary>
        public int MinFormedSections { get; }

        /// <summary>Most Sections in one Brigade (P-BRG-01 max, BRG-021).</summary>
        public int MaxSections { get; }

        /// <summary>SP a newly formed Brigade starts with (P-BRG-07, BRG-025). It is not taken from the reserve.</summary>
        public int NewBrigadeSp { get; }
    }
}
