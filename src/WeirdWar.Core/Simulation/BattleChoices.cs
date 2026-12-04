using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>Where a pending battle stands, in the order its choices are made (BIN-004, BIN-005, BIN-009, BIN-010).</summary>
    public enum BattleStep { DefenderChoice, DefenderReinforcement, AnswerOffer, AttackerReinforcement, AwaitingResult, AwaitingAutoResolve }

    /// <summary>A hex the defender may pick to retreat to, and the command for it (TRN-017, TRN-019).</summary>
    public sealed class RetreatOption
    {
        internal RetreatOption(HexCoord hex, RetreatCommand command) { Hex = hex; Command = command; }
        public HexCoord Hex { get; }
        public RetreatCommand Command { get; }
    }

    /// <summary>One of the choosing side's own Brigades that may join, and the command for it (BIN-009, BIN-010).</summary>
    public sealed class ReinforcementOption
    {
        internal ReinforcementOption(int brigadeId, ReinforceCommand command) { BrigadeId = brigadeId; Command = command; }
        public int BrigadeId { get; }
        public ReinforceCommand Command { get; }
    }

    /// <summary>
    /// The choice the pending battle waits for, and what may be picked. Only the options of the step are filled in. Only the
    /// choosing Faction's own Brigades are named.
    /// </summary>
    public sealed class BattleChoice
    {
        internal BattleChoice(BattleStep step, string? faction) { Step = step; Faction = faction; }
        public BattleStep Step { get; }
        /// <summary>Who must choose; null while only the result or the auto-resolve is awaited, which either side may send (BIN-017).</summary>
        public string? Faction { get; }
        /// <summary>The command for Fight (BIN-005), in <see cref="BattleStep.DefenderChoice"/> only.</summary>
        public ChooseBattleCommand? Fight { get; internal set; }
        /// <summary>The command for Offer auto-resolve (BIN-005), in <see cref="BattleStep.DefenderChoice"/> only.</summary>
        public ChooseBattleCommand? OfferAutoResolve { get; internal set; }
        /// <summary>The attacker's two answers (BIN-004), in <see cref="BattleStep.AnswerOffer"/> only.</summary>
        public AnswerAutoResolveCommand? Accept { get; internal set; }
        public AnswerAutoResolveCommand? Insist { get; internal set; }
        /// <summary>The command that settles an agreed battle, in <see cref="BattleStep.AwaitingAutoResolve"/> only.</summary>
        public AutoResolveCommand? Resolve { get; internal set; }
        public IReadOnlyList<RetreatOption> Retreats { get; internal set; } = Array.Empty<RetreatOption>();
        /// <summary>Why the defender cannot retreat, when it must choose and <see cref="Retreats"/> is empty.</summary>
        public string? RetreatRefusal { get; internal set; }
        public IReadOnlyList<ReinforcementOption> Reinforcements { get; internal set; } = Array.Empty<ReinforcementOption>();
        /// <summary>The command for naming no reinforcement, in the two reinforcement steps only.</summary>
        public ReinforceCommand? Decline { get; internal set; }
    }

    /// <summary>One Brigade in a battle that awaits its result, with every Section it has.</summary>
    public sealed class BattleBrigade
    {
        internal BattleBrigade(Brigade brigade, string label, bool attacking, bool reinforcing)
        {
            BrigadeId = brigade.Id; Faction = brigade.Faction; Label = label; Attacking = attacking; Reinforcing = reinforcing;
            Sections = brigade.Sections.Select(s => (s.TypeId, s.Health)).ToList();
        }
        public int BrigadeId { get; }
        public string Faction { get; }
        /// <summary>Its label as its own side sees it (SCR-020).</summary>
        public string Label { get; }
        public bool Attacking { get; }
        public bool Reinforcing { get; }
        /// <summary>In Section order, so an index here is the one a <see cref="SectionLoss"/> names.</summary>
        public IReadOnlyList<(string TypeId, int Health)> Sections { get; }
    }

    /// <summary>
    /// What the result of the pending battle is entered against: both sides in full, fog or not, as the result form is
    /// looked at by both players together (SCR-007, DEC-159, an exception to FOW-016). Never part of a Faction's view.
    /// </summary>
    public sealed class BattleResultQuery
    {
        internal BattleResultQuery(int attackerBrigadeId, IReadOnlyList<BattleBrigade> brigades)
        { AttackerBrigadeId = attackerBrigadeId; Brigades = brigades; }
        public int AttackerBrigadeId { get; }
        /// <summary>The attacker, its reinforcement, the defender, its reinforcement; those not there are left out.</summary>
        public IReadOnlyList<BattleBrigade> Brigades { get; }
    }

    /// <summary>
    /// The pending battle's next choice (SCR-007, SCR-001). Options are judged by the commands' own checks, so the rules live
    /// in one place. A query: it changes nothing and draws nothing (DLV-013, TEC-008).
    /// </summary>
    public static class BattleChoices
    {
        /// <summary>The choice awaited, or null when no battle is pending.</summary>
        public static BattleChoice? Next(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var battle = state.Battles.FirstOrDefault();
            if (battle == null) return null;
            var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
            var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
            if (battle.Mode == BattleMode.Undecided) return Defending(state, defender, attacker);
            if (!battle.DefenderReinforcementSettled) return Naming(state, BattleStep.DefenderReinforcement, defender.Faction, attacker.Id);
            if (battle.Mode == BattleMode.AutoResolveOffered) return new BattleChoice(BattleStep.AnswerOffer, attacker.Faction)
                {
                    Accept = new AnswerAutoResolveCommand(attacker.Faction, attacker.Id, true),
                    Insist = new AnswerAutoResolveCommand(attacker.Faction, attacker.Id, false),
                };
            if (!battle.AttackerReinforcementSettled) return Naming(state, BattleStep.AttackerReinforcement, attacker.Faction, attacker.Id);
            if (battle.Mode == BattleMode.AutoResolve)
                return new BattleChoice(BattleStep.AwaitingAutoResolve, null)
                {
                    Resolve = new AutoResolveCommand(state.ActiveFaction, attacker.Id),
                };
            return new BattleChoice(BattleStep.AwaitingResult, null);
        }

        /// <summary>The battle awaiting its result (BIN-017), or null while there is none.</summary>
        public static BattleResultQuery? Result(GameState state)
        {
            if (Next(state)?.Step != BattleStep.AwaitingResult) return null;
            var battle = state.Battles[0];
            var brigades = new List<BattleBrigade>();
            void Add(int? id, bool attacking, bool reinforcing)
            {
                var b = state.Brigades.FirstOrDefault(x => x.Id == id);
                if (b != null)
                    brigades.Add(new BattleBrigade(b, ScreenText.Label(b.Number, state.BrigadeTitles!.TitleOf(b)), attacking, reinforcing));
            }
            Add(battle.AttackerId, true, false);
            Add(battle.AttackerReinforcementId, true, true);
            Add(battle.DefenderId, false, false);
            Add(battle.DefenderReinforcementId, false, true);
            return new BattleResultQuery(battle.AttackerId, brigades);
        }

        private static BattleChoice Defending(GameState state, Brigade defender, Brigade attacker)
        {
            var faction = defender.Faction;
            var retreats = defender.Position.Neighbours()
                .Select(hex => new RetreatOption(hex, new RetreatCommand(faction, attacker.Id, hex)))
                .Where(o => Accepts(state, o.Command))
                .ToList();
            var choice = new BattleChoice(BattleStep.DefenderChoice, faction)
            {
                Fight = new ChooseBattleCommand(faction, attacker.Id, DefenderChoice.Fight),
                OfferAutoResolve = new ChooseBattleCommand(faction, attacker.Id, DefenderChoice.OfferAutoResolve),
                Retreats = retreats,
            };
            if (retreats.Count == 0)
            {
                var usable = Retreat.UsableHexes(state, defender, attacker.Position);
                choice.RetreatRefusal = usable.Count == 0
                    ? "There is no hex to retreat to (TRN-017)"
                    : new RetreatCommand(faction, attacker.Id, usable[0]).Validate(state);
            }
            return choice;
        }

        private static BattleChoice Naming(GameState state, BattleStep step, string faction, int attackerId)
            => new BattleChoice(step, faction)
            {
                Reinforcements = state.Brigades.Where(b => b.Faction == faction)
                    .Select(b => new ReinforcementOption(b.Id, new ReinforceCommand(faction, attackerId, b.Id)))
                    .Where(o => Accepts(state, o.Command))
                    .ToList(),
                Decline = new ReinforceCommand(faction, attackerId, null),
            };

        private static bool Accepts(GameState state, ICommand command) => (state.CheckTurn(command) ?? command.Validate(state)) == null;
    }
}
