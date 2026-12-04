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
    /// are <see cref="RerollBrigadeCommand"/> (BRG-003, BRG-037); a Faction has one roll pending at a time, so a new roll cannot be used to dodge their cost.
    /// </summary>
    public sealed class RollBrigadeCommand : ISetupCommand, IEquatable<RollBrigadeCommand>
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
            if (state.InSetup)
            {
                // BRG-038, BRG-001: in setup the same roll forms the starting Brigade, at the Faction's HQ, with P-BRG-05 Sections.
                if (faction.StartConfirmed) return Issuer + " has already confirmed its starting Brigade (BRG-038)";
                if (state.FromScenario) return "A scenario places its starting Brigades; none is rolled (DEM-007)";
                if (Count != state.StartingSections) return "The starting Brigade has " + state.StartingSections + " Sections (BRG-001, P-BRG-05), not " + Count;
                var hq = state.Locations.FirstOrDefault(l => l.Id == LocationId);
                if (hq == null || hq.Type != LocationType.Hq || hq.Owner != Issuer) return "The starting Brigade is rolled at the Faction's own HQ (BRG-038)";
                return null;
            }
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
            // FOW-021: one reason for everything but an own HQ or FOB, so it tells nothing unseen.
            if (loc == null || loc.Owner != faction || (loc.Type != LocationType.Hq && loc.Type != LocationType.Fob))
                return (null, "\"" + locationId + "\" is not an HQ or FOB of " + faction + " (BRG-005, MAP-008, MAP-023)");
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
    /// Second step of forming a Brigade (BRG-037), repeatable: re-rolls the pending roll. The player holds any rolled Sections by index
    /// (none, some or all) and every Section that is not held is replaced from the seeded source (BRG-037). During play it costs CP:
    /// P-BRG-03 base plus step for each re-roll already made while forming this Brigade, with no limit on the count (BRG-003); only lack
    /// of CP refuses it. In setup it is free and nothing is charged (BRG-002, BRG-038, DEC-127). It costs no SP either way.
    /// </summary>
    public sealed class RerollBrigadeCommand : ISetupCommand, IEquatable<RerollBrigadeCommand>
    {
        public const string TypeName = "rerollBrigade";

        private readonly int[] _held;

        public RerollBrigadeCommand(string? faction, IEnumerable<int>? held = null)
        {
            Issuer = faction ?? "";
            _held = (held ?? new int[0]).OrderBy(i => i).ToArray();
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>Indexes of the rolled Sections that are kept, in ascending order.</summary>
        public IReadOnlyList<int> Held => _held;

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var faction = state.Factions.FirstOrDefault(f => f.Id == Issuer);
            if (faction == null) return "There is no Faction " + Issuer;
            var roll = faction.PendingRoll;
            if (roll == null) return Issuer + " has no rolled Brigade to re-roll (BRG-037)";
            var bad = roll.CheckHeld(_held);
            if (bad != null) return bad;
            if (_held.Length == roll.SectionTypeIds.Count) return "A re-roll must leave at least one Section to replace; holding all " + _held.Length + " is refused (BRG-037)";
            if (state.InSetup) return null; // BRG-002, BRG-038: free in setup
            if (roll.CardId == null && faction.FreeRerolls > 0) return null; // BRG-024: a Card's free re-roll costs no CP
            var cost = state.BrigadeRules.RerollCp(roll.RerollCount);
            if (faction.Cp < cost) return "The re-roll costs " + cost + " CP and " + Issuer + " has " + faction.Cp + " (BRG-003)";
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            var roll = faction.PendingRoll!;
            if (!state.InSetup)
            {
                if (roll.CardId == null && faction.FreeRerolls > 0) faction.FreeRerolls--; // BRG-024: never for a Card's draw // BRG-024: it still counts in RerollCount below (BRG-003)
                else faction.Cp -= state.BrigadeRules!.RerollCp(roll.RerollCount);
            }
            roll.Reroll(state, _held);
            roll.RerollCount++;
        }

        public Dictionary<string, object?> ToJson()
        {
            var held = new List<object?>();
            foreach (var i in _held) held.Add((long)i);
            return CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["held"] = held }, Issuer);
        }

        public static RerollBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("held", out var raw) || !(raw is List<object?> list)) throw new JsonException("Field 'held' must be an array of Section indexes");
            var held = new List<int>();
            foreach (var item in list)
            {
                if (!(item is long l) || l < int.MinValue || l > int.MaxValue) throw new JsonException("Each held entry must be a whole number");
                held.Add((int)l);
            }
            return new RerollBrigadeCommand(CommandRegistry.OptionalIssuer(json), held);
        }

        public bool Equals(RerollBrigadeCommand? other) => other != null && other.Issuer == Issuer && other._held.SequenceEqual(_held);
        public override bool Equals(object? obj) => Equals(obj as RerollBrigadeCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, _held.Length, _held.Sum());
    }

    /// <summary>
    /// Last step of forming a Brigade (BRG-037): pays the SP of the rolled Sections from the reserve (RES-003, BRG-034, BRG-035),
    /// makes the Brigade with P-BRG-07 SP that is not taken from the reserve (BRG-025), places it (BRG-026) and gives it an officer
    /// (BRG-007, OFF-022): the named officer chosen here, or a Generic Officer. There is no cap on Brigades or on mixing Sections
    /// (BRG-028, BRG-029, BRG-009).
    /// </summary>
    public sealed class ConfirmBrigadeCommand : ISetupCommand, IEquatable<ConfirmBrigadeCommand>
    {
        public const string TypeName = "confirmBrigade";

        public ConfirmBrigadeCommand(string? faction, string? officer = null, string? location = null)
        {
            LocationId = location;
            Issuer = faction ?? "";
            GivenOfficer = officer;
            Officer = officer ?? Simulation.Officer.Generic;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>The HQ or FOB chosen for a Card's draw (BRG-008, BRG-042), or null for a rolled Brigade, whose location was chosen at the roll.</summary>
        public string? LocationId { get; }

        /// <summary>The officer who will lead the Brigade: <see cref="Simulation.Officer.Generic"/> or an available named officer.</summary>
        public string Officer { get; }

        /// <summary>The officer the command names, or null when none is given. Null is not the same as an explicit generic (BRG-038, DEC-128).</summary>
        public string? GivenOfficer { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var faction = state.Factions.FirstOrDefault(f => f.Id == Issuer);
            if (faction == null) return "There is no Faction " + Issuer;
            var roll = faction.PendingRoll;
            if (roll == null) return Issuer + " has no rolled Brigade to confirm (BRG-037)";
            if (roll.CardId == null && LocationId != null) return "The location of a rolled Brigade was chosen at the roll (BRG-037)";
            // BRG-008: a Card's draw takes any own HQ or FOB here. FOW-021: one reason for everything else, so it tells nothing unseen.
            if (roll.CardId != null && !state.Locations.Any(l => l.Id == LocationId && l.Owner == Issuer && (l.Type == LocationType.Hq || l.Type == LocationType.Fob)))
                return "\"" + LocationId + "\" is not an HQ or FOB of " + Issuer + " (BRG-008, BRG-042)";
            var where = RollBrigadeCommand.FormingPlace(state, Issuer, LocationId ?? roll.LocationId);
            if (where.Reason != null) return where.Reason;
            if (state.InSetup)
            {
                // BRG-038, OFF-022: the starting Brigade is free; its officer is the one picked, or named here, else a Generic Officer.
                if (faction.StartConfirmed) return Issuer + " has already confirmed its starting Brigade (BRG-038)";
                if (GivenOfficer != null && faction.StartOfficer != null && faction.StartOfficer != GivenOfficer)
                    return "The officer \"" + Officer + "\" differs from the one picked, \"" + faction.StartOfficer + "\", a conflict (BRG-038)";
                var leader = SetupOfficer(faction);
                if (!state.Officers.IsAvailable(Issuer, leader)) return "The officer \"" + leader + "\" is not unlocked or not available to " + Issuer + " (OFF-022, BRG-001)";
                return null;
            }
            var cost = Cost(state, roll);
            if (faction.Reserve < cost) return "The Sections cost " + cost + " SP and the reserve has " + faction.Reserve + " (RES-003)";
            if (!state.Officers.IsAvailable(Issuer, Officer)) return "The officer \"" + Officer + "\" is not available to " + Issuer + " (BRG-007)";
            return null;
        }

        /// <summary>The starting officer in setup: a named one given here, else the one picked, else a Generic Officer (OFF-022).</summary>
        private string SetupOfficer(FactionState faction)
            => faction.StartOfficer ?? Officer;

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            var roll = faction.PendingRoll!;
            var hex = RollBrigadeCommand.FormingPlace(state, Issuer, LocationId ?? roll.LocationId).Hex!.Value;
            var sections = roll.SectionTypeIds.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            if (state.InSetup)
            {
                var leader = SetupOfficer(faction);
                state.TakeOfficer(Issuer, leader);
                state.AddBrigade(new Brigade(state.TakeBrigadeId(), Issuer, state.StartingBrigadeSp, hex, sections, leader));
                faction.PendingRoll = null;
                faction.StartConfirmed = true;
                state.LeaveSetupIfDone();
                return;
            }
            faction.Reserve -= Cost(state, roll);
            if (roll.CardId == null) faction.FreeRerolls = 0; // BRG-024: unused free re-rolls are lost at confirm, but a Card's draw keeps them
            state.TakeOfficer(Issuer, Officer);
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), Issuer, state.BrigadeRules!.NewBrigadeSp, hex, sections, Officer));
            faction.PendingRoll = null;
            if (roll.CardId != null)
            {
                // CRD-025, BRG-008: the Card is used up now.
                faction._hand.Remove(roll.CardId);
                state.Cards!.TryGet(roll.CardId, out var card);
                if (!card.SingleUse) faction._discard.Add(roll.CardId);
            }
        }

        private static int Cost(GameState state, PendingRoll roll) => roll.SectionTypeIds.Sum(id => state.SectionTypes!.Get(id).SpCost);

        public Dictionary<string, object?> ToJson()
        {
            var json = new Dictionary<string, object?>();
            if (GivenOfficer != null) json["officer"] = GivenOfficer;
            if (LocationId != null) json["location"] = LocationId;
            return CommandRegistry.WithIssuer(json, Issuer);
        }

        public static ConfirmBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            string? officer = null;
            if (json.TryGetValue("officer", out var v))
                officer = v as string ?? throw new JsonException("Field 'officer' must be a string");
            string? location = null;
            if (json.TryGetValue("location", out var l))
                location = l as string ?? throw new JsonException("Field 'location' must be a string");
            return new ConfirmBrigadeCommand(CommandRegistry.OptionalIssuer(json), officer, location);
        }

        public bool Equals(ConfirmBrigadeCommand? other) => other != null && other.Issuer == Issuer && other.GivenOfficer == GivenOfficer && other.LocationId == LocationId;
        public override bool Equals(object? obj) => Equals(obj as ConfirmBrigadeCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, GivenOfficer, LocationId);
    }
}
