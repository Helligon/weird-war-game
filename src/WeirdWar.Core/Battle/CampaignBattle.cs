using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The real-time battle of a pending campaign battle whose defender chose to fight (BIN-001). The attacker is the first
    /// side and the defender the second. A named reinforcing Brigade is its side's reinforcement (DEP-004). Building it changes
    /// nothing (DLV-013).
    /// </summary>
    public sealed class CampaignBattle
    {
        private readonly int[][] _brigadeIds; // by side: its own Brigade, then any reinforcement

        private CampaignBattle(BattleSetup setup, ulong seed, int aiSide, int[][] brigadeIds)
        {
            _brigadeIds = brigadeIds;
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
            // DEP-007: the attacker's edge faces the hex it attacked from, which it still stands on (TRN-008).
            var terrain = state.Map!.TerrainAt(hex);
            var trenched = state.HasTrenches(hex);
            // TRN-010: the map of whatever is on the defender's hex (BMP-001, BMP-002, CRD-028).
            var map = pieces.Generate(terrain, seed,
                state.Locations.FirstOrDefault(l => l.Position == hex)?.Type, trenched,
                EdgeTowards(hex, attacker.Position));
            // Morale and defence, as auto-resolve gives them (MAP-030, BIN-022, DEC-169).
            var bonus = state.DefenderBonusRules.For(state, pending, defender.Id);

            // DEP-004, DEP-005: the one Brigade each side may have named (BIN-009, BIN-010).
            var attackerLate = state.Brigades.FirstOrDefault(b => b.Id == pending.AttackerReinforcementId);
            var defenderLate = state.Brigades.FirstOrDefault(b => b.Id == pending.DefenderReinforcementId);

            // DEP-006, DEP-007: on the edge nearest its campaign direction from the battle hex, facing across. It chooses
            // nothing, gets no pattern and no defender bonus.
            BrigadeSetup? Late(Brigade? brigade, SupplyState? supply)
            {
                if (brigade == null) return null;
                var edge = EdgeTowards(hex, brigade.Position);
                var places = map.EdgePlaces(edge, brigade.Sections.Count + 1);
                return Entering(brigade, places, Facing(edge), supply!.Value, default);
            }

            BrigadeSetup Entering(Brigade brigade, IReadOnlyList<FixedVector2> places, FixedAngle facing, SupplyState supply,
                DefenderBonus defenderBonus) =>
                // MOR-004; supply as fixed at the start (BIN-002), applied to morale by the battle (MOR-019).
                new BrigadeSetup(brigade.Sections.Select((s, i) => new SectionSetup(s.TypeId, s.Health, places[i], facing)),
                    new BattleOfficerSetup(brigade.OfficerId, places[brigade.Sections.Count], facing),
                    defenderBonus, state.MoraleOf(brigade), supply);

            SideSetup Side(int side, Brigade brigade, SupplyState supply, DefenderBonus defenderBonus, BrigadeSetup? late)
            {
                // One place for each Section and one for the Officer. An Overextended Brigade is put in a pattern drawn from
                // the battle seed (DEP-002, DEP-003, BMP-003); any other starts in the default layout (DEP-001).
                var count = brigade.Sections.Count + 1;
                var places = supply == SupplyState.Overextended
                    ? pieces.PatternPlaces(map, side, pieces.ChoosePattern(terrain, trenched, side, seed), count, seed)
                    : map.DefaultDeployment(side, count);
                return new SideSetup(brigade.Faction,
                    new[] { Entering(brigade, places, Facing(map.SideEdges[side]), supply, defenderBonus) },
                    side == playerSide, late);
            }

            var setup = new BattleSetup(
                Side(0, attacker, pending.AttackerSupply, default, Late(attackerLate, pending.AttackerReinforcementSupply)),
                Side(1, defender, pending.DefenderSupply, bonus, Late(defenderLate, pending.DefenderReinforcementSupply)), map);
            int[] Ids(Brigade own, Brigade? late) => late == null ? new[] { own.Id } : new[] { own.Id, late.Id };
            return new CampaignBattle(setup, seed, 1 - playerSide,
                new[] { Ids(attacker, attackerLate), Ids(defender, defenderLate) });
        }

        /// <summary>
        /// The command that applies how this battle ended to the campaign, so that the campaign log needs no battle log (CMP-014).
        /// Each Section carries back the health it ends with, rounded to the nearest point, at least 1 while it survives. An escaped
        /// Section is rounded down instead, so that rounding never heals it; its cap is already whole (VIC-003).
        /// </summary>
        /// <param name="faction">The Faction sending it, one of the two sides (BIN-017).</param>
        /// <param name="battle">The ended battle that was started from <see cref="Setup"/>.</param>
        public BattleResultCommand Result(string faction, BattleState battle)
        {
            if (battle == null) throw new ArgumentNullException(nameof(battle));
            var report = battle.Report ?? throw new InvalidOperationException("The battle has not ended.");
            var losses = new List<SectionLoss>();
            var gains = new List<SectionLoss>();
            var escaped = new List<(int, int)>();
            var fallen = new List<int>();
            // A reinforcement that never arrived is not in the battle's Brigades, so nothing of it changes.
            for (var side = 0; side < _brigadeIds.Length; side++)
                for (var brigade = 0; brigade < battle.Sides[side].Brigades.Count; brigade++)
                {
                    var id = _brigadeIds[side][brigade];
                    var entered = brigade == 0 ? Setup.Sides[side].Brigades[0] : Setup.Sides[side].Reinforcement!;
                    var sections = battle.Sides[side].Brigades[brigade].Sections;
                    // OFF-010; a Generic Officer is never wounded (OFF-022).
                    if (entered.Officer.OfficerId != Officer.Generic && battle.Sides[side].Brigades[brigade].Officer.IsDead) fallen.Add(id);
                    for (var i = 0; i < sections.Count; i++)
                    {
                        var section = sections[i];
                        var up = section.HasEscaped ? 0 : Fixed.One.Raw / 2;
                        var end = (int)((section.Health.Raw + up) / Fixed.One.Raw);
                        if (end == 0 && !section.IsDestroyed) end = 1;
                        var change = end - entered.Sections[i].Health;
                        if (change < 0) losses.Add(new SectionLoss(id, i, -change));
                        if (change > 0) gains.Add(new SectionLoss(id, i, change));
                        if (section.HasEscaped && !section.IsDestroyed) escaped.Add((id, i));
                    }
                }
            var outcome = report.Winner == BattleWinner.First ? BattleOutcome.AttackerWins
                : report.Winner == BattleWinner.Second ? BattleOutcome.DefenderWins
                : BattleOutcome.Draw;
            return new BattleResultCommand(faction, _brigadeIds[0][0], outcome, losses, escaped, gains, fallen);
        }

        // The map edge nearest the direction of a neighbouring hex. Hexes are flat-top (MAP-017): north and south are
        // straight, and the four diagonals lie nearer east or west.
        private static BattleEdge EdgeTowards(HexCoord hex, HexCoord neighbour) =>
            neighbour.Q > hex.Q ? BattleEdge.East
            : neighbour.Q < hex.Q ? BattleEdge.West
            : neighbour.R < hex.R ? BattleEdge.North : BattleEdge.South;

        // Towards the far side from its own edge.
        private static FixedAngle Facing(BattleEdge edge) => FixedAngle.FromDegrees(
            edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90 : edge == BattleEdge.East ? 180 : 270);
    }
}
