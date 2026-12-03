using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// An HQ bombards a hex (BOM-001, BOM-003, BOM-006). The hex must be within P-BOM-06 (BOM-003), in the Faction's view, Recon
    /// reveals included (BOM-007), hold nothing of the Faction's own (BOM-029; its own hex is covered, as the HQ stands on it) and
    /// hold an enemy Brigade, HQ or FOB (BOM-013). It costs P-BOM-03 SP from the reserve (BOM-012, BOM-024) and starts the HQ's
    /// cooldown (BOM-012, P-BOM-04). It resolves at once: no battle and no return fire (BOM-002, BOM-020). An enemy Brigade in the
    /// hex loses health (BOM-014, BOM-017, BOM-028, BRG-041) and base morale (BOM-015, BOM-027). An enemy HQ or FOB there loses the full
    /// P-BOM-02 damage (BOM-016, BOM-025) in the same bombardment as the Brigade on it (BOM-019, BOM-026).
    /// </summary>
    public sealed class BombardCommand : ICommand, IEquatable<BombardCommand>
    {
        public const string TypeName = "bombard";

        public BombardCommand(string? faction, string locationId, HexCoord target)
        {
            Issuer = faction ?? "";
            LocationId = locationId ?? "";
            Target = target;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>The shooting HQ.</summary>
        public string LocationId { get; }
        public HexCoord Target { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BombardRules == null) return "There is no campaign to bombard in";
            var shooter = state.Locations.FirstOrDefault(l => l.Id == LocationId);
            if (shooter == null) return "There is no location " + LocationId;
            if (shooter.Owner != Issuer) return LocationId + " is not owned by " + Issuer;
            if (shooter.Type != LocationType.Hq) return "Only an HQ bombards; " + LocationId + " is " + shooter.Type + " (BOM-003, MAP-045)";
            if (state.TurnNumber < shooter.BombardReadyTurn) return LocationId + " is still reloading (BOM-012, P-BOM-04)";
            var rules = state.BombardRules;
            if (shooter.Position.DistanceTo(Target) > rules.Range) return "Hex " + Target + " is beyond the bombardment range of " + rules.Range + " (BOM-003)";
            // Before the target check, so a rejection tells nothing about a hex out of view.
            if (!state.FogOfWar!.VisibleHexes(state, Issuer).Contains(Target)) return "Hex " + Target + " is not in view (BOM-007)";
            // Looks only at the Faction's own things, so it tells nothing about the enemy. Garrison Sections (MAP-047) are not built.
            if (state.Brigades.Any(b => b.Faction == Issuer && b.Position.Equals(Target))
                || state.Locations.Any(l => l.Owner == Issuer && l.Position.Equals(Target)))
                return "Hex " + Target + " holds your own base, ST or Brigade (BOM-029)";
            if (!state.Brigades.Any(b => b.Faction != Issuer && b.Position.Equals(Target))
                && !state.Locations.Any(l => l.Position.Equals(Target) && l.Owner != null && l.Owner != Issuer && BaseRules.HasHealth(l.Type)))
                return "Hex " + Target + " holds no enemy Brigade, HQ or FOB (BOM-013)";
            var reserve = state.Factions.Single(f => f.Id == Issuer).Reserve;
            if (reserve < rules.SpCost) return "A bombardment costs " + rules.SpCost + " SP and the reserve has " + reserve + " (BOM-024)";
            return null;
        }

        public void Apply(GameState state)
        {
            state.Factions.Single(f => f.Id == Issuer).Reserve -= state.BombardRules!.SpCost;
            // The owner's turns come round every Factions.Count turns; it skips P-BOM-04 of them.
            state.Locations.Single(l => l.Id == LocationId).BombardReadyTurn =
                state.TurnNumber + (state.BombardRules.Cooldown + 1) * state.Factions.Count;

            var location = state.Locations.FirstOrDefault(l => l.Position.Equals(Target));
            // Read before the base is hit, because a levelled FOB changes type (MAP-010).
            var damage = state.BombardRules.DamageOn(location?.Type, state.HasTrenches(Target));
            foreach (var b in state.Brigades.Where(b => b.Faction != Issuer && b.Position.Equals(Target)).ToList())
            {
                BaseRules.Damage(state, b, damage);
                // A Brigade the damage wiped out is gone already, so changing its morale has no effect (BOM-017).
                state.ChangeMorale(b, -state.BombardRules.MoraleLoss); // BOM-015, BOM-027: not reduced where it stands
            }
            if (location != null && BaseRules.HasHealth(location.Type))
                state.BaseRules!.ReduceHealth(state, location, state.BombardRules.Damage, Issuer);
        }

        public Dictionary<string, object?> ToJson()
        {
            var (c, r) = Target.ToOffset();
            return CommandRegistry.WithIssuer(
                new Dictionary<string, object?> { ["location"] = LocationId, ["target"] = new List<object?> { (long)c, (long)r } }, Issuer);
        }

        public static BombardCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("location", out var v) || !(v is string id)) throw new JsonException("Field 'location' must be a string");
            if (!json.TryGetValue("target", out var raw) || !(raw is List<object?> pair) || pair.Count != 2 || !(pair[0] is long c) || !(pair[1] is long r)
                || c < 0 || c > 100000 || r < 0 || r > 100000)
                throw new JsonException("Field 'target' must be a [column,row] pair of whole numbers");
            return new BombardCommand(CommandRegistry.OptionalIssuer(json), id, HexCoord.FromOffset((int)c, (int)r));
        }

        public bool Equals(BombardCommand? other) => other != null && other.Issuer == Issuer && other.LocationId == LocationId && other.Target == Target;
        public override bool Equals(object? obj) => Equals(obj as BombardCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, LocationId, Target);
    }
}
