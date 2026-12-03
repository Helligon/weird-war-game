using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>What the defender may pick besides a retreat, which is <see cref="RetreatCommand"/> (BIN-005).</summary>
    public enum DefenderChoice { Fight, OfferAutoResolve }

    /// <summary>The defender picks Fight or Offer auto-resolve for the battle, named by its attacking Brigade (BIN-005).</summary>
    public sealed class ChooseBattleCommand : IBattleResponseCommand, IEquatable<ChooseBattleCommand>
    {
        public const string TypeName = "chooseBattle";

        private static readonly string[] ChoiceNames = { "fight", "offerAutoResolve" }; // in DefenderChoice order

        public ChooseBattleCommand(string? faction, int attackerBrigadeId, DefenderChoice choice)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
            Choice = choice;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }
        public DefenderChoice Choice { get; }

        public string? Validate(GameState state)
        {
            var battle = state.BattleSeenBy(Issuer, AttackerBrigadeId); // BIN-017, FOW-016, FOW-021
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            if (state.Brigades.Single(b => b.Id == battle.DefenderId).Faction != Issuer)
                return "Only the defender chooses how the battle is fought (BIN-005)";
            if (battle.Mode != BattleMode.Undecided) return "The defender has already chosen (BIN-005)";
            if (Choice < DefenderChoice.Fight || Choice > DefenderChoice.OfferAutoResolve) return "There is no battle choice " + (int)Choice;
            return null;
        }

        public void Apply(GameState state)
            => state.SetBattleMode(AttackerBrigadeId, Choice == DefenderChoice.Fight ? BattleMode.Fight : BattleMode.AutoResolveOffered);

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?>
            {
                ["attacker"] = (long)AttackerBrigadeId,
                // An unknown choice is rejected by Validate, so it is never logged.
                ["choice"] = ChoiceNames[(int)Choice],
            }, Issuer);

        public static ChooseBattleCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var choice = json.TryGetValue("choice", out var v) && v is string name ? Array.IndexOf(ChoiceNames, name) : -1;
            if (choice < 0) throw new JsonException("Field 'choice' must be one of " + string.Join(", ", ChoiceNames));
            var attacker = CommandRegistry.RequireLong(json, "attacker");
            if (attacker < int.MinValue || attacker > int.MaxValue) throw new JsonException("Field 'attacker' out of range");
            return new ChooseBattleCommand(CommandRegistry.OptionalIssuer(json), (int)attacker, (DefenderChoice)choice);
        }

        public bool Equals(ChooseBattleCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.Choice == Choice;
        public override bool Equals(object? obj) => Equals(obj as ChooseBattleCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, Choice);
    }

    /// <summary>
    /// The defender's third choice: a voluntary retreat to a hex it picks, for P-BIN-01 SP (BIN-005, TRN-017, TRN-019).
    /// The battle ends unfought, the attacker moves into the vacated hex for no SP (TRN-011) and counts as having fought
    /// (BIN-016, TRN-031). Only the retreating Brigade's base morale changes: it falls as for a beaten defender
    /// (P-BIN-02, which is P-MOR-07).
    /// </summary>
    public sealed class RetreatCommand : IBattleResponseCommand, IEquatable<RetreatCommand>
    {
        public const string TypeName = "retreat";

        public RetreatCommand(string? faction, int attackerBrigadeId, HexCoord to)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
            To = to;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }
        /// <summary>The picked retreat hex, next to the defender (TRN-017). A friendly Brigade there is passed through (TRN-021).</summary>
        public HexCoord To { get; }

        public string? Validate(GameState state)
        {
            var battle = state.BattleSeenBy(Issuer, AttackerBrigadeId); // BIN-017, FOW-016, FOW-021
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
            var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
            var refused = Retreat.CheckPick(state, Issuer, defender, attacker.Position, To);
            // The issuer is checked first, so another Faction learns nothing about the defender.
            if (Issuer != defender.Faction) return refused;
            if (battle.Mode != BattleMode.Undecided) return "The defender has already chosen (BIN-005)";
            // The state fixed when the battle started (BIN-002), not the Brigade's state now.
            if (battle.DefenderSupply == SupplyState.Overextended) return "An Overextended Brigade cannot retreat (BIN-006)";
            if (defender.SP < state.BattleRules!.RetreatSpCost)
                return "A retreat costs " + state.BattleRules.RetreatSpCost + " SP; Brigade " + defender.Id + " has " + defender.SP + " (BIN-005, P-BIN-01)";
            return refused;
        }

        public void Apply(GameState state)
        {
            var battle = state.Battles.Single(b => b.AttackerId == AttackerBrigadeId);
            var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
            var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
            var vacated = defender.Position;
            attacker.Fought(state.TurnNumber); // BIN-016, TRN-031, BOM-034
            state.EndBattle(AttackerBrigadeId);
            defender.SP -= state.BattleRules!.RetreatSpCost; // TRN-017: once, however long the line
            Retreat.To(state, defender, To);
            state.ChangeMorale(defender, -state.BattleRules.MoraleChange); // BIN-005, P-BIN-02; BIN-016: the attacker's is unchanged
            attacker.Position = vacated; // TRN-011: no SP
        }

        public Dictionary<string, object?> ToJson()
        {
            var (c, r) = To.ToOffset();
            return CommandRegistry.WithIssuer(
                new Dictionary<string, object?> { ["attacker"] = (long)AttackerBrigadeId, ["to"] = new List<object?> { (long)c, (long)r } }, Issuer);
        }

        public static RetreatCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var attacker = CommandRegistry.RequireLong(json, "attacker");
            if (attacker < int.MinValue || attacker > int.MaxValue) throw new JsonException("Field 'attacker' out of range");
            if (!json.TryGetValue("to", out var v) || !(v is List<object?> pair) || pair.Count != 2 || !(pair[0] is long c) || !(pair[1] is long r)
                || c < 0 || c > 100000 || r < 0 || r > 100000)
                throw new JsonException("Field 'to' must be a [column,row] pair of whole numbers");
            return new RetreatCommand(CommandRegistry.OptionalIssuer(json), (int)attacker, HexCoord.FromOffset((int)c, (int)r));
        }

        public bool Equals(RetreatCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.To == To;
        public override bool Equals(object? obj) => Equals(obj as RetreatCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, To);
    }

    /// <summary>The attacker accepts the defender's offer to auto-resolve, or insists on fighting, after the defender's reinforcement choice (BIN-004).</summary>
    public sealed class AnswerAutoResolveCommand : IBattleResponseCommand, IEquatable<AnswerAutoResolveCommand>
    {
        public const string TypeName = "answerAutoResolve";

        public AnswerAutoResolveCommand(string? faction, int attackerBrigadeId, bool accept)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
            Accept = accept;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }
        /// <summary>True to accept auto-resolve, false to insist on fighting.</summary>
        public bool Accept { get; }

        public string? Validate(GameState state)
        {
            var battle = state.BattleSeenBy(Issuer, AttackerBrigadeId); // BIN-017, FOW-016, FOW-021
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            if (state.Brigades.Single(b => b.Id == battle.AttackerId).Faction != Issuer)
                return "Only the attacker answers an offer to auto-resolve (BIN-004)";
            if (battle.Mode != BattleMode.AutoResolveOffered) return "There is no offer to auto-resolve to answer (BIN-004)";
            if (!battle.DefenderReinforcementSettled) return "The defender names its reinforcements first (BIN-004, BIN-009)";
            return null;
        }

        public void Apply(GameState state)
            => state.SetBattleMode(AttackerBrigadeId, Accept ? BattleMode.AutoResolve : BattleMode.Fight);

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?>
            {
                ["attacker"] = (long)AttackerBrigadeId,
                ["answer"] = Accept ? "accept" : "insist",
            }, Issuer);

        public static AnswerAutoResolveCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("answer", out var v) || !(v is string answer) || answer != "accept" && answer != "insist")
                throw new JsonException("Field 'answer' must be accept or insist");
            var attacker = CommandRegistry.RequireLong(json, "attacker");
            if (attacker < int.MinValue || attacker > int.MaxValue) throw new JsonException("Field 'attacker' out of range");
            return new AnswerAutoResolveCommand(CommandRegistry.OptionalIssuer(json), (int)attacker, answer == "accept");
        }

        public bool Equals(AnswerAutoResolveCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.Accept == Accept;
        public override bool Equals(object? obj) => Equals(obj as AnswerAutoResolveCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, Accept);
    }
}
