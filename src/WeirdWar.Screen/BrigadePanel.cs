using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>One Section as the side panel shows it (SCR-003).</summary>
    public sealed class SectionRow
    {
        public SectionRow(string name, int health, int maxHealth)
        {
            Name = name;
            Health = health;
            MaxHealth = maxHealth;
        }

        public string Name { get; }
        public int Health { get; }
        public int MaxHealth { get; }
        public string HealthText => Health + "/" + MaxHealth;
    }

    /// <summary>The side panel for a selected own Brigade (SCR-003), from the side's own view.</summary>
    public sealed class BrigadePanel
    {
        private BrigadePanel(string title, string supplyLine, IReadOnlyList<SectionRow> sections)
        {
            Title = title;
            SupplyLine = supplyLine;
            Sections = sections;
        }

        /// <summary>The Brigade's label in full (SCR-022).</summary>
        public string Title { get; }
        public string SupplyLine { get; }
        public IReadOnlyList<SectionRow> Sections { get; }

        public static BrigadePanel For(ViewOwnBrigade brigade, SectionTypeTable types, BrigadeTitles titles) => new BrigadePanel(
            TitleFor(brigade.Number, titles.TitleOf(brigade.Sections.Select(s => s.TypeId).ToList())),
            "SP " + brigade.SP + "  " + SupplyText(brigade.SupplyState),
            brigade.Sections.Select(s => new SectionRow(s.TypeId.Replace('-', ' ').ToUpperInvariant(), s.Health,
                types.Get(s.TypeId).Health)).ToList());

        /// <summary>"1ST INFANTRY": the map label's ordinal (SCR-020) and the title unshortened (SCR-022).</summary>
        public static string TitleFor(int number, BrigadeTitle title) =>
            ScreenText.Label(number, title).Split(' ')[0] + " " + title.ToString().ToUpperInvariant();

        public static string SupplyText(SupplyState state) => state switch
        {
            SupplyState.Overextended => "OVEREXTENDED",
            SupplyState.Supplied => "SUPPLIED",
            SupplyState.WellSupplied => "WELL SUPPLIED",
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
    }

    /// <summary>
    /// Where the Section rows sit in the side panel's selection place. Up to three are spaced as in the mockup; more
    /// are closed up so that they stay above the action buttons.
    /// </summary>
    public readonly struct PanelLayout
    {
        public const int SelectionHeight = 226;
        public const int FirstRowTop = 73;

        private PanelLayout(int step, int barTop, int barHeight)
        {
            Step = step;
            BarTop = barTop;
            BarHeight = barHeight;
        }

        /// <summary>From one Section name to the next.</summary>
        public int Step { get; }
        /// <summary>From a Section name's top to its health bar.</summary>
        public int BarTop { get; }
        public int BarHeight { get; }

        public static PanelLayout For(int sections)
        {
            if (sections <= 3) return new PanelLayout(48, 25, 8);
            const int barTop = 19, barHeight = 6;
            return new PanelLayout((SelectionHeight - FirstRowTop - barTop - barHeight) / (sections - 1), barTop, barHeight);
        }
    }
}
