using System.Collections.Generic;

namespace WeirdWar.Screen
{
    /// <summary>A Section type the form lists, and whether it can be added now (BRG-032).</summary>
    public sealed class GunSection
    {
        public GunSection(string typeId, string name, int spCost, bool open)
        {
            TypeId = typeId;
            Name = name;
            SpCost = spCost;
            Open = open;
        }

        public string TypeId { get; }
        public string Name { get; }
        public int SpCost { get; }
        public bool Open { get; }
    }

    /// <summary>The form for Call In The Big Guns (SCR-006): where, how many, which Sections and who leads.</summary>
    public sealed class BigGunsPanel
    {
        public BigGunsPanel(string title, string placeText, IReadOnlyList<int> counts, int count,
            IReadOnlyList<GunSection> sections, IReadOnlyList<string> picked, string costText, string officerText)
        {
            Title = title;
            PlaceText = placeText;
            Counts = counts;
            Count = count;
            Sections = sections;
            Picked = picked;
            CostText = costText;
            OfficerText = officerText;
        }

        public string Title { get; }
        public string PlaceText { get; }
        public IReadOnlyList<int> Counts { get; }
        public int Count { get; }
        public IReadOnlyList<GunSection> Sections { get; }
        /// <summary>The names of the Sections picked, in order.</summary>
        public IReadOnlyList<string> Picked { get; }
        /// <summary>Every Section is picked, so the Card can be played.</summary>
        public bool Ready => Picked.Count == Count;
        public string CostText { get; }
        public string OfficerText { get; }
    }
}
