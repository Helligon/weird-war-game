using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The real-time battle of a pending campaign battle whose defender chose to fight (BIN-001). The attacker is the first
    /// side and the defender the second. Reinforcing Brigades are not placed here. Building it changes nothing (DLV-013).
    /// </summary>
    public sealed class CampaignBattle
    {
        private CampaignBattle(BattleSetup setup, ulong seed, int aiSide)
        {
            Setup = setup;
            Seed = seed;
            AiSide = aiSide;
        }

        public BattleSetup Setup { get; }

        /// <summary>Seeds the map and the battle. It follows from the game's seed, turn and attacker (MUL-015).</summary>
        public ulong Seed { get; }

        /// <summary>The side the AI commands, as an index into the setup's sides (AIO-008).</summary>
        public int AiSide { get; }

        /// <summary>The first side is the attacker (AIO-008).</summary>
        public bool AiAttacking => AiSide == 0;

        /// <param name="playerFaction">The side the player commands; the AI takes the other.</param>
        public static CampaignBattle From(GameState state, int attackerBrigadeId, string playerFaction, BattleMapPieces pieces)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (pieces == null) throw new ArgumentNullException(nameof(pieces));
            var pending = state.Battles.FirstOrDefault(b => b.AttackerId == attackerBrigadeId);
            if (pending == null || pending.Mode != BattleMode.Fight)
                throw new InvalidOperationException("There is no pending battle to fight attacked by Brigade " + attackerBrigadeId + " (BIN-005).");
            var attacker = state.Brigades.First(b => b.Id == pending.AttackerId);
            var defender = state.Brigades.First(b => b.Id == pending.DefenderId);
            var playerSide = playerFaction == attacker.Faction ? 0 : playerFaction == defender.Faction ? 1
                : throw new ArgumentException("That Faction is not in the battle.", nameof(playerFaction));

            var seed = new SeededRandom(new SeededRandom(state.Seed).NextUInt64()
                ^ ((ulong)state.TurnNumber << 32 | (uint)attackerBrigadeId)).NextUInt64();
            var hex = defender.Position;
            // TRN-010: the map of whatever is on the defender's hex (BMP-001, BMP-002, CRD-028).
            var map = pieces.Generate(state.Map!.TerrainAt(hex), seed,
                state.Locations.FirstOrDefault(l => l.Position == hex)?.Type, state.HasTrenches(hex));
            // Defence only: the morale part of the bonus is not applied here (HIE-014, MAP-030).
            var bonus = new DefenderBonus(0, state.DefenderBonusRules.For(state, pending, defender.Id).DefencePoints);

            SideSetup Side(int side, Brigade brigade, SupplyState supply, DefenderBonus defenderBonus)
            {
                // DEP-001: the default layout, one place for each Section and one for the Officer.
                var places = map.DefaultDeployment(side, brigade.Sections.Count + 1);
                var facing = Facing(map.SideEdges[side]);
                var sections = brigade.Sections.Select((s, i) => new SectionSetup(s.TypeId, s.Health, places[i], facing));
                return new SideSetup(brigade.Faction, new[]
                {
                    // MOR-004; supply as fixed at the start (BIN-002), applied to morale by the battle (MOR-019).
                    new BrigadeSetup(sections, new BattleOfficerSetup(brigade.OfficerId, places[brigade.Sections.Count], facing),
                        defenderBonus, state.MoraleOf(brigade), supply),
                }, side == playerSide);
            }

            var setup = new BattleSetup(Side(0, attacker, pending.AttackerSupply, default),
                Side(1, defender, pending.DefenderSupply, bonus), map);
            return new CampaignBattle(setup, seed, 1 - playerSide);
        }

        // Towards the far side from its own edge.
        private static FixedAngle Facing(BattleEdge edge) => FixedAngle.FromDegrees(
            edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90 : edge == BattleEdge.East ? 180 : 270);
    }
}
