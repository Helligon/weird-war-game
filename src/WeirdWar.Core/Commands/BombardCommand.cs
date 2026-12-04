using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// An HQ or an Artillery Brigade bombards a hex (BOM-001, BOM-003, BOM-006). The shooter is named by <see cref="LocationId"/> for an HQ
    /// or <see cref="BrigadeId"/> for a Brigade, never both. The hex must be within the shooter's range (P-BOM-06 for an HQ; P-BOM-01 for
    /// field guns, BOM-009), in the Faction's view, Recon reveals included (BOM-007), hold nothing of the Faction's own (BOM-029; the
    /// shooter's own hex is covered, as it stands on it) and hold an enemy Brigade, HQ or FOB (BOM-013). A Brigade needs a field gun
    /// Section (BOM-008) and pays from its own SP (BOM-010); an HQ pays from the reserve (BOM-012, BOM-024) and starts its cooldown
    /// (BOM-012, P-BOM-04). It resolves at once: no battle and no return fire (BOM-002, BOM-020). A Brigade's shot does P-BOM-02
    /// fieldgun damage per surviving gun Section (BOM-032) that has not
    /// fired or fought this turn from elsewhere (BOM-034). An enemy Brigade in the hex loses health (BOM-014, BOM-017, BOM-028, BRG-041)
    /// and base morale (BOM-015, BOM-027). An enemy HQ or FOB there loses the full damage (BOM-016, BOM-025) in the same bombardment as the
    /// Brigade on it (BOM-019, BOM-026). A Brigade
    /// bombards once a turn, plus once for each Continuous Shelling (BOM-023), which ends its movement for the turn (BOM-011), and not after fighting a battle in it (BOM-033).
    /// </summary>
    public sealed class BombardCommand : ICommand, IEquatable<BombardCommand>
    {
        public const string TypeName = "bombard";

        public BombardCommand(string? faction, string? locationId, HexCoord target, int? brigadeId = null)
        {
            Issuer = faction ?? "";
            LocationId = locationId ?? "";
            Target = target;
            BrigadeId = brigadeId;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>The shooting HQ, or "" when a Brigade shoots.</summary>
        public string LocationId { get; }
        /// <summary>The shooting Brigade, or null when an HQ shoots.</summary>
        public int? BrigadeId { get; }
        public HexCoord Target { get; }

        public string? Validate(GameState state)
        {
            var refusal = CheckShooter(state, out var from, out var range, out var rangeRule);
            if (refusal != null) return refusal;
            if (from.DistanceTo(Target) > range) return "Hex " + Target + " is beyond the bombardment range of " + range + " (" + rangeRule + ")";
            // Before the target check, so a rejection tells nothing about a hex out of view.
            if (!state.FogOfWar!.VisibleHexes(state, Issuer).Contains(Target)) return "Hex " + Target + " is not in view (BOM-007)";
            // Looks only at the Faction's own things, so it tells nothing about the enemy. Garrison Sections (MAP-047) are not built.
            if (state.Brigades.Any(b => b.Faction == Issuer && b.Position.Equals(Target))
                || state.Locations.Any(l => l.Owner == Issuer && l.Position.Equals(Target)))
                return "Hex " + Target + " holds your own base, ST or Brigade (BOM-029)";
            if (!state.Brigades.Any(b => b.Faction != Issuer && b.Position.Equals(Target))
                && !state.Locations.Any(l => l.Position.Equals(Target) && l.Owner != null && l.Owner != Issuer && BaseRules.HasHealth(l.Type)))
                return "Hex " + Target + " holds no enemy Brigade, HQ or FOB (BOM-013)";
            return CheckCost(state);
        }

        /// <summary>
        /// Why the shooter cannot fire now whatever the target, or null (SCR-012). <see cref="Target"/> is not looked at.
        /// A query: it changes nothing.
        /// </summary>
        public string? ShooterRefusal(GameState state)
            => state.CheckTurn(this) ?? CheckShooter(state, out _, out _, out _) ?? CheckCost(state);

        private string? CheckShooter(GameState state, out HexCoord from, out int range, out string rangeRule)
        {
            (from, range, rangeRule) = (default, 0, "BOM-003");
            if (state.Map == null || state.BombardRules == null) return "There is no campaign to bombard in";
            var rules = state.BombardRules;
            if (BrigadeId == null)
            {
                var shooter = state.Locations.FirstOrDefault(l => l.Id == LocationId);
                // FOW-023: one reason for a missing location and for one that is not the issuer's.
                if (shooter == null || shooter.Owner != Issuer) return "There is no location " + LocationId + ", or it is not owned by " + Issuer;
                if (shooter.Type != LocationType.Hq) return "Only an HQ bombards; " + LocationId + " is " + shooter.Type + " (BOM-003, MAP-045)";
                if (state.TurnNumber < shooter.BombardReadyTurn) return LocationId + " is still reloading (BOM-012, P-BOM-04)";
                (from, range) = (shooter.Position, rules.HqRange);
            }
            else
            {
                if (LocationId != "") return "A bombardment has one shooter: an HQ or a Brigade";
                var shooter = state.Brigades.FirstOrDefault(b => b.Id == BrigadeId);
                if (shooter == null || shooter.Faction != Issuer) return "There is no Brigade " + BrigadeId; // FOW-021
                if (Guns(shooter) == 0) return "Brigade " + BrigadeId + " has no field gun Section (BOM-008, P-BOM-01)";
                if (shooter.HasBombardedIn(state.TurnNumber) && !shooter.IsReloadedIn(state.TurnNumber)) return "Brigade " + BrigadeId + " has already bombarded this turn (BOM-023)";
                if (shooter.HasFoughtIn(state.TurnNumber)) return "Brigade " + BrigadeId + " has fought a battle this turn and cannot bombard (BOM-033)";
                if (!GunsReady(shooter, state.TurnNumber).Any()) return "Every field gun Section of Brigade " + BrigadeId + " has already fired or fought this turn (BOM-034)";
                (from, range) = (shooter.Position, rules.FieldGunRange);
                rangeRule = "BOM-003, BOM-009";
            }
            return null;
        }

        /// <summary>Whether the shooter can pay (BOM-024). Only for a shooter that passed <see cref="CheckShooter"/>.</summary>
        private string? CheckCost(GameState state)
        {
            var rules = state.BombardRules!;
            if (BrigadeId == null)
            {
                var reserve = state.Factions.Single(f => f.Id == Issuer).Reserve;
                if (reserve < rules.HqSpCost) return "A bombardment costs " + rules.HqSpCost + " SP and the reserve has " + reserve + " (BOM-024)";
            }
            else
            {
                var sp = state.Brigades.Single(b => b.Id == BrigadeId).SP;
                if (sp < rules.FieldGunSpCost) return "A bombardment costs " + rules.FieldGunSpCost + " SP and the Brigade has " + sp + " (BOM-010, BOM-024)";
            }
            return null;
        }

        /// <summary>Surviving field gun Sections; a Section at 0 health has already been removed.</summary>
        internal static int Guns(Brigade b) => b.Sections.Count(s => s.TypeId == BombardRules.FieldGunTypeId);

        /// <summary>The field gun Sections that may fire from this Brigade now (BOM-034).</summary>
        internal static IEnumerable<Section> GunsReady(Brigade b, int turn)
            => b.Sections.Where(s => s.TypeId == BombardRules.FieldGunTypeId && s.MayFireFrom(b.Id, turn));

        public void Apply(GameState state)
        {
            var rules = state.BombardRules!;
            int shot;
            if (BrigadeId == null)
            {
                state.Factions.Single(f => f.Id == Issuer).Reserve -= rules.HqSpCost;
                // The owner's turns come round every Factions.Count turns; it skips P-BOM-04 of them.
                state.Locations.Single(l => l.Id == LocationId).BombardReadyTurn =
                    state.TurnNumber + (rules.Cooldown + 1) * state.Factions.Count;
                shot = rules.Damage;
            }
            else
            {
                var shooter = state.Brigades.Single(b => b.Id == BrigadeId);
                shooter.SP -= rules.FieldGunSpCost;
                shooter.BombardedTurn = state.TurnNumber; // BOM-011, BOM-023
                shooter.ReloadedTurn = 0; // the reload, if any, is used up
                var guns = GunsReady(shooter, state.TurnNumber).ToList();
                foreach (var s in guns) (s.UsedTurn, s.UsedFromBrigadeId) = (state.TurnNumber, shooter.Id); // BOM-034
                shot = guns.Count * rules.FieldGunDamage;
            }

            var location = state.Locations.FirstOrDefault(l => l.Position.Equals(Target));
            // Read before the base is hit, because a levelled FOB changes type (MAP-010).
            var damage = rules.DamageOn(location?.Type, state.HasTrenches(Target), shot);
            foreach (var b in state.Brigades.Where(b => b.Faction != Issuer && b.Position.Equals(Target)).ToList())
            {
                BaseRules.Damage(state, b, damage);
                // A Brigade the damage wiped out is gone already, so changing its morale has no effect (BOM-017).
                state.ChangeMorale(b, -rules.MoraleLoss); // BOM-015, BOM-027: not reduced where it stands
            }
            if (location != null && BaseRules.HasHealth(location.Type))
                state.BaseRules!.ReduceHealth(state, location, shot, Issuer);
        }

        public Dictionary<string, object?> ToJson()
        {
            var (c, r) = Target.ToOffset();
            var json = new Dictionary<string, object?> { ["target"] = new List<object?> { (long)c, (long)r } };
            // An HQ's shot is written as it always was, so the command format is unchanged (older saves are still rejected by data version, CMP-014).
            if (BrigadeId == null) json["location"] = LocationId;
            else json["brigade"] = (long)BrigadeId.Value;
            return CommandRegistry.WithIssuer(json, Issuer);
        }

        public static BombardCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            string? id = null;
            int? brigade = null;
            if (json.ContainsKey("brigade"))
            {
                if (json.ContainsKey("location")) throw new JsonException("A bombardment has 'location' or 'brigade', not both");
                var n = CommandRegistry.RequireLong(json, "brigade");
                if (n < int.MinValue || n > int.MaxValue) throw new JsonException("Field 'brigade' out of range");
                brigade = (int)n;
            }
            else if (json.TryGetValue("location", out var v) && v is string s) id = s;
            else throw new JsonException("Field 'location' must be a string");
            if (!json.TryGetValue("target", out var raw) || !(raw is List<object?> pair) || pair.Count != 2 || !(pair[0] is long c) || !(pair[1] is long r)
                || c < 0 || c > 100000 || r < 0 || r > 100000)
                throw new JsonException("Field 'target' must be a [column,row] pair of whole numbers");
            return new BombardCommand(CommandRegistry.OptionalIssuer(json), id, HexCoord.FromOffset((int)c, (int)r), brigade);
        }

        public bool Equals(BombardCommand? other) => other != null && other.Issuer == Issuer && other.LocationId == LocationId && other.BrigadeId == BrigadeId && other.Target == Target;
        public override bool Equals(object? obj) => Equals(obj as BombardCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, LocationId, BrigadeId, Target);
    }
}
