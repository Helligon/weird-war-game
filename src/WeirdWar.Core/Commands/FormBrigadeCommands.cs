using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// First step of forming a Brigade (BRG-037): the player picks 3 to 5 Sections (BRG-035) and the Sections are rolled at random
    /// from the standard roster (BRG-031, BRG-027) at the Faction's own HQ or FOB (BRG-005, MAP-008, MAP-023). The rolled Sections
    /// are stored in the state. No Brigade is made and no SP is spent until <see cref="ConfirmBrigadeCommand"/>. Re-rolls and holds
    /// are a later Story (BRG-003, BRG-037); a Faction has one roll pending at a time, so a new roll cannot be used to dodge their cost.
    /// </summary>
    public sealed class RollBrigadeCommand : ICommand, IEquatable<RollBrigadeCommand>
    {
        public const string TypeName = "rollBrigade";

        public RollBrigadeCommand(string? faction, string locationId, int count)
        {
            Issuer = faction ?? "";
            LocationId = locationId ?? "";
            Count = count;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;
        public string LocationId { get; }
        public int Count { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var faction = state.Factions.FirstOrDefault(f => f.Id == Issuer);
            if (faction == null) return "There is no Faction " + Issuer;
            if (faction.PendingRoll != null) return Issuer + " already has a rolled Brigade waiting; confirm it first (BRG-037)";
            var max = state.BrigadeRules.MaxSections;
            var min = state.BrigadeRules.MinFormedSections;
            if (Count < min || Count > max)
                return "A Brigade is formed with " + min + " to " + max + " Sections (BRG-035, P-BRG-01), not " + Count;
            var where = FormingPlace(state, Issuer, LocationId);
            if (where.Reason != null) return where.Reason;
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            faction.PendingRoll = new PendingRoll(LocationId, state.DrawSectionTypes(Count));
        }

        /// <summary>
        /// The hex a Brigade formed at <paramref name="locationId"/> appears on (BRG-026): the location's hex if free, otherwise the
        /// first free adjacent hex in the map's neighbour order (the rule does not say which; an assumption). Fails if the location is
        /// not the Faction's own HQ or FOB (BRG-005, MAP-008, MAP-023) or no hex is free.
        /// </summary>
        internal static (HexCoord? Hex, string? Reason) FormingPlace(GameState state, string faction, string locationId)
        {
            var loc = state.Locations.FirstOrDefault(l => l.Id == locationId);
            if (loc == null) return (null, "There is no location " + locationId);
            if (loc.Type != LocationType.Hq && loc.Type != LocationType.Fob)
                return (null, "A Brigade is formed only at an HQ or an FOB (BRG-005); " + locationId + " is " + loc.Type);
            if (loc.Owner != faction) return (null, locationId + " is not owned by " + faction + " (MAP-008, MAP-023)");
            if (!state.Brigades.Any(b => b.Position == loc.Position)) return (loc.Position, null);
            foreach (var n in state.Map!.Neighbours(loc.Position))
                if (state.Map.IsPassable(n) && !state.Brigades.Any(b => b.Position == n)) return (n, null);
            return (null, "There is no free hex at " + locationId + " or next to it (BRG-026)");
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?> { ["location"] = LocationId, ["count"] = (long)Count }, Issuer);

        public static RollBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("location", out var v) || !(v is string s)) throw new JsonException("Field 'location' must be a string");
            var count = CommandRegistry.RequireLong(json, "count");
            if (count < int.MinValue || count > int.MaxValue) throw new JsonException("Field 'count' out of range");
            return new RollBrigadeCommand(CommandRegistry.OptionalIssuer(json), s, (int)count);
        }

        public bool Equals(RollBrigadeCommand? other) => other != null && other.Issuer == Issuer && other.LocationId == LocationId && other.Count == Count;
        public override bool Equals(object? obj) => Equals(obj as RollBrigadeCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, LocationId, Count);
    }

    /// <summary>
    /// Last step of forming a Brigade (BRG-037): pays the SP of the rolled Sections from the reserve (RES-003, BRG-034, BRG-035),
    /// makes the Brigade with P-BRG-07 SP that is not taken from the reserve (BRG-025), places it (BRG-026) and gives it an officer
    /// (BRG-007, OFF-022): the named officer chosen here, or a Generic Officer. There is no cap on Brigades or on mixing Sections
    /// (BRG-028, BRG-029, BRG-009).
    /// </summary>
    public sealed class ConfirmBrigadeCommand : ICommand, IEquatable<ConfirmBrigadeCommand>
    {
        public const string TypeName = "confirmBrigade";

        public ConfirmBrigadeCommand(string? faction, string? officer = null)
        {
            Issuer = faction ?? "";
            Officer = officer ?? Simulation.Officer.Generic;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>The officer who will lead the Brigade: <see cref="Simulation.Officer.Generic"/> or an available named officer.</summary>
        public string Officer { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var faction = state.Factions.FirstOrDefault(f => f.Id == Issuer);
            if (faction == null) return "There is no Faction " + Issuer;
            var roll = faction.PendingRoll;
            if (roll == null) return Issuer + " has no rolled Brigade to confirm (BRG-037)";
            var where = RollBrigadeCommand.FormingPlace(state, Issuer, roll.LocationId);
            if (where.Reason != null) return where.Reason;
            var cost = Cost(state, roll);
            if (faction.Reserve < cost) return "The Sections cost " + cost + " SP and the reserve has " + faction.Reserve + " (RES-003)";
            if (!state.Officers.IsAvailable(Issuer, Officer)) return "The officer \"" + Officer + "\" is not available to " + Issuer + " (BRG-007)";
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            var roll = faction.PendingRoll!;
            var hex = RollBrigadeCommand.FormingPlace(state, Issuer, roll.LocationId).Hex!.Value;
            faction.Reserve -= Cost(state, roll);
            state.TakeOfficer(Issuer, Officer);
            var sections = roll.SectionTypeIds.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), Issuer, state.BrigadeRules!.NewBrigadeSp, hex, sections, Officer));
            faction.PendingRoll = null;
        }

        private static int Cost(GameState state, PendingRoll roll) => roll.SectionTypeIds.Sum(id => state.SectionTypes!.Get(id).SpCost);

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?> { ["officer"] = Officer }, Issuer);

        public static ConfirmBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            string? officer = null;
            if (json.TryGetValue("officer", out var v))
                officer = v as string ?? throw new JsonException("Field 'officer' must be a string");
            return new ConfirmBrigadeCommand(CommandRegistry.OptionalIssuer(json), officer);
        }

        public bool Equals(ConfirmBrigadeCommand? other) => other != null && other.Issuer == Issuer && other.Officer == Officer;
        public override bool Equals(object? obj) => Equals(obj as ConfirmBrigadeCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, Officer);
    }
}
