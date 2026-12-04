using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// An HQ or FOB attacks an adjacent enemy Brigade (MAP-006, MAP-036), when its owner orders it (MAP-043), at most once per turn
    /// (MAP-044). One-sided: no SP, no battle, no damage to the base. The Brigade loses the P-BOM-02 damage reduced only by trenches (MAP-061), with no other defence
    /// reduction, spread by BRG-041, and may be wiped out (BRG-023). No reload, and separate from bombardment (BOM-012).
    /// </summary>
    public sealed class BaseAttackCommand : ICommand, IEquatable<BaseAttackCommand>
    {
        public const string TypeName = "baseAttack";

        public BaseAttackCommand(string? faction, string locationId, int brigadeId)
        {
            Issuer = faction ?? "";
            LocationId = locationId ?? "";
            BrigadeId = brigadeId;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>The attacking HQ or FOB.</summary>
        public string LocationId { get; }
        public int BrigadeId { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BombardRules == null) return "There is no campaign to attack in";
            var from = state.Locations.FirstOrDefault(l => l.Id == LocationId);
            // FOW-023: one reason for a missing location and for one that is not the issuer's.
            if (from == null || from.Owner != Issuer) return "There is no location " + LocationId + ", or it is not owned by " + Issuer;
            if (!BaseRules.HasHealth(from.Type)) return "Only an HQ or FOB attacks; " + LocationId + " is " + from.Type + " (MAP-036)";
            if (from.AttackedTurn == state.TurnNumber) return LocationId + " has already attacked this turn (MAP-044)";
            // One reason for an unknown, own or distant Brigade, so a rejection tells nothing about an enemy out of view.
            if (!state.Brigades.Any(b => b.Id == BrigadeId && b.Faction != Issuer && from.Position.DistanceTo(b.Position) == 1))
                return "There is no enemy Brigade " + BrigadeId + " adjacent to " + LocationId + " (MAP-036)";
            return null;
        }

        public void Apply(GameState state)
        {
            state.Locations.Single(l => l.Id == LocationId).AttackedTurn = state.TurnNumber;
            var target = state.Brigades.Single(b => b.Id == BrigadeId);
            // MAP-061: only trenches reduce it, so no location is passed.
            BaseRules.Damage(state, target, state.BombardRules!.DamageOn(null, state.HasTrenches(target.Position)));
        }

        public Dictionary<string, object?> ToJson() =>
            CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["location"] = LocationId, ["brigade"] = (long)BrigadeId }, Issuer);

        public static BaseAttackCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("location", out var v) || !(v is string id)) throw new JsonException("Field 'location' must be a string");
            var brigade = CommandRegistry.RequireLong(json, "brigade");
            if (brigade < int.MinValue || brigade > int.MaxValue) throw new JsonException("Field 'brigade' out of range");
            return new BaseAttackCommand(CommandRegistry.OptionalIssuer(json), id, (int)brigade);
        }

        public bool Equals(BaseAttackCommand? other) => other != null && other.Issuer == Issuer && other.LocationId == LocationId && other.BrigadeId == BrigadeId;
        public override bool Equals(object? obj) => Equals(obj as BaseAttackCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, LocationId, BrigadeId);
    }
}
