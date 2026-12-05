using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A viewer's numbered label for one enemy Brigade (FOW-012, FOW-018): the enemy Faction and the number.</summary>
    public readonly struct EnemyLabel
    {
        internal EnemyLabel(string faction, string name, int number) { Faction = faction; _name = name; Number = number; }
        private readonly string _name;
        public string Faction { get; }
        public int Number { get; }
        /// <summary>"&lt;Faction name&gt; &lt;number&gt;", nothing else (FOW-012).</summary>
        public override string ToString() => _name + " " + Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A Faction in a running game, with its SP reserve and CP (starting values from P-RES-05 and P-RES-06).</summary>
    public sealed class FactionState
    {
        internal FactionState(string id, int reserve, int cp) { Id = id; Reserve = reserve; Cp = cp; }
        public string Id { get; }

        /// <summary>The central SP reserve (RES-001). Sections hold no SP.</summary>
        public int Reserve { get; internal set; }

        /// <summary>Command Points held by the player (RES-005). Spending them on Cards is a later Feature.</summary>
        public int Cp { get; internal set; }

        /// <summary>How many Brigades this Faction has formed; the last number given (SCR-020). It only goes up. In the hash.</summary>
        internal int BrigadesFormed { get; set; }

        /// <summary>How many Supply STs this Faction has upgraded to FOBs; the next upgrade costs more CP (MAP-012, MAP-025). In the hash.</summary>
        public int FobUpgrades { get; internal set; }

        /// <summary>Card ids still in the deck, top first (CRD-003). Empty without Card data. In the hash.</summary>
        public IReadOnlyList<string> Deck => _deck;
        internal readonly List<string> _deck = new List<string>();

        /// <summary>Card ids in hand (CRD-003, CRD-004). In the hash.</summary>
        public IReadOnlyList<string> Hand => _hand;
        internal readonly List<string> _hand = new List<string>();

        /// <summary>Card ids in the discard pile (CRD-003). Starts empty. In the hash.</summary>
        public IReadOnlyList<string> Discard => _discard;
        internal readonly List<string> _discard = new List<string>();

        /// <summary>
        /// What this Faction last saw of each location it has spotted, by location id (FOW-009, FOW-010). A location never in
        /// sight has no entry (FOW-003). Only this Faction's own sight writes here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyDictionary<string, KnownLocation> KnownLocations => _known;
        private readonly Dictionary<string, KnownLocation> _known = new Dictionary<string, KnownLocation>(StringComparer.Ordinal);
        internal void Remember(string locationId, string? owner, LocationType type) => _known[locationId] = new KnownLocation(owner, type);

        /// <summary>
        /// The hexes whose trenches this Faction has seen (CRD-028, FOW-009). Trenches are permanent, so one is never removed.
        /// Only this Faction's own sight and territory write here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyCollection<HexCoord> KnownTrenches => _knownTrenches;
        private readonly HashSet<HexCoord> _knownTrenches = new HashSet<HexCoord>();
        internal void RememberTrenches(HexCoord hex) => _knownTrenches.Add(hex);

        /// <summary>
        /// The Card-built bridges this Faction has spotted, so it knows their builder's name (MAP-057, FOW-009). Bridges are permanent
        /// (MAP-058). Only this Faction's own sight writes here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyCollection<HexCoord> KnownBridges => _knownBridges;
        private readonly HashSet<HexCoord> _knownBridges = new HashSet<HexCoord>();
        internal void RememberBridge(HexCoord hex) => _knownBridges.Add(hex);

        /// <summary>
        /// The number this Faction gave each enemy Brigade it has seen, by Brigade id (FOW-018). Numbered per enemy Faction in the order
        /// first seen, fixed once given. Only this Faction's own sight writes here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyDictionary<int, EnemyLabel> EnemyLabels => _labels;
        private readonly Dictionary<int, EnemyLabel> _labels = new Dictionary<int, EnemyLabel>();

        /// <summary>Gives the Brigade the next number of its Faction unless it already has one (FOW-018).</summary>
        internal void Label(int brigadeId, string brigadeFaction, string? factionName = null)
        {
            if (_labels.ContainsKey(brigadeId)) return;
            var next = 1 + _labels.Values.Count(l => l.Faction == brigadeFaction);
            _labels[brigadeId] = new EnemyLabel(brigadeFaction, factionName ?? brigadeFaction, next);
        }

        /// <summary>
        /// The hex where this Faction last saw each enemy Brigade it has labelled, by Brigade id (FOW-020). Rewritten each time the
        /// Brigade is in view, and removed when the viewer sees that hex and the Brigade is not there (DEC-132). Only this Faction's own sight writes here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyDictionary<int, HexCoord> LastKnownHexes => _lastKnown;
        private readonly Dictionary<int, HexCoord> _lastKnown = new Dictionary<int, HexCoord>();
        internal void SeenAt(int brigadeId, HexCoord hex) => _lastKnown[brigadeId] = hex;
        internal void ForgetHex(int brigadeId) => _lastKnown.Remove(brigadeId);

        /// <summary>
        /// The Sections this Faction last saw of each enemy Brigade it has identified, by Brigade id (FOW-017, FOW-019). Written only
        /// while the Brigade is within identifying range. SP is never kept. Only this Faction's own sight writes here (MUL-014). In the hash.
        /// </summary>
        public IReadOnlyDictionary<int, IReadOnlyList<ViewSection>> IdentifiedBrigades => _identified;
        private readonly Dictionary<int, IReadOnlyList<ViewSection>> _identified = new Dictionary<int, IReadOnlyList<ViewSection>>();
        internal void Identify(Brigade b)
        {
            _identified[b.Id] = b.Sections.Select(s => new ViewSection(s.TypeId, s.Health)).ToList();
            _identifiedNumbers[b.Id] = b.Number;
        }

        /// <summary>The <see cref="Brigade.Number"/> of each enemy Brigade in <see cref="IdentifiedBrigades"/>, kept after it is gone (FOW-017, FOW-019). In the hash.</summary>
        public IReadOnlyDictionary<int, int> IdentifiedNumbers => _identifiedNumbers;
        private readonly Dictionary<int, int> _identifiedNumbers = new Dictionary<int, int>();

        /// <summary>The Brigade being formed: Sections rolled and not yet confirmed (BRG-037), or null. At most one per Faction. In the hash.</summary>
        public PendingRoll? PendingRoll { get; internal set; }

        /// <summary>Free re-rolls left from the Free re-rolls Card (BRG-024). Spent one per re-roll, lost at confirm. In the hash while above 0.</summary>
        public int FreeRerolls { get; internal set; }

        /// <summary>The officer picked to lead the starting Brigade during setup (BRG-038), or null before the pick. In the hash during setup.</summary>
        public string? StartOfficer { get; internal set; }

        /// <summary>True once the Faction has confirmed its starting Brigade (BRG-038). In the hash during setup.</summary>
        public bool StartConfirmed { get; internal set; }
    }

    /// <summary>
    /// A Brigade that has been rolled and not yet confirmed (BRG-037): where it will form and its rolled Section types, in order.
    /// Nothing is paid or created yet. A re-roll (BRG-003) replaces entries through <see cref="Replace"/>.
    /// </summary>
    public sealed class PendingRoll
    {
        private readonly List<string> _sectionTypeIds;

        internal PendingRoll(string locationId, List<string> sectionTypeIds, string? cardId = null)
        {
            CardId = cardId;
            LocationId = locationId;
            _sectionTypeIds = sectionTypeIds;
            SectionTypeIds = new ReadOnlyCollection<string>(sectionTypeIds);
        }

        /// <summary>The Card whose draw this is (BRG-008), or null for a rolled Brigade (BRG-037).</summary>
        public string? CardId { get; }

        /// <summary>The HQ or FOB the Brigade forms at; "" for a Card's draw, which has no location until confirm (BRG-008).</summary>
        public string LocationId { get; }

        /// <summary>The rolled Section types, one per Section.</summary>
        public IReadOnlyList<string> SectionTypeIds { get; }

        /// <summary>How many re-rolls this roll has had, free or paid (BRG-003). A new roll starts at 0. In the hash once above 0.</summary>
        public int RerollCount { get; internal set; }

        /// <summary>Puts a newly drawn type in place of the one at <paramref name="index"/>. For re-rolls.</summary>
        internal void Replace(int index, string typeId) => _sectionTypeIds[index] = typeId;

        /// <summary>
        /// Why <paramref name="held"/> is not a legal set of held Sections (BRG-037), or null: every index must name a rolled Section
        /// and none may repeat. Shared by every re-roll command (the free starting re-roll, BRG-002, and the CP re-roll, BRG-003).
        /// </summary>
        internal string? CheckHeld(IReadOnlyList<int> held)
        {
            var seen = new HashSet<int>();
            foreach (var i in held)
            {
                if (i < 0 || i >= _sectionTypeIds.Count) return "There is no rolled Section " + i + "; the roll has " + _sectionTypeIds.Count + " (BRG-037)";
                if (!seen.Add(i)) return "Section " + i + " is held twice (BRG-037)";
            }
            return null;
        }

        /// <summary>
        /// Replaces every Section that is not held (BRG-037), in index order, each with one seeded draw from the standard roster.
        /// Held Sections are unchanged. Call only after <see cref="CheckHeld"/> and from inside a command's Apply (DLV-013).
        /// </summary>
        internal void Reroll(GameState state, IReadOnlyList<int> held)
        {
            var open = new List<int>();
            for (var i = 0; i < _sectionTypeIds.Count; i++) if (!held.Contains(i)) open.Add(i);
            var drawn = state.DrawSectionTypes(open.Count);
            for (var k = 0; k < open.Count; k++) Replace(open[k], drawn[k]);
        }
    }

    /// <summary>A location as a Faction last saw it: its owner (null for neutral) and its type then (an upgrade out of sight is not shown).</summary>
    public sealed class KnownLocation
    {
        internal KnownLocation(string? owner, LocationType type) { Owner = owner; Type = type; }
        public string? Owner { get; }
        public LocationType Type { get; }
    }

    /// <summary>A location in a running game with its current owner (MAP-021: only HQs start owned).</summary>
    public sealed class LocationState
    {
        internal LocationState(Location location, string? owner, int health = 0) { Location = location; Owner = owner; Health = health; }
        public Location Location { get; internal set; }
        public string Id => Location.Id;
        public LocationType Type => Upgraded ? LocationType.Fob : Location.Type;

        /// <summary>True once a Supply ST here has been upgraded to an FOB (MAP-012). In the hash.</summary>
        public bool Upgraded { get; internal set; }
        public HexCoord Position => Location.Position;

        /// <summary>
        /// Current health of an HQ or FOB (MAP-032); 0 for a type with no health. Starts at the maximum, rises by recovery (MAP-038).
        /// In the hash, only when it is not the maximum for its type.
        /// </summary>
        public int Health { get; internal set; }

        /// <summary>Faction id of the owner, or null when neutral.</summary>
        public string? Owner { get; internal set; }

        /// <summary>
        /// The Faction with a capture pending here (TRN-009): one of its Brigades ended that Faction's own turn on this ST.
        /// It is resolved, and cleared, at the start of that Faction's next turn. Null when no capture is pending.
        /// </summary>
        public string? Capturing { get; internal set; }

        /// <summary>
        /// The id of the Brigade that started the pending capture (TRN-009). Only that Brigade completes it. Null exactly
        /// when <see cref="Capturing"/> is null.
        /// </summary>
        public int? CapturingBrigade { get; internal set; }

        /// <summary>
        /// True while the Sabotage Card has paused this location's income (CRD-024, TRN-016). It is cleared in its owner's next Income
        /// phase, which that phase skips this location for. In the hash, only while set.
        /// </summary>
        public bool IncomePaused { get; internal set; }

        /// <summary>The first turn number on which this HQ may bombard again (BOM-012, P-BOM-04), or 0 if it never has. In the hash once set.</summary>
        public int BombardReadyTurn { get; internal set; }

        /// <summary>The turn number on which this HQ or FOB last attacked an adjacent Brigade (MAP-044), or 0 if it never has. In the hash once set.</summary>
        public int AttackedTurn { get; internal set; }
    }

    /// <summary>
    /// One Section: a type and its current health. It holds no SP (BRG-018); SP belongs to the Brigade.
    /// The supply profile and sight come from the <see cref="SectionType"/>.
    /// </summary>
    public sealed class Section
    {
        internal Section(string typeId, int health) { TypeId = typeId; Health = health; }
        public string TypeId { get; }
        public int Health { get; internal set; }

        /// <summary>The <see cref="GameState.TurnNumber"/> on which the Section last fired or fought (BOM-034). 0 if never. Kept on the Section, so it goes with it on a transfer.</summary>
        internal int UsedTurn { get; set; }

        /// <summary>The one Brigade that may still fire the Section on <see cref="UsedTurn"/>: the one it fired from (BOM-023). 0 once it has fought.</summary>
        internal int UsedFromBrigadeId { get; set; }

        /// <summary>True unless the Section fired or fought in the turn numbered <paramref name="turn"/> and the Brigade is not the one it fired from (BOM-034).</summary>
        internal bool MayFireFrom(int brigadeId, int turn) => UsedTurn != turn || UsedFromBrigadeId == brigadeId;
    }

    /// <summary>A Brigade: a list of Sections plus its own SP (BRG-018). Its officer is <see cref="OfficerId"/>.</summary>
    public sealed class Brigade
    {
        internal Brigade(int id, string faction, int sp, HexCoord position, List<Section> sections, string officerId = Officer.Generic)
        {
            Id = id;
            OfficerId = officerId;
            Faction = faction;
            SP = sp;
            Position = position;
            _sections = sections;
            Sections = new ReadOnlyCollection<Section>(sections);
        }

        public int Id { get; }
        public string Faction { get; }

        /// <summary>
        /// The Brigade's number within its side, from 1, for its label (SCR-020). Given when it is added to the game, never changed or
        /// reused. Not the <see cref="Id"/>, nor a viewer's enemy label number (FOW-018). In the hash.
        /// </summary>
        public int Number { get; internal set; }

        /// <summary>The one officer who leads the Brigade (OFF-001): <see cref="Officer.Generic"/> or a named officer. Changes only when a named officer is wounded in a battle the Brigade survives (OFF-015, OFF-018). In the hash when named.</summary>
        public string OfficerId { get; internal set; }

        /// <summary>The Brigade's SP. Sections never hold SP (BRG-018).</summary>
        public int SP { get; internal set; }

        /// <summary>
        /// Where the Brigade stands. The starting Brigade starts on its Faction's HQ hex (by analogy with BRG-026,
        /// which covers formed Brigades; an assumption for the design owner). Only MoveBrigadeCommand moves it.
        /// </summary>
        public HexCoord Position { get; internal set; }

        /// <summary>Sections added to this Brigade's maximum by Cards (BRG-022). 0 at the start. Written to the hash only when above 0.</summary>
        public int SectionBonus { get; internal set; }

        /// <summary>Base morale once a battle has changed it, else null. Read it with <see cref="GameState.MoraleOf"/>.</summary>
        internal int? ChangedMorale { get; set; }

        /// <summary>Hexes moved on the turn <see cref="MovedTurn"/> (TRN-030, SUP-024). Meaningful only when MovedTurn is the current turn.</summary>
        internal int MovedHexes { get; set; }

        /// <summary>The <see cref="GameState.TurnNumber"/> that <see cref="MovedHexes"/> counts. 0 if the Brigade has never moved.</summary>
        internal int MovedTurn { get; set; }

        /// <summary>The <see cref="GameState.TurnNumber"/> on which the Brigade last used its 0 SP limp move (TRN-039). 0 if never.</summary>
        internal int LimpTurn { get; set; }

        /// <summary>Forced march hexes left after a halt on the turn <see cref="MarchTurn"/> (CRD-031). Meaningful only when MarchTurn is the current turn.</summary>
        internal int MarchHexesLeft { get; set; }

        /// <summary>The <see cref="GameState.TurnNumber"/> that <see cref="MarchHexesLeft"/> belongs to. 0 if never halted.</summary>
        internal int MarchTurn { get; set; }

        /// <summary>Unspent Forced march hexes the Brigade may still use in the turn numbered <paramref name="turn"/> (CRD-031).</summary>
        public int MarchHexesLeftIn(int turn) => MarchTurn == turn ? MarchHexesLeft : 0;

        /// <summary>The <see cref="GameState.TurnNumber"/> on which the Brigade last fought a battle (TRN-031, BIN-018). 0 if never.</summary>
        internal int FoughtTurn { get; set; }

        /// <summary>True when the Brigade fought a battle in the turn numbered <paramref name="turn"/>, so it may not move again in it (TRN-031).</summary>
        public bool HasFoughtIn(int turn) => FoughtTurn > 0 && FoughtTurn == turn;

        /// <summary>Records a battle on the Brigade (TRN-031) and on each of its Sections (BOM-034).</summary>
        internal void Fought(int turn)
        {
            FoughtTurn = turn;
            foreach (var s in _sections) (s.UsedTurn, s.UsedFromBrigadeId) = (turn, 0);
        }

        /// <summary>The <see cref="GameState.TurnNumber"/> on which the Brigade last bombarded (BOM-011, BOM-023). 0 if never.</summary>
        internal int BombardedTurn { get; set; }

        /// <summary>True when the Brigade bombarded in the turn numbered <paramref name="turn"/>, so it may not move in it (BOM-011), nor bombard again unless reloaded (BOM-023).</summary>
        public bool HasBombardedIn(int turn) => BombardedTurn > 0 && BombardedTurn == turn;

        /// <summary>The <see cref="GameState.TurnNumber"/> of a Continuous Shelling reload not yet fired (BOM-022, BOM-023). 0 if none.</summary>
        internal int ReloadedTurn { get; set; }

        /// <summary>True when the Brigade was reloaded in the turn numbered <paramref name="turn"/> and has not fired since.</summary>
        public bool IsReloadedIn(int turn) => ReloadedTurn > 0 && ReloadedTurn == turn;

        /// <summary>Hexes this Brigade has moved so far in the turn numbered <paramref name="turn"/> (0 if it has not moved that turn).</summary>
        public int HexesMovedIn(int turn) => MovedTurn == turn ? MovedHexes : 0;

        private readonly List<Section> _sections;

        /// <summary>Removes a Section. Go through <see cref="GameState.RemoveSectionFromBrigade"/>, so an empty Brigade is disbanded.</summary>
        internal void RemoveSection(int index) => _sections.RemoveAt(index);

        /// <summary>Adds a Section at the end (BRG-016). The size limit is checked by the command (BRG-021).</summary>
        internal void AddSection(Section section) => _sections.Add(section);

        /// <summary>Read-only view: Sections change only through commands (DLV-013).</summary>
        public IReadOnlyList<Section> Sections { get; }
    }
}
