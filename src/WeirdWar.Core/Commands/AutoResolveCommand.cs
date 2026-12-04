using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Settles the pending battle by auto-resolve once both sides have agreed and every choice is made (BIN-004, BIN-005); either
    /// Faction in the battle may send it. The result is applied exactly as <see cref="BattleResultCommand"/> applies a typed one
    /// (BIN-019), so a losing defender retreats and a losing attacker stays (BIN-025, TRN-013, TRN-015).
    /// </summary>
    public sealed class AutoResolveCommand : IBattleResponseCommand, IEquatable<AutoResolveCommand>
    {
        public const string TypeName = "autoResolve";

        public AutoResolveCommand(string? faction, int attackerBrigadeId)
        {
            Issuer = faction ?? "";
            AttackerBrigadeId = attackerBrigadeId;
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        /// <summary>The attacking Brigade of the battle.</summary>
        public int AttackerBrigadeId { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null) return "There is no campaign to fight in";
            var battle = state.BattleSeenBy(Issuer, AttackerBrigadeId); // BIN-017, FOW-016, FOW-021
            if (battle == null) return "There is no pending battle attacked by Brigade " + AttackerBrigadeId;
            if (battle.Mode != BattleMode.AutoResolve) return "Both sides have not agreed to auto-resolve (BIN-004)";
            if (!battle.AttackerReinforcementSettled) return "The battle choices are not complete (BIN-005)";
            _ = state.AutoResolve; // a missing or bad value fails here, before anything changes (DLV-014)
            return null;
        }

        public void Apply(GameState state)
        {
            var battle = state.Battles.Single(b => b.AttackerId == AttackerBrigadeId);
            var inputs = state.AutoResolve;
            Brigade[] Present(params int?[] ids) => ids.Where(id => id != null).Select(id => state.Brigades.Single(b => b.Id == id)).ToArray();
            var attackers = Present(battle.AttackerId, battle.AttackerReinforcementId);
            var defenders = Present(battle.DefenderId, battle.DefenderReinforcementId);

            var result = inputs.Rules.Resolve(
                attackers.Select(b => inputs.Input(state, battle, b)).ToList(),
                defenders.Select(b => inputs.Input(state, battle, b)).ToList(),
                state.Random);
            var outcome = result.Outcome == AutoResolveOutcome.FirstWins ? BattleOutcome.AttackerWins
                : result.Outcome == AutoResolveOutcome.SecondWins ? BattleOutcome.DefenderWins
                : BattleOutcome.Draw;

            var summary = new List<AutoResolveSummaryBrigade>();
            var losses = new List<SectionLoss>();
            void Report(Brigade[] side, bool attacking, IReadOnlyList<int> health, IReadOnlyList<bool> routed)
            {
                var at = 0;
                foreach (var brigade in side)
                {
                    var sections = new List<AutoResolveSection>();
                    for (var i = 0; i < brigade.Sections.Count; i++, at++)
                    {
                        var section = brigade.Sections[i];
                        var lost = section.Health - health[at];
                        sections.Add(new AutoResolveSection(i, section.TypeId, lost, health[at] == 0, routed[at]));
                        if (lost > 0) losses.Add(new SectionLoss(brigade.Id, i, lost));
                    }
                    summary.Add(new AutoResolveSummaryBrigade(brigade.Id, brigade.Faction,
                        ScreenText.Label(brigade.Number, state.BrigadeTitles!.TitleOf(brigade)), attacking,
                        brigade.Id != battle.AttackerId && brigade.Id != battle.DefenderId, sections));
                }
            }
            Report(attackers, true, result.FirstHealth, result.FirstRouted);
            Report(defenders, false, result.SecondHealth, result.SecondRouted);

            new BattleResultCommand(Issuer, AttackerBrigadeId, outcome, losses).Apply(state);
            // VIC-009: on top of the win or loss change (MOR-015). A routed Section destroyed later did not escape.
            foreach (var reported in summary)
            {
                var brigade = state.Brigades.SingleOrDefault(b => b.Id == reported.BrigadeId);
                var escaped = reported.Sections.Count(s => s.Routed && !s.Destroyed);
                if (brigade != null) state.ChangeMorale(brigade, -escaped * inputs.RoutedMoraleLoss);
            }
            // Set after the result, which ends the battle and so clears any earlier summary.
            state.LastAutoResolve = new AutoResolveSummary(AttackerBrigadeId, outcome, result.Rounds, summary);
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(
            new Dictionary<string, object?> { ["attacker"] = (long)AttackerBrigadeId }, Issuer);

        public static AutoResolveCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var attacker = CommandRegistry.RequireLong(json, "attacker");
            if (attacker < int.MinValue || attacker > int.MaxValue) throw new JsonException("Field 'attacker' out of range");
            return new AutoResolveCommand(CommandRegistry.OptionalIssuer(json), (int)attacker);
        }

        public bool Equals(AutoResolveCommand? other) => other != null && other.Issuer == Issuer && other.AttackerBrigadeId == AttackerBrigadeId;
        public override bool Equals(object? obj) => Equals(obj as AutoResolveCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, AttackerBrigadeId);
    }
}
