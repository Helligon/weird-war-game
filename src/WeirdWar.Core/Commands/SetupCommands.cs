using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>Checks shared by the setup commands (BRG-038).</summary>
    internal static class SetupChecks
    {
        /// <summary>Why a setup command from <paramref name="issuer"/> cannot run now, or null. <paramref name="faction"/> is the issuer's Faction.</summary>
        internal static string? Check(GameState state, string issuer, out FactionState faction)
        {
            faction = null!;
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to set up";
            if (!state.InSetup) return "The setup phase is over (BRG-038)";
            var found = state.Factions.FirstOrDefault(f => f.Id == issuer);
            if (found == null) return "There is no Faction " + issuer;
            faction = found;
            if (found.StartConfirmed) return issuer + " has already confirmed its starting Brigade (BRG-038)";
            return null;
        }

        internal static string HqOf(GameState state, string faction)
            => state.Locations.First(l => l.Location.Type == Maps.LocationType.Hq && l.Location.Faction == faction).Id;
    }

    /// <summary>
    /// Setup (BRG-038, BRG-001, OFF-022): picks the officer who will lead the Faction's starting Brigade, a Generic Officer or any
    /// officer the Faction has unlocked and not yet used. It may be sent again to change the pick until the start is confirmed.
    /// The officer is only taken at <see cref="ConfirmStartCommand"/>.
    /// </summary>
    public sealed class PickOfficerCommand : ISetupCommand, IEquatable<PickOfficerCommand>
    {
        public const string TypeName = "pickOfficer";

        public PickOfficerCommand(string? faction, string? officer)
        {
            Issuer = faction ?? "";
            Officer = officer ?? "";
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        public string Officer { get; }

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out _);
            if (reason != null) return reason;
            if (!state.Officers.IsAvailable(Issuer, Officer)) return "The officer \"" + Officer + "\" is not unlocked or not available to " + Issuer + " (OFF-022, BRG-001)";
            return null;
        }

        public void Apply(GameState state) => state.Factions.Single(f => f.Id == Issuer).StartOfficer = Officer;

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["officer"] = Officer }, Issuer);

        public static PickOfficerCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("officer", out var v) || !(v is string s)) throw new JsonException("Field 'officer' must be a string");
            return new PickOfficerCommand(CommandRegistry.OptionalIssuer(json), s);
        }

        public bool Equals(PickOfficerCommand? other) => other != null && other.Issuer == Issuer && other.Officer == Officer;
        public override bool Equals(object? obj) => Equals(obj as PickOfficerCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, Officer);
    }

    /// <summary>
    /// Setup (BRG-038, BRG-001, P-BRG-05): rolls the Faction's starting Brigade, P-BRG-05 random Sections from the standard roster,
    /// and stores them in the state as the Faction's pending roll at its HQ. No SP is paid (BRG-037). Rolling again is a re-roll.
    /// </summary>
    public sealed class RollStartCommand : ISetupCommand, IEquatable<RollStartCommand>
    {
        public const string TypeName = "rollStart";

        public RollStartCommand(string? faction) { Issuer = faction ?? ""; }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out var faction);
            if (reason != null) return reason;
            if (faction.PendingRoll != null) return Issuer + " has already rolled its starting Brigade; re-roll it instead (BRG-037)";
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            faction.PendingRoll = new PendingRoll(SetupChecks.HqOf(state, Issuer), state.DrawSectionTypes(state.StartingSections));
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(new Dictionary<string, object?>(), Issuer);

        public static RollStartCommand FromJson(IReadOnlyDictionary<string, object?> json) => new RollStartCommand(CommandRegistry.OptionalIssuer(json));

        public bool Equals(RollStartCommand? other) => other != null && other.Issuer == Issuer;
        public override bool Equals(object? obj) => Equals(obj as RollStartCommand);
        public override int GetHashCode() => Issuer.GetHashCode();
    }

    /// <summary>
    /// Setup (BRG-038, BRG-002, BRG-037): re-rolls the starting Brigade. The Sections at the held indexes stay as they are and each
    /// other Section is replaced by a new draw. It costs no CP and there is no limit on how often (BRG-002). Needs a pending roll.
    /// It shares <see cref="PendingRoll.CheckHeld"/> and <see cref="PendingRoll.Reroll"/> with the re-roll during play (BRG-003).
    /// </summary>
    public sealed class RerollStartCommand : ISetupCommand, IEquatable<RerollStartCommand>
    {
        public const string TypeName = "rerollStart";

        public RerollStartCommand(string? faction, IEnumerable<int>? held = null)
        {
            Issuer = faction ?? "";
            Held = (held ?? Enumerable.Empty<int>()).ToList().AsReadOnly();
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;

        /// <summary>Indexes of the rolled Sections to keep.</summary>
        public IReadOnlyList<int> Held { get; }

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out var faction);
            if (reason != null) return reason;
            if (faction.PendingRoll == null) return Issuer + " has no rolled starting Brigade to re-roll (BRG-037)";
            return faction.PendingRoll.CheckHeld(Held);
        }

        public void Apply(GameState state) => state.Factions.Single(f => f.Id == Issuer).PendingRoll!.Reroll(state, Held);

        public Dictionary<string, object?> ToJson()
            => CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["held"] = Held.Select(i => (object?)(long)i).ToList() }, Issuer);

        public static RerollStartCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("held", out var v) || !(v is List<object?> list)) throw new JsonException("Field 'held' must be an array");
            var held = new List<int>();
            foreach (var item in list)
            {
                if (!(item is long l) || l < int.MinValue || l > int.MaxValue) throw new JsonException("Field 'held' must hold whole numbers");
                held.Add((int)l);
            }
            return new RerollStartCommand(CommandRegistry.OptionalIssuer(json), held);
        }

        public bool Equals(RerollStartCommand? other) => other != null && other.Issuer == Issuer && other.Held.SequenceEqual(Held);
        public override bool Equals(object? obj) => Equals(obj as RerollStartCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, Held.Count);
    }

    /// <summary>
    /// Setup (BRG-038): confirms the starting Brigade. Needs a picked officer and a roll. The Brigade is made at the Faction's HQ
    /// with P-BRG-09 SP, led by the picked officer (BRG-001, OFF-022). No SP is paid from the reserve: the starting Brigade is free.
    /// When every Faction has confirmed, the game leaves the setup phase.
    /// </summary>
    public sealed class ConfirmStartCommand : ISetupCommand, IEquatable<ConfirmStartCommand>
    {
        public const string TypeName = "confirmStart";

        public ConfirmStartCommand(string? faction) { Issuer = faction ?? ""; }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out var faction);
            if (reason != null) return reason;
            if (faction.StartOfficer == null) return Issuer + " has not picked an officer (BRG-038)";
            if (faction.PendingRoll == null) return Issuer + " has not rolled its starting Brigade (BRG-038)";
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            var roll = faction.PendingRoll!;
            var officer = faction.StartOfficer!;
            var hq = state.Locations.Single(l => l.Id == roll.LocationId);
            state.TakeOfficer(Issuer, officer);
            var sections = roll.SectionTypeIds.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), Issuer, state.StartingBrigadeSp, hq.Position, sections, officer));
            faction.PendingRoll = null;
            faction.StartConfirmed = true;
            if (state.Factions.All(f => f.StartConfirmed))
            {
                foreach (var f in state.Factions) { f.StartConfirmed = false; f.StartOfficer = null; }
                state.InSetup = false;
            }
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(new Dictionary<string, object?>(), Issuer);

        public static ConfirmStartCommand FromJson(IReadOnlyDictionary<string, object?> json) => new ConfirmStartCommand(CommandRegistry.OptionalIssuer(json));

        public bool Equals(ConfirmStartCommand? other) => other != null && other.Issuer == Issuer;
        public override bool Equals(object? obj) => Equals(obj as ConfirmStartCommand);
        public override int GetHashCode() => Issuer.GetHashCode();
    }
}
