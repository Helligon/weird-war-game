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
    }

    /// <summary>
    /// Setup (BRG-038, BRG-001, OFF-022): picks the officer who will lead the Faction's starting Brigade, a Generic Officer or any
    /// officer the Faction has unlocked and not yet used. It may be sent again to change the pick until the start is confirmed.
    /// The officer is only taken when the starting Brigade is confirmed with <see cref="ConfirmBrigadeCommand"/>, which uses a Generic Officer if none was picked.
    /// </summary>
    public sealed class PickOfficerCommand : ISetupOnlyCommand, IEquatable<PickOfficerCommand>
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
            if (state.FromScenario) return "A scenario places its starting Brigades, with no officer to pick (DEM-007)";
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
}
