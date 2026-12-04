using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using WeirdWar.Core.Commands;

namespace WeirdWar.Core.Simulation
{
    /// <summary>What one Section lost in an auto-resolve. The index is its place in its Brigade before the battle.</summary>
    public sealed class AutoResolveSection
    {
        internal AutoResolveSection(int index, string typeId, int healthLost, bool destroyed, bool routed)
        { Index = index; TypeId = typeId; HealthLost = healthLost; Destroyed = destroyed; Routed = routed; }
        public int Index { get; }
        public string TypeId { get; }
        public int HealthLost { get; }
        public bool Destroyed { get; }
        public bool Routed { get; }
    }

    /// <summary>One Brigade's part in the after-battle summary, kept even if it was wiped out.</summary>
    public sealed class AutoResolveSummaryBrigade
    {
        internal AutoResolveSummaryBrigade(int brigadeId, string faction, string label, bool attacking, bool reinforcing, IReadOnlyList<AutoResolveSection> sections)
        { BrigadeId = brigadeId; Faction = faction; Label = label; Attacking = attacking; Reinforcing = reinforcing; Sections = sections; }
        public int BrigadeId { get; }
        public string Faction { get; }
        /// <summary>Its label as its own side saw it (SCR-020).</summary>
        public string Label { get; }
        public bool Attacking { get; }
        public bool Reinforcing { get; }
        public IReadOnlyList<AutoResolveSection> Sections { get; }
    }

    /// <summary>The after-battle summary of an auto-resolve (BIN-023). Both sides in full, for the two Factions in the battle only.</summary>
    public sealed class AutoResolveSummary
    {
        internal AutoResolveSummary(int attackerBrigadeId, BattleOutcome outcome, int rounds, IReadOnlyList<AutoResolveSummaryBrigade> brigades)
        { AttackerBrigadeId = attackerBrigadeId; Outcome = outcome; Rounds = rounds; Brigades = brigades; }
        public int AttackerBrigadeId { get; }
        public BattleOutcome Outcome { get; }
        public int Rounds { get; }
        /// <summary>The attacker, its reinforcement, the defender, its reinforcement; those not there are left out.</summary>
        public IReadOnlyList<AutoResolveSummaryBrigade> Brigades { get; }

        /// <summary>
        /// The latest auto-resolve, if the Faction was in it; else null. There is no query for a pending battle's likely outcome
        /// (BIN-023). It changes nothing and draws nothing (DLV-013).
        /// </summary>
        public static AutoResolveSummary? For(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var last = state.LastAutoResolve;
            return last != null && last.Brigades.Any(b => b.Faction == faction) ? last : null;
        }

        /// <summary>For the state hash (TEC-008): ids and whole numbers only (TEC-019). Labels and type ids follow from the log.</summary>
        internal void AppendTo(StringBuilder sb)
        {
            string N(int v) => v.ToString(CultureInfo.InvariantCulture);
            sb.Append("autoresolve=").Append(N(AttackerBrigadeId)).Append(" outcome=").Append(Outcome.ToString()).Append(" rounds=").Append(N(Rounds));
            foreach (var b in Brigades)
                foreach (var s in b.Sections)
                    sb.Append(' ').Append(N(b.BrigadeId)).Append(':').Append(N(s.Index)).Append(':').Append(N(s.HealthLost))
                      .Append(s.Destroyed ? "d" : "").Append(s.Routed ? "r" : "");
            sb.Append('\n');
        }
    }

    /// <summary>
    /// The campaign's inputs to auto-resolve: each Brigade's base morale (MOR-004) with its supply state at the start of the battle
    /// (SUP-003, P-SUP-05, P-SUP-07), the defender bonus (BIN-022, P-MAP-08) and when reinforcements join (P-BIN-07).
    /// </summary>
    internal sealed class AutoResolveBattle
    {
        private readonly int _wellSuppliedBonus;
        private readonly int _overextendedPenalty;
        private readonly int _joinRound;
        private readonly DefenderBonusRules _defender;

        public AutoResolveBattle(ParameterTable parameters, SectionTypeTable types)
        {
            Rules = new AutoResolveRules(parameters, types);
            _defender = new DefenderBonusRules(parameters);
            _wellSuppliedBonus = parameters.GetInt("P-SUP-05");
            if (_wellSuppliedBonus < 0) throw new ParameterFormatException("P-SUP-05 must not be negative.");
            _overextendedPenalty = parameters.GetInt("P-SUP-07");
            if (_overextendedPenalty > 0) throw new ParameterFormatException("P-SUP-07 must not be above 0.");
            _joinRound = parameters.GetInt("P-BIN-07");
            if (_joinRound < 1 || _joinRound > parameters.GetInt("P-BIN-05"))
                throw new ParameterFormatException("P-BIN-07 must be from 1 to P-BIN-05.");
            RoutedMoraleLoss = parameters.GetInt("P-VIC-03");
            if (RoutedMoraleLoss < 0) throw new ParameterFormatException("P-VIC-03 must not be negative.");
        }

        public AutoResolveRules Rules { get; }

        /// <summary>Base morale a Brigade loses for each of its Sections that routed and escaped (VIC-009, P-VIC-03).</summary>
        public int RoutedMoraleLoss { get; }

        /// <summary>One Brigade as it goes into the battle. Its base morale is not changed.</summary>
        public AutoResolveBrigade Input(GameState state, PendingBattle battle, Brigade brigade)
        {
            var supply = brigade.Id == battle.AttackerId ? battle.AttackerSupply
                : brigade.Id == battle.DefenderId ? battle.DefenderSupply
                : brigade.Id == battle.AttackerReinforcementId ? battle.AttackerReinforcementSupply!.Value
                : battle.DefenderReinforcementSupply!.Value;
            var bonus = _defender.For(state, battle, brigade.Id);
            var morale = state.MoraleOf(brigade) + bonus.MoralePoints
                + (supply == SupplyState.WellSupplied ? _wellSuppliedBonus : supply == SupplyState.Overextended ? _overextendedPenalty : 0);
            var reinforcing = brigade.Id != battle.AttackerId && brigade.Id != battle.DefenderId;
            return new AutoResolveBrigade(brigade.Sections, Math.Max(0, Math.Min(BattleRules.MaxMorale, morale)),
                bonus.Defence, reinforcing ? _joinRound : 1);
        }
    }
}
