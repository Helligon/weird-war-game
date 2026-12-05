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
    /// side and the defender the second. Reinforcing Brigades are not placed here. Building it changes nothing (DLV-013).
    /// </summary>
    public sealed class CampaignBattle
    {
        private readonly int[] _brigadeIds; // in side order

        private CampaignBattle(BattleSetup setup, ulong seed, int aiSide, int[] brigadeIds)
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
            // Defence only: the morale part of the bonus is not applied here (HIE-014, MAP-030).
            var bonus = new DefenderBonus(0, state.DefenderBonusRules.For(state, pending, defender.Id).DefencePoints);

            SideSetup Side(int side, Brigade brigade, SupplyState supply, DefenderBonus defenderBonus)
            {
                // One place for each Section and one for the Officer. An Overextended Brigade is put in a pattern drawn from
                // the battle seed (DEP-002, DEP-003, BMP-003); any other starts in the default layout (DEP-001).
                var count = brigade.Sections.Count + 1;
                var places = supply == SupplyState.Overextended
                    ? pieces.PatternPlaces(map, side, pieces.ChoosePattern(terrain, trenched, side, seed), count, seed)
                    : map.DefaultDeployment(side, count);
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
            return new CampaignBattle(setup, seed, 1 - playerSide, new[] { attacker.Id, defender.Id });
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
            for (var side = 0; side < _brigadeIds.Length; side++)
            {
                var sections = battle.Sides[side].Brigades[0].Sections;
                for (var i = 0; i < sections.Count; i++)
                {
                    var section = sections[i];
                    var up = section.HasEscaped ? 0 : Fixed.One.Raw / 2;
                    var end = (int)((section.Health.Raw + up) / Fixed.One.Raw);
                    if (end == 0 && !section.IsDestroyed) end = 1;
                    var change = end - Setup.Sides[side].Brigades[0].Sections[i].Health;
                    if (change < 0) losses.Add(new SectionLoss(_brigadeIds[side], i, -change));
                    if (change > 0) gains.Add(new SectionLoss(_brigadeIds[side], i, change));
                    if (section.HasEscaped && !section.IsDestroyed) escaped.Add((_brigadeIds[side], i));
                }
            }
            var outcome = report.Winner == BattleWinner.First ? BattleOutcome.AttackerWins
                : report.Winner == BattleWinner.Second ? BattleOutcome.DefenderWins
                : BattleOutcome.Draw;
            return new BattleResultCommand(faction, _brigadeIds[0], outcome, losses, escaped, gains);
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
