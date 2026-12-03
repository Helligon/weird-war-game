using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// One side's reinforcement choice for a pending battle, named by its attacking Brigade: one friendly Brigade adjacent to
    /// the attacked hex joins (BIN-009 defender, BIN-010 attacker), or none (<see cref="BrigadeId"/> null, so the order
    /// can move on: interim, BT1). Which side it is follows from the issuer. The order (BIN-004, BIN-005): the defender
    /// chooses how to fight, the defender names, the attacker answers any offer, the attacker names.
    /// </summary>
    public sealed class ReinforceCommand : IBattleResponseCommand, IEquatable<ReinforceCommand>
    {
        public const string TypeName = "reinforce";

        public ReinforceCommand(string? faction, int attackerBrigadeId, int? brigadeId)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
            BrigadeId = brigadeId;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }
        /// <summary>The Brigade that joins, or null to decline.</summary>
        public int? BrigadeId { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.BattleRules == null) return "There is no campaign to fight in";
            var battle = state.Battles.FirstOrDefault(b => b.AttackerId == AttackerBrigadeId);
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
            var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
            if (Issuer == defender.Faction)
            {
                if (battle.Mode == BattleMode.Undecided) return "The defender chooses Fight or Offer auto-resolve first (BIN-005)";
                if (battle.DefenderReinforcementSettled) return "The defender has already made its reinforcement choice (BIN-009)";
            }
            else if (Issuer == attacker.Faction)
            {
                if (battle.Mode == BattleMode.Undecided) return "The defender chooses Fight or Offer auto-resolve first (BIN-005)";
                if (!battle.DefenderReinforcementSettled) return "The defender names its reinforcements first (BIN-009)";
                if (battle.Mode == BattleMode.AutoResolveOffered) return "The attacker answers the offer to auto-resolve first (BIN-004)";
                if (battle.AttackerReinforcementSettled) return "The attacker has already made its reinforcement choice (BIN-010)";
            }
            else return (Issuer.Length == 0 ? "An unnamed Faction" : Issuer) + " is not in this battle";
            if (BrigadeId == null) return null;

            var joining = state.Brigades.FirstOrDefault(b => b.Id == BrigadeId);
            if (joining == null) return "There is no Brigade " + BrigadeId;
            if (joining.Faction != Issuer) return "Brigade " + BrigadeId + " belongs to " + joining.Faction + ", not " + Issuer;
            // The attacking Brigade stands next to the attacked hex but is already fighting.
            if (battle.Involves(joining.Id)) return "Brigade " + BrigadeId + " is already in this battle (BIN-009, BIN-010)";
            // The defender stands on the attacked hex.
            if (joining.Position.DistanceTo(defender.Position) != 1)
                return "Brigade " + BrigadeId + " is not adjacent to the attacked hex (BIN-009, BIN-010)";
            // The side has one Brigade until it makes its single choice.
            if (state.BattleRules.MaxBrigadesPerSide < 2)
                return "A side may have " + state.BattleRules.MaxBrigadesPerSide + " Brigade in a battle (DEP-005, P-DEP-02)";
            return null;
        }

        public void Apply(GameState state)
        {
            var battle = state.Battles.Single(b => b.AttackerId == AttackerBrigadeId);
            var attackerSide = state.Brigades.Single(b => b.Id == battle.AttackerId).Faction == Issuer;
            state.SettleReinforcement(AttackerBrigadeId, attackerSide, BrigadeId);
        }

        public Dictionary<string, object?> ToJson()
        {
            var json = new Dictionary<string, object?> { ["attacker"] = (long)AttackerBrigadeId };
            if (BrigadeId != null) json["brigade"] = (long)BrigadeId.Value; // absent means decline
            return CommandRegistry.WithIssuer(json, Issuer);
        }

        public static ReinforceCommand FromJson(IReadOnlyDictionary<string, object?> json)
            => new ReinforceCommand(CommandRegistry.OptionalIssuer(json), Int(json, "attacker"),
                json.ContainsKey("brigade") ? Int(json, "brigade") : (int?)null);

        private static int Int(IReadOnlyDictionary<string, object?> json, string key)
        {
            var v = CommandRegistry.RequireLong(json, key);
            if (v < int.MinValue || v > int.MaxValue) throw new JsonException("Field '" + key + "' out of range");
            return (int)v;
        }

        public bool Equals(ReinforceCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.BrigadeId == BrigadeId;
        public override bool Equals(object? obj) => Equals(obj as ReinforceCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, BrigadeId);
    }
}
