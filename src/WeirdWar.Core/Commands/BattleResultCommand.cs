using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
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
    /// Each Section named as escaped then costs its Brigade P-VIC-03, win, loss or draw (VIC-009). A Medic heals no higher than the
    /// starting health (ROS-009), so a real battle yields no gains; they are kept for the log format.
    /// When the attacker wins, the defender retreats or, with no usable hex, is destroyed (TRN-013, TRN-014), and the attacker moves
    /// into the vacated hex for no SP (TRN-011); a wiped-out attacker moves nowhere. Reinforcing Brigades never move (BIN-015).
    /// With Iron Officers off, a named Officer who fell is wounded, and a surviving Brigade takes the Generic Officer
    /// (OFF-010, OFF-018, OFF-020).
    /// </summary>
    public sealed class BattleResultCommand : IBattleResponseCommand, IEquatable<BattleResultCommand>
    {
        public const string TypeName = "battleResult";

        private static readonly string[] OutcomeNames = { "attackerWins", "defenderWins", "draw" }; // in BattleOutcome order

        public BattleResultCommand(string? faction, int attackerBrigadeId, BattleOutcome outcome, IEnumerable<SectionLoss> losses,
            IEnumerable<(int BrigadeId, int SectionIndex)>? escaped = null, IEnumerable<SectionLoss>? gains = null,
            IEnumerable<int>? fallenOfficers = null)
        {
            FallenOfficers = Array.AsReadOnly(fallenOfficers?.ToArray() ?? new int[0]);
            Escaped = Array.AsReadOnly(escaped?.ToArray() ?? new (int, int)[0]);
            Gains = Array.AsReadOnly(gains?.ToArray() ?? new SectionLoss[0]);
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
        /// <summary>Sections that routed and escaped (VIC-003, VIC-009), named as in <see cref="SectionLoss"/>.</summary>
        public IReadOnlyList<(int BrigadeId, int SectionIndex)> Escaped { get; }
        /// <summary>Health gained: here <see cref="SectionLoss.Health"/> is added to the Section.</summary>
        public IReadOnlyList<SectionLoss> Gains { get; }

        /// <summary>The Brigades whose named Officer died in the battle (OFF-010).</summary>
        public IReadOnlyList<int> FallenOfficers { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null) return "There is no campaign to fight in";
            var battle = state.BattleSeenBy(Issuer, AttackerBrigadeId); // BIN-017, FOW-016, FOW-021
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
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
            foreach (var gain in Gains)
            {
                var section = Find(state, battle, gain.BrigadeId, gain.SectionIndex);
                if (section == null) return "A gain names a Section that is not in this battle";
                var type = state.SectionTypes!.Get(section.TypeId);
                if (gain.Health < 1 || gain.Health > type.MaxUnits * type.HealthPerUnit - section.Health)
                    return "A Section gain must be at least 1 and stay within its full size (HIE-004)";
                if (!named.Add((gain.BrigadeId, gain.SectionIndex)))
                    return "Section " + gain.SectionIndex + " of Brigade " + gain.BrigadeId + " is named twice";
            }
            var escapes = new HashSet<(int, int)>();
            foreach (var (brigadeId, index) in Escaped)
            {
                var section = Find(state, battle, brigadeId, index);
                if (section == null) return "An escape names a Section that is not in this battle";
                if (!escapes.Add((brigadeId, index))) return "Section " + index + " of Brigade " + brigadeId + " escapes twice";
                if (Losses.Any(l => l.BrigadeId == brigadeId && l.SectionIndex == index && l.Health >= section.Health))
                    return "A destroyed Section cannot have escaped (VIC-003)";
            }
            var fallen = new HashSet<int>();
            foreach (var brigadeId in FallenOfficers)
            {
                if (!battle.Involves(brigadeId)) return "Brigade " + brigadeId + " is not in this battle";
                if (!fallen.Add(brigadeId)) return "The Officer of Brigade " + brigadeId + " falls twice";
            }
            if (FallenOfficers.Count > 0 && !state.IronOfficers) _ = state.OfficerRules!.WoundedTurns(); // as below (DLV-014)
            if (Escaped.Count > 0) _ = state.BattleRules!.EscapedMoraleLoss(); // a missing or bad value fails before anything changes (DLV-014)
            return null;
        }

        private static Section? Find(GameState state, PendingBattle battle, int brigadeId, int index)
        {
            if (!battle.Involves(brigadeId)) return null;
            var sections = state.Brigades.Single(b => b.Id == brigadeId).Sections;
            return index >= 0 && index < sections.Count ? sections[index] : null;
        }

        public void Apply(GameState state)
        {
            // TRN-031, BIN-018: every Brigade in the battle has fought, reinforcements included.
            var battle = state.Battles.Single(b => b.AttackerId == AttackerBrigadeId);
            foreach (var b in state.Brigades.Where(b => battle.Involves(b.Id)))
            {
                b.Fought(state.TurnNumber); // BOM-034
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
            // Before the removals, which shift the places.
            foreach (var gain in Gains)
                state.Brigades.Single(b => b.Id == gain.BrigadeId).Sections[gain.SectionIndex].Health += gain.Health;
            // Highest Section first, so a removal does not shift the places still to be damaged.
            foreach (var loss in Losses.OrderByDescending(l => l.SectionIndex).ThenBy(l => l.BrigadeId))
            {
                var brigade = state.Brigades.Single(b => b.Id == loss.BrigadeId);
                var section = brigade.Sections[loss.SectionIndex];
                if (loss.Health >= section.Health) state.RemoveSectionFromBrigade(brigade, loss.SectionIndex, wipedOut: true);
                else section.Health -= loss.Health;
            }
            // VIC-009: on top of the win or loss change (MOR-015).
            foreach (var escapes in Escaped.GroupBy(e => e.BrigadeId))
            {
                var brigade = state.Brigades.SingleOrDefault(b => b.Id == escapes.Key);
                if (brigade != null) state.ChangeMorale(brigade, -escapes.Count() * state.BattleRules!.EscapedMoraleLoss());
            }
            if (Outcome == BattleOutcome.AttackerWins) Advance(state, attacker, defender, vacated);
            // OFF-010, OFF-020: last, so that a Brigade wiped out above, in its retreat too, is handled as wiped out (OFF-014).
            // Permadeath under Iron Officers is not built (OFF-009).
            if (state.IronOfficers) return;
            foreach (var brigadeId in FallenOfficers)
            {
                var brigade = state.Brigades.SingleOrDefault(b => b.Id == brigadeId);
                if (brigade != null) state.WoundOfficer(brigade);
            }
        }

        private static void Advance(GameState state, Brigade attacker, Brigade defender, HexCoord vacated)
        {
            // TRN-013, TRN-014: a defender that survived its losses retreats, away from the hex the attack came from.
            if (state.Brigades.Contains(defender)) Retreat.AfterDefeat(state, defender, attacker.Position);
            // TRN-011: no SP. An ST is then captured as usual (TRN-009); an HQ is not (TRN-009).
            if (state.Brigades.Contains(attacker)) attacker.Position = vacated;
        }

        public Dictionary<string, object?> ToJson()
        {
            var json = new Dictionary<string, object?>
            {
                ["attacker"] = (long)AttackerBrigadeId,
                // An unknown outcome is rejected by Validate, so it is never logged.
                ["outcome"] = OutcomeNames[(int)Outcome],
                ["losses"] = Write(Losses),
            };
            // Written only when there are any, so earlier logs are unchanged.
            if (Escaped.Count > 0)
                json["escaped"] = Escaped.Select(e => (object?)new Dictionary<string, object?>
                {
                    ["brigade"] = (long)e.BrigadeId,
                    ["section"] = (long)e.SectionIndex,
                }).ToList();
            if (Gains.Count > 0) json["gains"] = Write(Gains);
            if (FallenOfficers.Count > 0)
                json["fallenOfficers"] = FallenOfficers.Select(id => (object?)new Dictionary<string, object?> { ["brigade"] = (long)id }).ToList();
            return CommandRegistry.WithIssuer(json, Issuer);
        }

        private static List<object?> Write(IEnumerable<SectionLoss> changes) => changes.Select(l => (object?)new Dictionary<string, object?>
        {
            ["brigade"] = (long)l.BrigadeId,
            ["section"] = (long)l.SectionIndex,
            ["health"] = (long)l.Health,
        }).ToList();

        public static BattleResultCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var outcome = json.TryGetValue("outcome", out var o) && o is string name ? Array.IndexOf(OutcomeNames, name) : -1;
            if (outcome < 0) throw new JsonException("Field 'outcome' must be one of " + string.Join(", ", OutcomeNames));
            if (!json.ContainsKey("losses")) throw new JsonException("Field 'losses' must be an array");
            var losses = Items(json, "losses").Select(l => new SectionLoss(Int(l, "brigade"), Int(l, "section"), Int(l, "health")));
            var escaped = Items(json, "escaped").Select(e => (Int(e, "brigade"), Int(e, "section")));
            var gains = Items(json, "gains").Select(g => new SectionLoss(Int(g, "brigade"), Int(g, "section"), Int(g, "health")));
            return new BattleResultCommand(CommandRegistry.OptionalIssuer(json), Int(json, "attacker"), (BattleOutcome)outcome, losses, escaped, gains,
                Items(json, "fallenOfficers").Select(f => Int(f, "brigade")));
        }

        // An absent field is an empty list.
        private static IEnumerable<Dictionary<string, object?>> Items(IReadOnlyDictionary<string, object?> json, string key)
        {
            if (!json.TryGetValue(key, out var v)) return new Dictionary<string, object?>[0];
            if (!(v is List<object?> list)) throw new JsonException("Field '" + key + "' must be an array");
            return list.Select(item => item as Dictionary<string, object?>
                ?? throw new JsonException("An entry of '" + key + "' must be a JSON object")).ToList();
        }

        private static int Int(IReadOnlyDictionary<string, object?> json, string key)
        {
            var v = CommandRegistry.RequireLong(json, key);
            if (v < int.MinValue || v > int.MaxValue) throw new JsonException("Field '" + key + "' out of range");
            return (int)v;
        }

        public bool Equals(BattleResultCommand? other) => other != null && other.Issuer == Issuer
            && other.AttackerBrigadeId == AttackerBrigadeId && other.Outcome == Outcome && other.Losses.SequenceEqual(Losses)
            && other.Escaped.SequenceEqual(Escaped) && other.Gains.SequenceEqual(Gains) && other.FallenOfficers.SequenceEqual(FallenOfficers);
        public override bool Equals(object? obj) => Equals(obj as BattleResultCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId, Outcome, Losses.Count);
    }
}
