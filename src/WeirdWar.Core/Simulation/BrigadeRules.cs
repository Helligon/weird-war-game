using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Brigade size limits and the starting SP of a formed Brigade, read from the parameter table once, when the game starts
    /// (DLV-014), so a missing or bad value fails at once and not in the middle of a command.
    ///   P-BRG-01 as "min=3 max=5": the fewest and most Sections a Brigade is formed with (BRG-035), and the most it may
    ///   hold, also through transfers (BRG-021). A Brigade's own maximum is this plus its <see cref="Brigade.SectionBonus"/>.
    ///   P-BRG-03 as "base=1 step=1": the CP a re-roll costs while forming a Brigade during play (BRG-003), base plus step for each re-roll already made.
    ///   P-BRG-07: the SP a newly formed Brigade starts with (BRG-025), a placeholder until the value is decided.
    ///   P-BRG-06: how much a Card adds to one Brigade's maximum (BRG-022). The officer bonus is not built yet.
    /// </summary>
    public sealed class BrigadeRules
    {
        private readonly int _rerollBase, _rerollStep;

        public BrigadeRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var sections = ReadSections(parameters);
            MinFormedSections = sections.Min;
            MaxSections = sections.Max;
            var reroll = parameters.GetKeyedInts("P-BRG-03", "base", "step");
            if (reroll["base"] < 0) throw new ParameterFormatException("P-BRG-03: base = " + reroll["base"] + " must not be negative (BRG-003).");
            if (reroll["step"] < 0) throw new ParameterFormatException("P-BRG-03: step = " + reroll["step"] + " must not be negative (BRG-003).");
            _rerollBase = reroll["base"]; _rerollStep = reroll["step"];
            NewBrigadeSp = parameters.GetInt("P-BRG-07");
            if (NewBrigadeSp < 0) throw new ParameterFormatException("P-BRG-07 = " + NewBrigadeSp + " must not be negative (BRG-025).");
            BonusSectionCap = parameters.GetInt("P-BRG-06");
            if (BonusSectionCap < 1) throw new ParameterFormatException("P-BRG-06 = " + BonusSectionCap + " must be at least 1 (BRG-022).");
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

        /// <summary>Sections the Extra Section Card adds to one Brigade's maximum each time it is played (P-BRG-06, BRG-022).</summary>
        public int BonusSectionCap { get; }

        /// <summary>CP the next re-roll costs when <paramref name="made"/> re-rolls were already made while forming this Brigade (P-BRG-03, BRG-003). There is no limit on the count.</summary>
        public int RerollCp(int made) => _rerollBase + _rerollStep * made;

        /// <summary>SP a newly formed Brigade starts with (P-BRG-07, BRG-025). It is not taken from the reserve.</summary>
        public int NewBrigadeSp { get; }
    }
}
