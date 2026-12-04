using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Fog of war queries (FOW-004, FOW-005, FOW-006, FOW-007). Read-only: it changes no state and nothing here is hashed (MUL-014, TEC-008).
    /// Built once at game start from the Section type data.
    /// </summary>
    public sealed class FogOfWar
    {
        private readonly SectionTypeTable _types;

        public FogOfWar(SectionTypeTable sectionTypes)
        {
            _types = sectionTypes ?? throw new ArgumentNullException(nameof(sectionTypes));
        }

        /// <summary>
        /// A Brigade's sight in hexes: the best <see cref="SectionType.Sight"/> among its current Sections (FOW-006).
        /// Returns 0 for a Brigade with no Sections. That case cannot happen in play, because BRG-023 disbands an empty Brigade.
        /// </summary>
        public int BrigadeSight(Brigade brigade)
        {
            if (brigade == null) throw new ArgumentNullException(nameof(brigade));
            return brigade.Sections.Select(s => _types.Get(s.TypeId).Sight).DefaultIfEmpty(0).Max();
        }

        /// <summary>
        /// The on-map hexes a Faction can see (FOW-004, FOW-006, FOW-007), each once, sorted by (Q, R). Sources are its own
        /// Brigades (their sight, centred on the Brigade) and the locations it owns (P-FOW-03, centred on the location).
        /// Sight is plain hex distance: terrain does not block it. Other Factions' sources add nothing (FOW-003).
        /// The Faction's own Recon reveals (FOW-005) add the chosen hex and its neighbours while they last.
        /// Derived from the state on every call; it changes nothing and stores nothing (MUL-014, TEC-008).
        /// </summary>
        public IReadOnlyList<HexCoord> VisibleHexes(GameState state, string faction)
        {
            var seen = new HashSet<HexCoord>(SightHexes(state, faction));
            // FOW-005, FOW-008: the hexes of the Faction's own Recon reveals count as in view while they last. (the same set, so a Brigade there shows as for any in-view hex).
            foreach (var r in state.ReconReveals)
                if (r.Faction == faction) AddArea(state.Map!, seen, r.Centre, 1);
            var result = seen.ToList();
            result.Sort((a, b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R));
            return result;
        }

        /// <summary>
        /// The hexes in a Faction's own sight only (FOW-004, FOW-006, FOW-007): <see cref="VisibleHexes"/> without Recon reveals.
        /// What the Faction remembers (FOW-009) comes from <see cref="VisibleHexes"/>, so a reveal is kept after it ends (FOW-008, DEC-130).
        /// </summary>
        internal IReadOnlyList<HexCoord> SightHexes(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (faction == null) throw new ArgumentNullException(nameof(faction));
            var map = state.Map;
            var locationSight = state.LocationSight;
            var seen = new HashSet<HexCoord>();
            if (map == null || locationSight == null) return new List<HexCoord>();
            foreach (var b in state.Brigades)
                if (b.Faction == faction) AddArea(map, seen, b.Position, BrigadeSight(b));
            foreach (var l in state.Locations)
                if (l.Owner == faction) AddArea(map, seen, l.Position, locationSight.RadiusOf(l));
            var result = seen.ToList();
            result.Sort((a, b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R));
            return result;
        }

        /// <summary>
        /// CRD-028: the trenches a Faction sees now: those on a hex it can see (<paramref name="visible"/>) or in its territory
        /// (MAP-016, MAP-027), which never takes a bridge hex (MAP-059). Trenches have no owner, so every Faction is treated alike.
        /// Sorted as <see cref="GameState.Trenches"/>.
        /// </summary>
        internal IEnumerable<HexCoord> TrenchesInView(GameState state, string faction, HashSet<HexCoord> visible)
        {
            if (state.Trenches.Count == 0) return Enumerable.Empty<HexCoord>();
            var territory = new HashSet<HexCoord>(state.Territory!.HexesOf(state, faction));
            return state.Trenches.Where(h => visible.Contains(h) || territory.Contains(h));
        }

        /// <summary>
        /// The campaign map as one Faction may see it (FOW-001): all terrain (FOW-002), only the locations it has a record of
        /// (FOW-003, FOW-009, FOW-010), only the trenches it sees or remembers (CRD-028), its own Brigades in full, enemy Brigades as spotted or identified (FOW-012, FOW-017, FOW-019), its own reserve, CP, upkeep projection and hand, and the pending battles it is in (FOW-016).
        /// A query: it changes nothing (MUL-014). The result is a copy and holds no reference into the state.
        /// </summary>
        public FactionView ViewFor(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (faction == null) throw new ArgumentNullException(nameof(faction));
            var map = state.Map ?? throw new InvalidOperationException("The game has no map");
            var self = state.Factions.Single(f => f.Id == faction);
            var visible = new HashSet<HexCoord>(VisibleHexes(state, faction));

            var terrain = TerrainOf(map);

            var locations = new List<ViewLocation>();
            foreach (var l in state.Locations)
            {
                if (visible.Contains(l.Position)) locations.Add(Current(state, l));
                else if (self.KnownLocations.TryGetValue(l.Id, out var k)) locations.Add(new ViewLocation(l.Id, l.Position, k.Owner, k.Type, false, null, null));
            }

            var seenTrenches = new HashSet<HexCoord>(TrenchesInView(state, faction, visible));
            seenTrenches.UnionWith(self.KnownTrenches);
            var trenches = state.Trenches.Where(seenTrenches.Contains).ToList();

            var own = state.Brigades.Where(b => b.Faction == faction)
                .Select(b => new ViewOwnBrigade(b.Id, b.Number, b.SP, b.Position, b.Sections.Select(s => new ViewSection(s.TypeId, s.Health)).ToList(), state.Supply!.StateOf(b)))
                .ToList();
            var enemy = new List<ViewEnemyBrigade>();
            // FOW-019: identified Brigades stay listed with their last-seen values even if they no longer exist (a disband out of
            // sight must not show), so the ids come from the viewer's record as well as from the state.
            var ids = state.Brigades.Where(b => b.Faction != faction).Select(b => b.Id).Union(self.IdentifiedBrigades.Keys).Union(self.EnemyLabels.Keys).OrderBy(i => i);
            foreach (var id in ids)
            {
                var b = state.Brigades.FirstOrDefault(x => x.Id == id);
                var inView = b != null && visible.Contains(b.Position);
                var inRange = b != null && IsIdentified(state, faction, b);
                var known = self.IdentifiedBrigades.TryGetValue(id, out var kept);
                if (!inView && !self.EnemyLabels.ContainsKey(id)) continue; // FOW-003: never seen, not listed
                var label = self.EnemyLabels[id];
                // FOW-020: out of view it stays at the hex where it was last seen, until that hex is seen empty (DEC-132: then no hex).
                HexCoord? at = inView ? b!.Position : self.LastKnownHexes.TryGetValue(id, out var lk) ? lk : (HexCoord?)null;
                if (inRange) kept = b!.Sections.Select(s => new ViewSection(s.TypeId, s.Health)).ToList(); // FOW-017: now, not as last kept
                else if (!known)
                {
                    // FOW-012: in view, spotted shows the Section count. FOW-019: out of view, a never-identified Brigade shows its label
                    // only (plus the hex), so no count (none is kept) and nothing read from the live Brigade.
                    enemy.Add(new ViewEnemyBrigade(label.Faction, at, inView ? b!.Sections.Count : (int?)null, label.ToString(), false, null, null, null));
                    continue;
                }
                var title = state.BrigadeTitles!.TitleOf(kept!.Select(s => s.TypeId).ToList());
                enemy.Add(new ViewEnemyBrigade(label.Faction, at, kept!.Count, label.ToString(), inRange, kept, title,
                    inRange ? b!.Number : self.IdentifiedNumbers[id]));
            }

            // FOW-016: a pending battle is seen by the two Factions in it and no one else.
            var battles = new List<ViewBattle>();
            foreach (var battle in state.Battles)
            {
                var attacker = state.Brigades.Single(b => b.Id == battle.AttackerId);
                var defender = state.Brigades.Single(b => b.Id == battle.DefenderId);
                if (attacker.Faction != faction && defender.Faction != faction) continue;
                var attacking = attacker.Faction == faction;
                // FOW-016 (DEC-143): of the other side's reinforcement, only its hex and that it joined.
                var joinedId = attacking ? battle.DefenderReinforcementId : battle.AttackerReinforcementId;
                var joinedAt = joinedId == null ? (HexCoord?)null : state.Brigades.Single(b => b.Id == joinedId).Position;
                battles.Add(new ViewBattle(attacker.Faction, attacker.Position, defender.Faction, defender.Position,
                    attacking ? attacker.Id : defender.Id, joinedAt, ChoiceOf(battle), AnswerTo(battle)));
            }

            var hand = self.Hand.Select(id =>
            {
                if (!state.Cards!.TryGet(id, out var card)) throw new InvalidOperationException("There is no Card " + id);
                return new ViewCard(card.Id, card.Name, card.CpCost);
            }).ToList();

            // FOW-002: every bridge. MAP-057, FOW-009: its builder's name only once spotted (or the viewer's own).
            var bridges = state.Bridges.Select(h =>
            {
                var builder = state.BridgeBuilder(h);
                return new ViewBridge(h, builder == faction || visible.Contains(h) || self.KnownBridges.Contains(h) ? builder : null);
            }).ToList();

            return new FactionView(faction, terrain, locations, own, enemy, self.Reserve, self.Cp, state.Winner, state.IsDraw, battles, trenches,
                state.UpkeepRules!.Project(state, faction), hand, bridges, state.EventsFor(faction),
                state.IncomeRules!.SpSources(state, faction), state.HandLimit);
        }

        /// <summary>The whole map with no fog, for the reveal key (SCR-014). A read-only query: no state change and no random draw.</summary>
        public UnfoggedView UnfoggedViewOf(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var map = state.Map ?? throw new InvalidOperationException("The game has no map");
            return new UnfoggedView(TerrainOf(map), state.Bridges.ToList(), state.Trenches.ToList(),
                state.Locations.Select(l => Current(state, l)).ToList(),
                state.Brigades.Select(b => new ViewUnfoggedBrigade(b.Id, b.Faction, b.Number, state.BrigadeTitles!.TitleOf(b), b.Position,
                    b.Sections.Select(s => new ViewSection(s.TypeId, s.Health)).ToList())).ToList());
        }

        // SCR-004: a location as it is now, with its health when it is an HQ or FOB.
        private static ViewLocation Current(GameState state, LocationState l)
        {
            var isBase = BaseRules.HasHealth(l.Type);
            return new ViewLocation(l.Id, l.Position, l.Owner, l.Type, true,
                isBase ? l.Health : (int?)null, isBase ? state.BaseRules!.MaxHealth(l.Type) : (int?)null);
        }

        private static List<ViewHex> TerrainOf(HexMap map)
        {
            var terrain = new List<ViewHex>();
            for (var r = 0; r < map.Height; r++)
                for (var c = 0; c < map.Width; c++)
                {
                    var hex = HexCoord.FromOffset(c, r);
                    terrain.Add(new ViewHex(hex, map.TerrainAt(hex)));
                }
            return terrain;
        }

        private static DefenderChoice? ChoiceOf(PendingBattle battle) =>
            battle.AutoResolveOffered ? DefenderChoice.OfferAutoResolve
            : battle.Mode == BattleMode.Fight ? DefenderChoice.Fight : (DefenderChoice?)null;

        // An offer that is no longer awaiting its answer was accepted (AutoResolve) or insisted against (Fight).
        private static bool? AnswerTo(PendingBattle battle) =>
            !battle.AutoResolveOffered || battle.Mode == BattleMode.AutoResolveOffered ? (bool?)null : battle.Mode == BattleMode.AutoResolve;

        /// <summary>
        /// FOW-017, FOW-006: true when the enemy Brigade is within the sight of one of the Faction's own Brigades (hex distance at most
        /// that Brigade's best Section sight). Locations and Cards never identify. Derived, nothing stored.
        /// </summary>
        public bool IsIdentified(GameState state, string faction, Brigade enemy) =>
            enemy.Faction != faction && state.Brigades.Any(b => b.Faction == faction && b.Position.DistanceTo(enemy.Position) <= BrigadeSight(b));

        private static void AddArea(HexMap map, HashSet<HexCoord> seen, HexCoord centre, int radius)
        {
            for (var dq = -radius; dq <= radius; dq++)
                for (var dr = Math.Max(-radius, -dq - radius); dr <= Math.Min(radius, -dq + radius); dr++)
                {
                    var hex = new HexCoord(centre.Q + dq, centre.R + dr);
                    if (map.Contains(hex)) seen.Add(hex);
                }
        }
    }
}
