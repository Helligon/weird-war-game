using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>One map hex and its terrain (FOW-002).</summary>
    public sealed class ViewHex
    {
        internal ViewHex(HexCoord position, TerrainType terrain) { Position = position; Terrain = terrain; }
        public HexCoord Position { get; }
        public TerrainType Terrain { get; }
    }

    /// <summary>A location a Faction has a record of (FOW-009, FOW-010). Owner and type are as last seen unless <see cref="InSightNow"/>.</summary>
    public sealed class ViewLocation
    {
        internal ViewLocation(string id, HexCoord position, string? owner, LocationType type, bool inSightNow, int? health, int? maxHealth)
        { Id = id; Position = position; Owner = owner; Type = type; InSightNow = inSightNow; Health = health; MaxHealth = maxHealth; }
        public string Id { get; }
        public HexCoord Position { get; }
        /// <summary>The last-known owner (null for neutral).</summary>
        public string? Owner { get; }
        public LocationType Type { get; }
        public bool InSightNow { get; }
        /// <summary>An HQ's or FOB's health now (SCR-004). Null unless <see cref="InSightNow"/>, and for a location with no health.</summary>
        public int? Health { get; }
        /// <summary>The maximum health; null exactly when <see cref="Health"/> is.</summary>
        public int? MaxHealth { get; }
    }

    /// <summary>A bridge, which is terrain and always shown (FOW-002, MAP-056).</summary>
    public sealed class ViewBridge
    {
        internal ViewBridge(HexCoord position, string? builder) { Position = position; Builder = builder; }
        public HexCoord Position { get; }
        /// <summary>The Faction a Card-built bridge is named after (MAP-057); null for a map bridge or until the viewer has spotted it.</summary>
        public string? Builder { get; }
    }

    /// <summary>A Section of the Faction's own Brigade, copied.</summary>
    public sealed class ViewSection
    {
        internal ViewSection(string typeId, int health) { TypeId = typeId; Health = health; }
        public string TypeId { get; }
        public int Health { get; }
    }

    /// <summary>One of the Faction's own Brigades, in full and copied.</summary>
    public sealed class ViewOwnBrigade
    {
        internal ViewOwnBrigade(int id, int number, int sp, HexCoord position, IReadOnlyList<ViewSection> sections, SupplyState supplyState)
        { SupplyState = supplyState; Number = number; Id = id; SP = sp; Position = position; Sections = sections; }
        public int Id { get; }
        /// <summary>The Brigade's number within its side, for its label (SCR-020).</summary>
        public int Number { get; }
        public int SP { get; }
        public HexCoord Position { get; }
        public IReadOnlyList<ViewSection> Sections { get; }
        /// <summary>The Brigade's supply state now (SUP-004, SCR-003).</summary>
        public SupplyState SupplyState { get; }
    }

    /// <summary>A Card in the Faction's own hand (SCR-011).</summary>
    public sealed class ViewCard
    {
        internal ViewCard(string id, string name, int cpCost) { Id = id; Name = name; CpCost = cpCost; }
        public string Id { get; }
        public string Name { get; }
        public int CpCost { get; }
    }

    /// <summary>
    /// An enemy Brigade as the viewer knows it. Spotted (FOW-012): Faction, hex, Section count and label only. Identified before
    /// (FOW-017, FOW-019): also its Sections, title and name, as last seen unless <see cref="InIdentifyingRange"/>. Never SP or id (FOW-003).
    /// </summary>
    public sealed class ViewEnemyBrigade
    {
        internal ViewEnemyBrigade(string faction, HexCoord? position, int? sectionCount, string label, bool inRange, IReadOnlyList<ViewSection>? sections, BrigadeTitle? title, int? number)
        { Number = number; Faction = faction; Position = position; SectionCount = sectionCount; Label = label; InIdentifyingRange = inRange; Sections = sections; Title = title; }
        public string Faction { get; }
        /// <summary>The hex now while in view, else the last known hex (FOW-020). Null once that hex has been seen without the Brigade (DEC-132).</summary>
        public HexCoord? Position { get; }
        /// <summary>Current while spotted in view; the last-seen count once identified (FOW-019); null for a never-identified Brigade out of view (DEC-132).</summary>
        public int? SectionCount { get; }
        /// <summary>"&lt;Faction name&gt; &lt;number&gt;", numbered by this viewer's first sightings (FOW-012, FOW-018).</summary>
        public string Label { get; }
        /// <summary>True when within sight of one of the viewer's Brigades now (FOW-017).</summary>
        public bool InIdentifyingRange { get; }
        /// <summary>Null until identified (FOW-019). Last-seen when out of range.</summary>
        public IReadOnlyList<ViewSection>? Sections { get; }
        /// <summary>Null until identified. Derived from <see cref="Sections"/> (BRG-030).</summary>
        public BrigadeTitle? Title { get; }
        /// <summary>The name the owner sees for its own Brigade (the core has no name field, so its title), null until identified (FOW-017).</summary>
        public string? Name => Title?.ToString();
        /// <summary>An identified Brigade is always marked as an enemy (FOW-017).</summary>
        public bool IsEnemy => Sections != null;
        /// <summary>The number in its normal name (FOW-017, SCR-020), null until identified. Not the number in <see cref="Label"/>.</summary>
        public int? Number { get; }
    }

    /// <summary>A pending battle the viewer is in (FOW-016): who attacks whom, where, and which of the viewer's Brigades is in it, and where the other side's reinforcement stands.</summary>
    public sealed class ViewBattle
    {
        internal ViewBattle(string attackerFaction, HexCoord attackerPosition, string defenderFaction, HexCoord defenderPosition, int ownBrigadeId, HexCoord? enemyReinforcementPosition,
            DefenderChoice? defenderChoice, bool? attackerAccepted)
        { DefenderChoice = defenderChoice; AttackerAccepted = attackerAccepted; EnemyReinforcementPosition = enemyReinforcementPosition; AttackerFaction = attackerFaction; AttackerPosition = attackerPosition; DefenderFaction = defenderFaction; DefenderPosition = defenderPosition; OwnBrigadeId = ownBrigadeId; }
        public string AttackerFaction { get; }
        public HexCoord AttackerPosition { get; }
        public string DefenderFaction { get; }
        public HexCoord DefenderPosition { get; }
        public int OwnBrigadeId { get; }
        /// <summary>The hex of the other side's reinforcing Brigade, or null when none has joined. Nothing else of it is given (FOW-016, DEC-143).</summary>
        public HexCoord? EnemyReinforcementPosition { get; }
        /// <summary>Fight or Offer auto-resolve (BIN-005), or null before the defender has chosen. Both Factions see it (FOW-016, DEC-145).</summary>
        public DefenderChoice? DefenderChoice { get; }
        /// <summary>The attacker's answer to an offer (BIN-004): true accepted, false insisted on fighting, null for no answer. Both Factions see it (FOW-016).</summary>
        public bool? AttackerAccepted { get; }
    }

    /// <summary>A Brigade of any side as it is now, copied. For the reveal key only (SCR-014).</summary>
    public sealed class ViewUnfoggedBrigade
    {
        internal ViewUnfoggedBrigade(int id, string faction, int number, BrigadeTitle title, HexCoord position, IReadOnlyList<ViewSection> sections)
        { Id = id; Faction = faction; Number = number; Title = title; Position = position; Sections = sections; }
        public int Id { get; }
        public string Faction { get; }
        /// <summary>The Brigade's number within its side (SCR-020).</summary>
        public int Number { get; }
        public BrigadeTitle Title { get; }
        public HexCoord Position { get; }
        public IReadOnlyList<ViewSection> Sections { get; }
    }

    /// <summary>
    /// The whole map as it is now, with no fog, for the reveal key (SCR-014). A copied snapshot, separate from <see cref="FactionView"/>:
    /// reading it changes nothing and no Faction learns from it. Every location here has <see cref="ViewLocation.InSightNow"/> true,
    /// which says only that the values are current: it MUST NOT be used to lift fog or to infer what any Faction can see.
    /// </summary>
    public sealed class UnfoggedView
    {
        internal UnfoggedView(IReadOnlyList<ViewHex> terrain, IReadOnlyList<HexCoord> bridges, IReadOnlyList<HexCoord> trenches,
            IReadOnlyList<ViewLocation> locations, IReadOnlyList<ViewUnfoggedBrigade> brigades)
        { Terrain = terrain; Bridges = bridges; Trenches = trenches; Locations = locations; Brigades = brigades; }
        public IReadOnlyList<ViewHex> Terrain { get; }
        /// <summary>Every bridge, which is terrain (MAP-054).</summary>
        public IReadOnlyList<HexCoord> Bridges { get; }
        public IReadOnlyList<HexCoord> Trenches { get; }
        /// <summary>Every location by id, with its owner and type now.</summary>
        public IReadOnlyList<ViewLocation> Locations { get; }
        /// <summary>Every Brigade of every side, in Brigade id order.</summary>
        public IReadOnlyList<ViewUnfoggedBrigade> Brigades { get; }
    }

    /// <summary>
    /// What one Faction may see of the campaign map (FOW-001). A snapshot: it holds no reference into the live state, so later
    /// changes do not alter it (MUL-014, TEC-008).
    /// </summary>
    public sealed class FactionView
    {
        internal FactionView(string faction, IReadOnlyList<ViewHex> terrain, IReadOnlyList<ViewLocation> locations,
            IReadOnlyList<ViewOwnBrigade> ownBrigades, IReadOnlyList<ViewEnemyBrigade> enemyBrigades, int reserve, int cp, string? winner, bool isDraw, IReadOnlyList<ViewBattle> battles, IReadOnlyList<HexCoord> trenches,
            UpkeepProjection upkeep, IReadOnlyList<ViewCard> hand, IReadOnlyList<ViewBridge> bridges,
            IReadOnlyList<EventEntry> events, IReadOnlyList<IncomeSource> income, int handLimit)
        {
            Income = income; HandLimit = handLimit;
            Bridges = bridges;
            Events = events;
            Upkeep = upkeep; Hand = hand;
            Trenches = trenches; Winner = winner; IsDraw = isDraw; Battles = battles; Faction = faction; Terrain = terrain; Locations = locations; OwnBrigades = ownBrigades; EnemyBrigades = enemyBrigades; Reserve = reserve; Cp = cp;
        }
        public string Faction { get; }
        /// <summary>The Faction's event log, oldest first: its own actions and results, and what the enemy did to it (SCR-013).</summary>
        public IReadOnlyList<EventEntry> Events { get; }
        /// <summary>Every hex of the map (FOW-002).</summary>
        public IReadOnlyList<ViewHex> Terrain { get; }
        /// <summary>Every bridge, by column then row (FOW-002, MAP-054).</summary>
        public IReadOnlyList<ViewBridge> Bridges { get; }
        /// <summary>Only locations this Faction has a record of, by id (FOW-003, FOW-010).</summary>
        public IReadOnlyList<ViewLocation> Locations { get; }
        /// <summary>
        /// The hexes with trenches the Faction sees now or has seen (CRD-028, FOW-009), by column then row. A hex only: trenches
        /// have no owner. Trenches never seen are not in the view.
        /// </summary>
        public IReadOnlyList<HexCoord> Trenches { get; }
        public IReadOnlyList<ViewOwnBrigade> OwnBrigades { get; }
        /// <summary>Enemy Brigades in view now, or identified before (FOW-019), in Brigade id order.</summary>
        public IReadOnlyList<ViewEnemyBrigade> EnemyBrigades { get; }
        /// <summary>Pending battles the Faction is in, in the order they started (FOW-016). Other battles are not listed.</summary>
        public IReadOnlyList<ViewBattle> Battles { get; }
        /// <summary>The Faction's own reserve. Other Factions' reserve is not in the view.</summary>
        public int Reserve { get; }
        /// <summary>The Faction's own CP. Other Factions' CP is not in the view.</summary>
        public int Cp { get; }
        /// <summary>What ending the Faction's turn will cost its own Brigades, and which will desert (UPK-012, SCR-010).</summary>
        public UpkeepProjection Upkeep { get; }
        /// <summary>The Faction's own hand, in hand order; empty in a game without Cards (SCR-011). No other hand and no deck is in the view.</summary>
        public IReadOnlyList<ViewCard> Hand { get; }
        /// <summary>The most Cards a hand may hold (P-CRD-03, SCR-024).</summary>
        public int HandLimit { get; }
        /// <summary>The Faction's own SP income by source, as things stand (SCR-025, FOW-001).</summary>
        public IReadOnlyList<IncomeSource> Income { get; }
        /// <summary>The Faction that won, or null while the game is on. Both Factions see the end (MUL-014, MAP-004).</summary>
        public string? Winner { get; }
        /// <summary>True when the game ended in a draw: neutral damage took both HQs to 0 in one action (CMP-008, DEC-136). Winner is null then.</summary>
        public bool IsDraw { get; }
    }

}
