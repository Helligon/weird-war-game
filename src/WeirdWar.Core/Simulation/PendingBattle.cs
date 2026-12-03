namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// How a pending battle is to be settled (BIN-004, BIN-005): not yet chosen, auto-resolve offered and awaiting the attacker,
    /// to be fought, or auto-resolve agreed by both. The last two wait for the battle's result.
    /// </summary>
    public enum BattleMode { Undecided, AutoResolveOffered, Fight, AutoResolve }

    /// <summary>
    /// A battle that has started and is waiting to be resolved (TRN-003, TRN-008, TRN-036, DEC-103, DEC-141). It names the attacker
    /// and the defender, both still on their own hexes, and carries no outcome: nothing resolves a battle yet. It also keeps
    /// each Brigade's supply state as it was when the battle started (BIN-002). It is part of the state hash (TEC-008).
    /// </summary>
    public sealed class PendingBattle
    {
        public PendingBattle(int attackerId, int defenderId, SupplyState attackerSupply, SupplyState defenderSupply)
        { AttackerId = attackerId; DefenderId = defenderId; AttackerSupply = attackerSupply; DefenderSupply = defenderSupply; }

        public int AttackerId { get; }
        public int DefenderId { get; }
        /// <summary>Fixed at the start (BIN-002): later changes to SP or Sections do not change it.</summary>
        public SupplyState AttackerSupply { get; }
        /// <summary>Fixed at the start (BIN-002).</summary>
        public SupplyState DefenderSupply { get; }

        /// <summary>The defender's choice and the attacker's answer to it (BIN-004, BIN-005).</summary>
        public BattleMode Mode { get; internal set; }

        /// <summary>True once the defender has offered auto-resolve: <see cref="Mode"/> alone loses that when the attacker insists (FOW-016).</summary>
        internal bool AutoResolveOffered { get; set; }

        /// <summary>True once the attacker has named reinforcements or declined (BIN-010). It is the last battle choice.</summary>
        public bool AttackerReinforcementSettled { get; internal set; }
        /// <summary>The Brigade that joined the attacker (BIN-010), or null for none.</summary>
        public int? AttackerReinforcementId { get; internal set; }
        /// <summary>Fixed when the Brigade joins (BIN-002).</summary>
        public SupplyState? AttackerReinforcementSupply { get; internal set; }
        /// <summary>True once the defender has named reinforcements or declined (BIN-009).</summary>
        public bool DefenderReinforcementSettled { get; internal set; }
        /// <summary>The Brigade that joined the defender (BIN-009), or null for none.</summary>
        public int? DefenderReinforcementId { get; internal set; }
        /// <summary>Fixed when the Brigade joins (BIN-002).</summary>
        public SupplyState? DefenderReinforcementSupply { get; internal set; }

        /// <summary>True when the Brigade is in this battle, on either side, reinforcements included.</summary>
        public bool Involves(int brigadeId) => AttackerId == brigadeId || DefenderId == brigadeId
            || AttackerReinforcementId == brigadeId || DefenderReinforcementId == brigadeId;
    }
}
