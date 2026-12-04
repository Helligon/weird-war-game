using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A Faction's rolled and unconfirmed Brigade (BRG-037), and what its next steps cost.</summary>
    public sealed class RolledBrigade
    {
        internal RolledBrigade(string locationId, IReadOnlyList<SectionChoice> sections, int spCost, int rerollCp, int freeRerolls,
            IReadOnlyList<string> officers)
        { LocationId = locationId; Sections = sections; SpCost = spCost; RerollCp = rerollCp; FreeRerolls = freeRerolls; Officers = officers; }

        /// <summary>The HQ or FOB the roll was made at.</summary>
        public string LocationId { get; }
        /// <summary>The rolled Sections, in roll order, so an index here is the index to hold (BRG-037).</summary>
        public IReadOnlyList<SectionChoice> Sections { get; }
        /// <summary>The SP a confirm takes from the reserve (BRG-034, BRG-035).</summary>
        public int SpCost { get; }
        /// <summary>The CP the next re-roll costs (BRG-003); 0 while it is free.</summary>
        public int RerollCp { get; }
        /// <summary>Free re-rolls left (BRG-024).</summary>
        public int FreeRerolls { get; }
        /// <summary>The Generic Officer and the Faction's available named officers (BRG-007, OFF-022).</summary>
        public IReadOnlyList<string> Officers { get; }
    }

    /// <summary>
    /// What forming a Brigade accepts, for the screen (SCR-006, SCR-001). Queries: they change nothing and draw nothing
    /// (DLV-013, TEC-008). A Card's draw is <see cref="CardTargets.PendingRoll"/>.
    /// </summary>
    public static class Forming
    {
        /// <summary>The Section counts a roll accepts at the location now (BRG-035); empty if none can be rolled there.</summary>
        public static IReadOnlyList<int> Counts(GameState state, string faction, string locationId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.BrigadeRules == null) return Array.Empty<int>();
            return Enumerable.Range(1, state.BrigadeRules.MaxSections).Where(n =>
            {
                var roll = new RollBrigadeCommand(faction, locationId, n);
                return (state.CheckTurn(roll) ?? roll.Validate(state)) == null;
            }).ToList();
        }

        /// <summary>The Faction's waiting rolled Brigade, or null if it has none.</summary>
        public static RolledBrigade? Pending(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var player = state.Factions.FirstOrDefault(f => f.Id == faction);
            var roll = player?.PendingRoll;
            if (roll == null || roll.CardId != null) return null;
            var sections = roll.SectionTypeIds.Select(id => new SectionChoice(id, state.SectionTypes!.Get(id).SpCost)).ToList();
            // BRG-002, BRG-038: in setup the starting Brigade and its re-rolls are free.
            return new RolledBrigade(roll.LocationId, sections, state.InSetup ? 0 : sections.Sum(s => s.SpCost),
                state.InSetup || player!.FreeRerolls > 0 ? 0 : state.BrigadeRules!.RerollCp(roll.RerollCount),
                player!.FreeRerolls,
                new[] { Officer.Generic }.Concat(state.Officers.Available(faction)).ToList());
        }
    }
}
