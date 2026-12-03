namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// A battle that has started and is waiting to be resolved (TRN-003, TRN-008, TRN-036, DEC-103). It names the attacker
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
    }
}
