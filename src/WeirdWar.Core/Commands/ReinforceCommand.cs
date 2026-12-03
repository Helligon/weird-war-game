using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// One side's reinforcement choice for a pending battle, named by its attacking Brigade: one friendly Brigade adjacent to
    /// the side's own Brigade joins (BIN-010 attacker, BIN-009 defender), or none (<see cref="BrigadeId"/> null, so the order
    /// can move on). Which side it is follows from the issuer. The attacker chooses first, then the defender (interim, BT1).
    /// A Brigade already in a pending battle cannot join (interim, Q-BIN-06).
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
            Brigade own;
            if (Issuer == attacker.Faction)
            {
                if (battle.AttackerReinforcementSettled) return "The attacker has already made its reinforcement choice (BIN-010)";
                own = attacker;
            }
            else if (Issuer == defender.Faction)
            {
                if (!battle.AttackerReinforcementSettled) return "The attacker chooses its reinforcements first (BIN-009)";
                if (battle.DefenderReinforcementSettled) return "The defender has already made its reinforcement choice (BIN-009)";
                own = defender;
            }
            else return (Issuer.Length == 0 ? "An unnamed Faction" : Issuer) + " is not in this battle";
            if (BrigadeId == null) return null;

            var joining = state.Brigades.FirstOrDefault(b => b.Id == BrigadeId);
            if (joining == null) return "There is no Brigade " + BrigadeId;
            if (joining.Faction != Issuer) return "Brigade " + BrigadeId + " belongs to " + joining.Faction + ", not " + Issuer;
            if (state.Battles.Any(x => x.Involves(joining.Id)))
                return "Brigade " + BrigadeId + " is already in a pending battle (TRN-037, Q-BIN-06)";
            if (joining.Position.DistanceTo(own.Position) != 1)
                return "Brigade " + BrigadeId + " is not adjacent to Brigade " + own.Id + " (BIN-009, BIN-010)";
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
