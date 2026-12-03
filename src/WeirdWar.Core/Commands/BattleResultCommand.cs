using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>How a battle ended. <see cref="Draw"/> is VIC-007's outcome.</summary>
    public enum BattleOutcome { AttackerWins, DefenderWins, Draw }

    /// <summary>The health one Section loses in a battle. The Section is named by its place in its Brigade, from 0, before the result.</summary>
    public sealed class SectionLoss : IEquatable<SectionLoss>
    {
        public SectionLoss(int brigadeId, int sectionIndex, int health) { BrigadeId = brigadeId; SectionIndex = sectionIndex; Health = health; }

        public int BrigadeId { get; }
        public int SectionIndex { get; }
        public int Health { get; }

        public bool Equals(SectionLoss? other) => other != null && other.BrigadeId == BrigadeId && other.SectionIndex == SectionIndex && other.Health == Health;
        public override bool Equals(object? obj) => Equals(obj as SectionLoss);
        public override int GetHashCode() => HashCode.Combine(BrigadeId, SectionIndex, Health);
    }

    /// <summary>
    /// The placeholder battle result, standing in for the real-time battle and auto-resolve, which are not designed (Q-BIN-01).
    /// It names a pending battle by its attacking Brigade, an outcome and the Section losses of any Brigade in it, and either
    /// Faction in the battle may send it (BIN-017), once every battle choice is made (BIN-005). The losses come off the Sections' health, a Section left with none is removed,
    /// a Brigade left with no Sections is wiped out (BRG-023), and the battle is cleared. A defender win or a draw
    /// moves nobody and changes no capture (TRN-012, TRN-015, VIC-008). Every Brigade in the battle has then fought this turn (TRN-031, BIN-018).
    /// With a winner, base morale rises on the winning side and falls as much on the losing side (MOR-015, MOR-016); a draw changes none
    /// (VIC-008). Interim: reinforcing Brigades change with their side.
    /// When the attacker wins, the defender retreats or, with no usable hex, is destroyed (TRN-013, TRN-014), and the attacker moves
    /// into the vacated hex for no SP (TRN-011); a wiped-out attacker moves nowhere. Reinforcing Brigades never move (BIN-015).
    /// </summary>
    public sealed class BattleResultCommand : IBattleResponseCommand, IEquatable<BattleResultCommand>
    {
        public const string TypeName = "battleResult";

        private static readonly string[] OutcomeNames = { "attackerWins", "defenderWins", "draw" }; // in BattleOutcome order

        public BattleResultCommand(string? faction, int attackerBrigadeId, BattleOutcome outcome, IEnumerable<SectionLoss> losses)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
            Outcome = outcome;
            Losses = Array.AsReadOnly(losses?.ToArray() ?? new SectionLoss[0]);
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }
        public BattleOutcome Outcome { get; }
        public IReadOnlyList<SectionLoss> Losses { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null) return "There is no campaign to fight in";
            var battle = state.Battles.FirstOrDefault(b => b.AttackerId == AttackerBrigadeId);
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            if (!state.Brigades.Any(b => (b.Id == battle.AttackerId || b.Id == battle.DefenderId) && b.Faction == Issuer))
                return (Issuer.Length == 0 ? "An unnamed Faction" : Issuer) + " is not in this battle (BIN-017)";
            // The attacker names last, and only after every other choice (ReinforceCommand), so this one check covers them all.
            if (!battle.AttackerReinforcementSettled) return "The battle choices are not complete (BIN-005)";
            if (Outcome < BattleOutcome.AttackerWins || Outcome > BattleOutcome.Draw) return "There is no battle outcome " + (int)Outcome;
            var named = new HashSet<(int, int)>();
            foreach (var loss in Losses)
            {
                if (!battle.Involves(loss.BrigadeId)) return "Brigade " + loss.BrigadeId + " is not in this battle";
                var brigade = state.Brigades.Single(b => b.Id == loss.BrigadeId);
                if (loss.SectionIndex < 0 || loss.SectionIndex >= brigade.Sections.Count)
                    return "Brigade " + loss.BrigadeId + " has no Section " + loss.SectionIndex;
                if (loss.Health < 1) return "A Section loss must be at least 1";
                if (!named.Add((loss.BrigadeId, loss.SectionIndex)))
                    return "Section " + loss.SectionIndex + " of Brigade " + loss.BrigadeId + " is named twice";
            }
            return null;
        }

        public void Apply(GameState state)
        {
            // TRN-031, BIN-018: every Brigade in the battle has fought, reinforcements included.
            var battle = state.Battles.Single(b => b.AttackerId == AttackerBrigadeId);
            foreach (var b in state.Brigades.Where(b => battle.Involves(b.Id)))
            {
                b.FoughtTurn = state.TurnNumber;
                // MOR-015; VIC-008: none for a draw. Interim: a reinforcing Brigade changes with its side.
                if (Outcome == BattleOutcome.Draw) continue;
                var attacking = b.Id == battle.AttackerId || b.Id == battle.AttackerReinforcementId;
                var won = attacking == (Outcome == BattleOutcome.AttackerWins);
                state.ChangeMorale(b, won ? state.BattleRules!.MoraleChange : -state.BattleRules!.MoraleChange);
            }
            // Taken before the losses, which may remove either Brigade.
            var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
            var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
            var vacated = defender.Position;
            state.EndBattle(AttackerBrigadeId);
            // Highest Section first, so a removal does not shift the places still to be damaged.
            foreach (var loss in Losses.OrderByDescending(l => l.SectionIndex).ThenBy(l => l.BrigadeId))
            {
                var brigade = state.Brigades.Single(b => b.Id == loss.BrigadeId);
                var section = brigade.Sections[loss.SectionIndex];
                if (loss.Health >= section.Health) state.RemoveSectionFromBrigade(brigade, loss.SectionIndex, wipedOut: true);
                else section.Health -= loss.Health;
            }
            if (Outcome != BattleOutcome.AttackerWins) return;
            // TRN-013, TRN-014: a defender that survived its losses retreats, away from the hex the attack came from.
            if (state.Brigades.Contains(defender)) Retreat.AfterDefeat(state, defender, attacker.Position);
            // TRN-011: no SP. An ST is then captured as usual (TRN-009); an HQ is not (TRN-009).
            if (state.Brigades.Contains(attacker)) attacker.Position = vacated;
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?>
            {
                ["attacker"] = (long)AttackerBrigadeId,
                // An unknown outcome is rejected by Validate, so it is never logged.
                ["outcome"] = OutcomeNames[(int)Outcome],
                ["losses"] = Losses.Select(l => (object?)new Dictionary<string, object?>
                {
                    ["brigade"] = (long)l.BrigadeId,
                    ["section"] = (long)l.SectionIndex,
                    ["health"] = (long)l.Health,
                }).ToList(),
            }, Issuer);

        public static BattleResultCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var outcome = json.TryGetValue("outcome", out var o) && o is string name ? Array.IndexOf(OutcomeNames, name) : -1;
            if (outcome < 0) throw new JsonException("Field 'outcome' must be one of " + string.Join(", ", OutcomeNames));
            if (!json.TryGetValue("losses", out var v) || !(v is List<object?> list)) throw new JsonException("Field 'losses' must be an array");
            var losses = new List<SectionLoss>();
            foreach (var item in list)
            {
                if (!(item is Dictionary<string, object?> l)) throw new JsonException("A Section loss must be a JSON object");
                losses.Add(new SectionLoss(Int(l, "brigade"), Int(l, "section"), Int(l, "health")));
            }
            return new BattleResultCommand(CommandRegistry.OptionalIssuer(json), Int(json, "attacker"), (BattleOutcome)outcome, losses);
        }

        private static int Int(IReadOnlyDictionary<string, object?> json, string key)
        {
            var v = CommandRegistry.RequireLong(json, key);
            if (v < int.MinValue || v > int.MaxValue) throw new JsonException("Field '" + key + "' out of range");
            return (int)v;
        }

        public bool Equals(BattleResultCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.Outcome == Outcome && other.Losses.SequenceEqual(Losses);
        public override bool Equals(object? obj) => Equals(obj as BattleResultCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, Outcome, Losses.Count);
    }
}
