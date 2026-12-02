using System;
using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A Brigade's title (BRG-030). None only for a Brigade with no Sections.</summary>
    public enum BrigadeTitle { None, Strange, Combined, Infantry, Heavy, Artillery, Support }

    /// <summary>
    /// Derives a Brigade's title from its Sections (BRG-030, TAG-004). Nothing is stored or hashed: the title is read from the Sections each time.
    /// Built once from the Section types and P-TAG-01 (DLV-014). Title bonuses (BRG-011, BRG-012, BRG-014) are not built.
    /// </summary>
    public sealed class BrigadeTitles
    {
        private readonly SectionTypeTable _types;

        public BrigadeTitles(SectionTypeTable sectionTypes, ParameterTable parameters)
        {
            _types = sectionTypes ?? throw new ArgumentNullException(nameof(sectionTypes));
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            StrangeThreshold = parameters.GetInt("P-TAG-01");
            if (StrangeThreshold < 1) throw new ParameterFormatException("P-TAG-01 = " + StrangeThreshold + " must be at least 1 (TAG-004).");
        }

        /// <summary>Strange Sections needed for a Strange Brigade (P-TAG-01, TAG-004).</summary>
        public int StrangeThreshold { get; }

        /// <summary>
        /// BRG-030: the most specific title wins: Strange (P-TAG-01 or more Strange Sections), then Combined (3 or more classes, or an
        /// equal split of 2), then the class with more than half the Sections. "Type" is the class. Support counts like any other.
        /// </summary>
        public BrigadeTitle TitleOf(Brigade brigade)
        {
            if (brigade == null) throw new ArgumentNullException(nameof(brigade));
            return TitleOf(brigade.Sections.Select(s => s.TypeId).ToList());
        }

        /// <summary>The title of a set of Sections given by type id (BRG-030). Used for last-seen Sections too (FOW-019).</summary>
        public BrigadeTitle TitleOf(IReadOnlyList<string> sectionTypeIds)
        {
            var total = sectionTypeIds.Count;
            if (total == 0) return BrigadeTitle.None;
            var counts = new int[Enum.GetValues(typeof(SectionClass)).Length];
            var strange = 0;
            foreach (var id in sectionTypeIds)
            {
                var type = _types.Get(id);
                counts[(int)type.Class]++;
                if (type.Strange) strange++;
            }
            if (strange >= StrangeThreshold) return BrigadeTitle.Strange;
            var kinds = 0;
            for (var i = 0; i < counts.Length; i++) if (counts[i] > 0) kinds++;
            if (kinds >= 3) return BrigadeTitle.Combined;
            if (counts[(int)SectionClass.Infantry] * 2 > total) return BrigadeTitle.Infantry;
            if (counts[(int)SectionClass.Heavy] * 2 > total) return BrigadeTitle.Heavy;
            if (counts[(int)SectionClass.Artillery] * 2 > total) return BrigadeTitle.Artillery;
            if (counts[(int)SectionClass.Support] * 2 > total) return BrigadeTitle.Support;
            return BrigadeTitle.Combined; // 2 classes, equal split
        }
    }
}
