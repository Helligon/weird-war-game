using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>Outcome of applying a command: accepted, or rejected with a reason.</summary>
    public sealed class CommandResult
    {
        private CommandResult(bool accepted, string? reason) { Accepted = accepted; Reason = reason; }

        public bool Accepted { get; }
        public string? Reason { get; }

        public static CommandResult Accept() => new CommandResult(true, null);
        public static CommandResult Reject(string reason) => new CommandResult(false, reason);
    }

    /// <summary>Thrown by replay when a log does not reproduce: a rejected command or an out-of-order entry.</summary>
    public sealed class ReplayDivergenceException : Exception
    {
        public ReplayDivergenceException(string message) : base(message) { }
    }

    /// <summary>
    /// The whole game state (DLV-012, TEC-008). Deliberately minimal for now: the seed, the single seeded
    /// random source, the command log, a trivial tally for test commands, and (when started on a map) the map,
    /// Factions, locations with owners and Brigades. Later Stories add fields, and
    /// MUST add each one to <see cref="CanonicalText"/> so it is part of the hash.
    /// State changes only through <see cref="ApplyCommand"/> (DLV-013).
    /// </summary>
    public sealed class GameState
    {
        public GameState(ulong seed)
        {
            Seed = seed;
            Random = new SeededRandom(seed);
        }

        /// <summary>
        /// Starts a new game on a map (MAP-021) in the setup phase (BRG-038): each Faction has only its HQ (owned), no Brigade yet,
        /// every ST is neutral (MAP-015) and there are no FOBs. The starting Brigade is rolled and confirmed through the setup
        /// commands. With <paramref name="cards"/> each Faction gets its deck and starting hand (CRD-003, CRD-004, CRD-016, CRD-018);
        /// without it the state has no Cards. The named officers each Faction has unlocked are in <paramref name="officers"/> (OFF-003); who
        /// leads the starting Brigade is picked in the setup phase (BRG-038, OFF-022). Throws <see cref="MapFormatException"/> when the map
        /// has no Factions, and <see cref="ParameterFormatException"/> when P-BRG-05 is below 1 or above the P-BRG-01 maximum (BRG-021).
        /// </summary>
        public GameState(ulong seed, HexMap map, SectionTypeTable sectionTypes, ParameterTable parameters, OfficerSetup? officers = null, CardTable? cards = null)
            : this(seed, map, sectionTypes, parameters, null, officers, true, null, cards)
        {
        }

        /// <summary>
        /// As the public constructor, for a game set up from a scenario's data (DEM-007, an exception to MAP-021 and BRG-038): in setup the
        /// starting Brigades are placed with <see cref="PlaceBrigadeCommand"/> instead of rolled. <see cref="Scenario.Start"/> does that.
        /// </summary>
        public static GameState NewScenario(ulong seed, HexMap map, SectionTypeTable sectionTypes, ParameterTable parameters, OfficerSetup? officers = null, CardTable? cards = null)
            => new GameState(seed, map, sectionTypes, parameters, null, officers, true, null, cards, true);

        /// <summary>True for a game made by <see cref="NewScenario"/> (DEM-007). Part of the game definition a save keeps (CMP-014).</summary>
        public bool FromScenario { get; }

        /// <summary>As the public constructor, with a phase observer attached before the first turn begins (tests only).</summary>
        internal GameState(ulong seed, HexMap map, SectionTypeTable sectionTypes, ParameterTable parameters, Action<TurnPhase, string>? phaseObserver, OfficerSetup? officers = null, bool startInSetup = true, IReadOnlyDictionary<string, string>? seamLeaders = null, CardTable? cards = null, bool fromScenario = false) : this(seed)
        {
            FromScenario = fromScenario;
            PhaseObserver = phaseObserver;
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (sectionTypes == null) throw new ArgumentNullException(nameof(sectionTypes));
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var startingSize = parameters.GetInt("P-BRG-05");
            // RES-013, BRG-036, DLV-014: starting values come from the data, never from the map.
            var startingReserve = StartingValue(parameters, "P-RES-05");
            var startingCp = StartingValue(parameters, "P-RES-06");
            var startingBrigadeSp = StartingValue(parameters, "P-BRG-09");
            if (startingSize < 1) throw new ParameterFormatException("P-BRG-05 = " + startingSize + " must be at least 1 (BRG-001).");
            StartingSections = startingSize;
            StartingBrigadeSp = startingBrigadeSp;
            InSetup = startInSetup;
            if (map.Factions.Count == 0) throw new MapFormatException("The map has no Factions, so a game cannot start on it");
            IncomeRules = new IncomeRules(parameters);
            Map = map;
            SectionTypes = sectionTypes;
            Supply = new Supply(sectionTypes, parameters);
            MovementRules = new MovementRules(parameters);
            Territory = new TerritoryRules(parameters);
            LocationSight = new LocationSight(parameters);
            FogOfWar = new FogOfWar(sectionTypes);
            BrigadeRules = new BrigadeRules(parameters);
            // BRG-021: a rolled starting Brigade must fit the size limit (the test seam checks each map setup list below).
            if (InSetup && startingSize > BrigadeRules.MaxSections)
                throw new ParameterFormatException("P-BRG-05 = " + startingSize + " is more than the P-BRG-01 maximum of " + BrigadeRules.MaxSections + " (BRG-021).");
            BrigadeTitles = new BrigadeTitles(sectionTypes, parameters);
            UpkeepRules = new UpkeepRules(parameters);
            FobRules = new FobRules(parameters);
            BaseRules = new BaseRules(parameters);
            BombardRules = new BombardRules(parameters);
            OfficerRules = new OfficerRules(parameters);
            BattleRules = new BattleRules(parameters);
            _parametersDigest = parameters.Digest();
            _parameters = parameters;
            // A copy, so a later change to the caller's lists does not change the game definition a save keeps.
            _officerSetup = officers == null ? null : CopyOfficers(officers);
            foreach (var id in officers == null ? new List<string>() : officers.Unlocked.Keys.ToList())
                if (!map.Factions.Contains(id)) throw new ArgumentException("The officer setup names \"" + id + "\", which is not a Faction on the map");
            var factions = new List<FactionState>();
            var brigades = new List<Brigade>();
            foreach (var setup in map.Setup)
            {
                factions.Add(new FactionState(setup.FactionId, startingReserve, startingCp));
                // BRG-038: in a real game the starting Brigade is rolled and confirmed through the setup commands, so the map's Sections
                // are used only by the test seam (startInSetup: false), which starts every Faction with its Brigade already formed.
                if (officers != null && officers.Unlocked.TryGetValue(setup.FactionId, out var unlocked))
                    foreach (var id in unlocked) Officers.Return(setup.FactionId, id);
                if (InSetup) continue;
                // DEPRECATED (BRG-038, MED-009): the map's setup Sections are read only here, by the test seam. A real game rolls them.
                if (setup.SectionTypeIds.Count != startingSize)
                    throw new MapFormatException("Setup for \"" + setup.FactionId + "\" has " + setup.SectionTypeIds.Count
                        + " Sections; the starting Brigade has " + startingSize + " (P-BRG-05)");
                // BRG-021: the map may have been parsed against other parameters, so the game checks again.
                if (setup.SectionTypeIds.Count > BrigadeRules.MaxSections)
                    throw new MapFormatException("Setup for \"" + setup.FactionId + "\" has " + setup.SectionTypeIds.Count
                        + " Sections; a Brigade holds at most " + BrigadeRules.MaxSections + " (BRG-021, P-BRG-01)");
                var sections = new List<Section>();
                foreach (var typeId in setup.SectionTypeIds)
                {
                    if (!sectionTypes.TryGet(typeId, out var type))
                        throw new MapFormatException("Setup for \"" + setup.FactionId + "\" uses unknown Section type \"" + typeId + "\"");
                    sections.Add(new Section(typeId, type.Health));
                }
                var hq = map.Locations.Single(l => l.Type == LocationType.Hq && l.Faction == setup.FactionId);
                var leader = Officer.Generic;
                if (seamLeaders != null && seamLeaders.TryGetValue(setup.FactionId, out var chosen))
                {
                    if (!Officers.IsAvailable(setup.FactionId, chosen)) throw new ArgumentException("The leader \"" + chosen + "\" of \"" + setup.FactionId + "\" is not unlocked");
                    Officers.Take(setup.FactionId, chosen);
                    leader = chosen;
                }
                var starting = new Brigade(brigades.Count + 1, setup.FactionId, startingBrigadeSp, hq.Position, sections, leader);
                starting.Number = ++factions[factions.Count - 1].BrigadesFormed; // SCR-020
                brigades.Add(starting);
            }
            var locations = new List<LocationState>();
            foreach (var l in map.Locations) locations.Add(new LocationState(l, l.Type == LocationType.Hq ? l.Faction : null, BaseRules.MaxHealth(l.Type)));
            Factions = factions;
            _locations = locations;
            _brigades = brigades;
            _bridges.AddRange(map.Bridges);
            _nextBrigadeId = brigades.Count + 1;
            // TRN-033: the first player comes from the state's seeded source, so the same seed gives the same one.
            // Drawn here, as part of making the new game; replay rebuilds the state the same way.
            ActiveFaction = factions[Random.NextInt(factions.Count)].Id;
            if (cards != null) DealStartingHands(cards, parameters, factions);
            TurnNumber = 1;
            // BRG-038: turn 1 (start of turn, income) begins only once every Faction has confirmed its starting Brigade.
            if (InSetup) Phase = TurnPhase.StartOfTurn;
            else TurnPhases.BeginTurn(this, ActiveFaction);
            UpdateKnowledge();
        }

        /// <summary>
        /// CRD-016: each Faction's deck holds every listed Card, with its listed copies, shuffled from the seeded source in
        /// Faction order (TEC-008). CRD-004, P-CRD-01: the top Cards go to the hand. TRN-033, CRD-018, P-TRN-01: the Faction that
        /// goes second takes extra. CRD-026: a deck that cannot deal every Faction's starting hand is an error at game start, thrown
        /// so no game object reaches the caller. Only the starting hands count; the turn-1 draw (TRN-038) on an empty pile draws nothing (CRD-027).
        /// </summary>
        private void DealStartingHands(CardTable cards, ParameterTable parameters, List<FactionState> factions)
        {
            var handSize = StartingValue(parameters, "P-CRD-01");
            var extra = StartingValue(parameters, "P-TRN-01");
            _cards = cards;
            _cardsPerTurn = StartingValue(parameters, "P-CRD-02");
            _handLimit = StartingValue(parameters, "P-CRD-03");
            if (cards.TryGet(GainSpCard.CardId, out _)) _gainSpAmount = StartingValue(parameters, "P-RES-07");
            if (cards.TryGet(FreeRerollsCard.CardId, out _)) _freeRerolls = StartingValue(parameters, "P-BRG-08");
            if (cards.TryGet(RousingSpeechCard.CardId, out _)) _rousingSpeechBonus = StartingValue(parameters, "P-CRD-07");
            if (cards.TryGet(ForcedMarchCard.CardId, out _)) _forcedMarchHexes = StartingValue(parameters, "P-CRD-06");
            if (cards.TryGet(RandomBrigadeCard.CardId, out _))
            {
                _randomBrigadeSections = StartingValue(parameters, "P-CRD-09");
                if (_randomBrigadeSections < 1 || _randomBrigadeSections > BrigadeRules!.MaxSections)
                    throw new ParameterFormatException("P-CRD-09 = " + _randomBrigadeSections + " must be from 1 to the P-BRG-01 maximum (BRG-008, BRG-021).");
            }
            var second = NextFaction(ActiveFaction!);
            var deckSize = 0;
            foreach (var card in cards.All) deckSize += card.Copies;
            var needs = new List<int>();
            foreach (var f in factions)
            {
                var need = handSize + (f.Id == second && second != ActiveFaction ? extra : 0);
                needs.Add(need);
                if (deckSize < need)
                    throw new InvalidOperationException("The deck has " + deckSize + " Cards; Faction \"" + f.Id + "\" needs " + need
                        + " for its starting hand (CRD-026, CRD-004, CRD-018)");
            }
            for (var k = 0; k < factions.Count; k++)
            {
                var f = factions[k];
                foreach (var card in cards.All)
                    for (var i = 0; i < card.Copies; i++) f._deck.Add(card.Id);
                for (var i = f._deck.Count - 1; i > 0; i--)
                {
                    var j = Random.NextInt(i + 1);
                    var t = f._deck[i]; f._deck[i] = f._deck[j]; f._deck[j] = t;
                }
                var n = needs[k];
                f._hand.AddRange(f._deck.GetRange(0, n));
                f._deck.RemoveRange(0, n);
            }
        }

        /// <summary>The Card data, or null for a game without Cards. Fixed for a game; enters the hash as a digest.</summary>
        internal CardTable? Cards => _cards;
        private CardTable? _cards;

        /// <summary>Cards each Faction draws in its Draw step (P-CRD-02). Fixed for a game; its parameter is in the digest.</summary>
        internal int CardsPerTurn => _cardsPerTurn;
        private int _cardsPerTurn;

        /// <summary>The hand limit (CRD-006, P-CRD-03). Fixed for a game; its parameter is in the digest.</summary>
        internal int HandLimit => _handLimit;
        private int _handLimit;

        /// <summary>SP the Gain SP Card adds to the reserve (RES-007, P-RES-07). Read at game start when the Card is in the data; its parameter is in the digest.</summary>
        internal int GainSpAmount => _gainSpAmount;
        private int _gainSpAmount;

        /// <summary>Free re-rolls the Free re-rolls Card gives (BRG-024, P-BRG-08). Read at game start when the Card is in the data; its parameter is in the digest.</summary>
        internal int FreeRerollsPerCard => _freeRerolls;
        private int _freeRerolls;

        /// <summary>Percentage points the Rousing Speech Card adds (CRD-030, P-CRD-07). Read at game start when the Card is in the data; its parameter is in the digest.</summary>
        internal int RousingSpeechBonus => _rousingSpeechBonus;
        private int _rousingSpeechBonus;

        /// <summary>The most hexes the Forced march Card moves (CRD-022, P-CRD-06). Read at game start when the Card is in the data; its parameter is in the digest.</summary>
        internal int ForcedMarchHexes => _forcedMarchHexes;
        private int _forcedMarchHexes;

        /// <summary>Sections the random small Brigade Card draws (BRG-008, P-CRD-09). Read at game start when the Card is in the data; its parameter is in the digest.</summary>
        internal int RandomBrigadeSections => _randomBrigadeSections;
        private int _randomBrigadeSections;

        private static int StartingValue(ParameterTable parameters, string id)
        {
            var v = parameters.GetInt(id);
            if (v < 0) throw new ParameterFormatException(id + " = " + v + " must not be negative.");
            return v;
        }

        private readonly string _parametersDigest = "none";
        private readonly OfficerSetup? _officerSetup;

        private static OfficerSetup CopyOfficers(OfficerSetup source)
        {
            var copy = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (var kv in source.Unlocked) copy[kv.Key] = new List<string>(kv.Value);
            return new OfficerSetup(copy, source.IronOfficers);
        }

        /// <summary>The officers each Faction has unlocked, as given at game start (OFF-003). Part of the game definition a save keeps (CMP-014).</summary>
        internal OfficerSetup? OfficerSetup => _officerSetup;

        /// <summary>Whether Iron Officers is on for this game (CMP-003, OFF-009). Off when no officer setup was given.</summary>
        public bool IronOfficers => _officerSetup != null && _officerSetup.IronOfficers;

        /// <summary>
        /// CMP-011: true when the game must be saved to the single, always-overwritten slot, so a dead officer cannot be undone by loading an older save.
        /// The core only reports it; the presentation layer enforces the slot.
        /// </summary>
        public bool SingleSaveSlotApplies => IronOfficers;

        /// <summary>
        /// CMP-014 (interim): the data version, a SHA-256 (lowercase hex) of the parameter, Section type and Card digests that are in the
        /// state hash. A hand-bumped number is not used. TEC-019: it is a digest, so it holds no numbers from the data.
        /// </summary>
        internal string DataVersion()
        {
            var sb = new StringBuilder("weirdwar.data.v1\n");
            sb.Append("parameters=").Append(_parametersDigest).Append('\n');
            sb.Append("sectiontypes=").Append(SectionTypes == null ? "none" : Hex(Sha256(Encoding.UTF8.GetBytes(SectionTypes.CanonicalText())))).Append('\n');
            sb.Append("cards=").Append(_cards == null ? "none" : Hex(Sha256(Encoding.UTF8.GetBytes(_cards.CanonicalText())))).Append('\n');
            return Hex(Sha256(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        /// <summary>Sections in a Faction's starting Brigade (P-BRG-05, BRG-001). Fixed for a game; not hashed (its parameter is in the digest).</summary>
        internal int StartingSections { get; }

        /// <summary>The Brigade's base morale, a whole number from 0 to 100 (MOR-002, MOR-016, TEC-019).</summary>
        public int MoraleOf(Brigade brigade) => brigade.ChangedMorale ?? BattleRules!.DefaultMorale;

        /// <summary>Raises or, with a negative change, lowers base morale, kept from 0 to 100 (MOR-015, MOR-016). Call only from inside a command's Apply (DLV-013).</summary>
        internal void ChangeMorale(Brigade brigade, int points) =>
            brigade.ChangedMorale = (int)Math.Max(0, Math.Min(BattleRules.MaxMorale, (long)MoraleOf(brigade) + points));

        /// <summary>SP of a Faction's starting Brigade (P-BRG-09). Fixed for a game; not hashed (its parameter is in the digest).</summary>
        internal int StartingBrigadeSp { get; }

        /// <summary>
        /// True from the start of a new campaign until every Faction has confirmed its starting Brigade (BRG-038). While true only
        /// the setup commands are accepted, from any Faction; see <see cref="ISetupCommand"/>. In the hash while true.
        /// </summary>
        public bool InSetup { get; internal set; }

        public ulong Seed { get; }

        /// <summary>The named officers each Faction has available to lead a Brigade (OFF-001, BRG-007, OFF-022). In the hash.</summary>
        public OfficerRoster Officers { get; } = new OfficerRoster();

        /// <summary>
        /// The Faction whose turn it is (TRN-006, TRN-007), or null for a state without a map (no campaign, no turns).
        /// Only EndTurnCommand changes it.
        /// </summary>
        public string? ActiveFaction { get; internal set; }

        /// <summary>Count of Faction turns started, from 1 for the first player's turn. 0 without a campaign.</summary>
        public int TurnNumber { get; internal set; }

        private readonly List<ReconReveal> _reconReveals = new List<ReconReveal>();

        /// <summary>The Recon reveals that still last (FOW-005, FOW-008), in the order they were played. In the hash while any last.</summary>
        public IReadOnlyList<ReconReveal> ReconReveals => _reconReveals;

        /// <summary>Starts a Recon reveal for <paramref name="faction"/> (FOW-005). It lasts for the rest of this turn and the next (FOW-008, P-FOW-02). Call only from inside a command's Apply (DLV-013).</summary>
        internal void AddReconReveal(string faction, HexCoord centre) =>
            _reconReveals.Add(new ReconReveal(faction, centre, TurnNumber + ReconReveal.ExtraTurns));

        /// <summary>Ends the Recon reveals that last no longer than <paramref name="turn"/> (FOW-008). Called as a turn ends, before the turn number moves on.</summary>
        internal void EndReconReveals(int turn) => _reconReveals.RemoveAll(r => r.UntilTurn <= turn);

        /// <summary>
        /// The phase of the active Faction's turn (TRN-005). Between commands it is always Actions: start of turn and
        /// income run inside the command that begins the turn, because they need no player choice.
        /// </summary>
        public TurnPhase Phase { get; internal set; } = TurnPhase.Actions;

        /// <summary>
        /// The Faction that won, or null while the game is on (MAP-004, CMP-008, TRN-009). Once set the game is over and every later
        /// command is rejected (interim, BS1 Feature). It is hashed, so a replay reaches the same end (TEC-008).
        /// </summary>
        public string? Winner { get; internal set; }

        /// <summary>
        /// True when neutral damage (no Faction as its source) took both HQs to 0 in one action: nobody wins (MAP-004, CMP-008, TRN-009,
        /// DEC-136). <see cref="Winner"/> stays null. Hashed only in a draw, so a game that is not drawn hashes as before (TEC-008).
        /// Interim representation (BS1-268).
        /// </summary>
        public bool IsDraw { get; internal set; }

        /// <summary>The log length when neutral damage decided <see cref="Winner"/>, or -1: tells "one action" from a later one. Derived, not hashed.</summary>
        internal int NeutralWinnerAtLog { get; set; } = -1;

        /// <summary>True once an HQ has fallen (MAP-004), or the game is a draw.</summary>
        public bool IsGameOver => Winner != null || IsDraw;

        /// <summary>Test seam: called as each phase is entered. Not part of the state and not hashed.</summary>
        internal Action<TurnPhase, string>? PhaseObserver { get; set; }

        /// <summary>The Faction after <paramref name="faction"/> in turn order (Factions are sorted by id), wrapping round.</summary>
        internal string NextFaction(string faction)
        {
            for (var i = 0; i < Factions.Count; i++)
                if (Factions[i].Id == faction) return Factions[(i + 1) % Factions.Count].Id;
            throw new InvalidOperationException("Unknown Faction " + faction);
        }

        /// <summary>The map this game is played on, or null for a state made without one (tests of the core only).</summary>
        public HexMap? Map { get; }

        /// <summary>How income is worked out (RES-002, RES-005), or null when there is no map. Fixed for a game; not hashed.</summary>
        public IncomeRules? IncomeRules { get; }

        /// <summary>
        /// Capacity, cost per hex, supply state and the Slow cap, built once at game start from the Section types and
        /// parameters (DLV-014), or null when there is no map. Fixed for a game; its parameters are hashed as a digest.
        /// </summary>
        public Supply? Supply { get; }

        /// <summary>The Slow movement cap (P-SUP-10), or null when there is no map. Fixed for a game; not hashed.</summary>
        public MovementRules? MovementRules { get; }

        /// <summary>Territory radii (MAP-016, MAP-027), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameters are in the digest).</summary>
        public TerritoryRules? Territory { get; }

        /// <summary>Sight from owned locations (FOW-007, P-FOW-03), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameter is in the digest).</summary>
        public LocationSight? LocationSight { get; }

        /// <summary>Fog of war queries (FOW-004), built once at game start, or null when there is no map. Fixed for a game; not hashed.</summary>
        public FogOfWar? FogOfWar { get; }

        /// <summary>Brigade size limit (P-BRG-01, BRG-021), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameter is in the digest).</summary>
        public BrigadeRules? BrigadeRules { get; }

        /// <summary>Battle limits (P-DEP-02, DEP-005), or null when there is no map. Fixed for a game; not hashed (its parameter is in the digest).</summary>
        public BattleRules? BattleRules { get; }

        /// <summary>Brigade titles (BRG-030, P-TAG-01), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameter is in the digest).</summary>
        public BrigadeTitles? BrigadeTitles { get; }

        /// <summary>Upkeep outside territory (P-UPK-01, P-UPK-02), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameters are in the digest).</summary>
        public UpkeepRules? UpkeepRules { get; }

        /// <summary>The officer cooldown after a wipe-out (P-OFF-04). Null for a state without a campaign.</summary>
        public OfficerRules? OfficerRules { get; }

        /// <summary>The FOB upgrade cost (P-MAP-03), built once at game start, or null when there is no map. Fixed for a game; not hashed (its parameter is in the digest).</summary>
        public FobRules? FobRules { get; }

        /// <summary>HQ and FOB health values (MAP-032, MAP-038). Null for a state with no map.</summary>
        public BaseRules? BaseRules { get; }

        /// <summary>HQ bombardment values (P-BOM-03, P-BOM-04, P-BOM-06). Null for a state with no map. Fixed for a game; its parameters are in the digest.</summary>
        public BombardRules? BombardRules { get; }

        private readonly ParameterTable? _parameters;
        private AutoResolveBattle? _autoResolve;
        internal DefenderBonusRules DefenderBonusRules => new DefenderBonusRules(_parameters!);
        /// <summary>The auto-resolve values, read when first needed; a missing one is then an error (DLV-014). Needs a map.</summary>
        internal AutoResolveBattle AutoResolve => _autoResolve ??= new AutoResolveBattle(_parameters!, SectionTypes!);

        /// <summary>The latest auto-resolve's summary (BIN-023), or null. Read it with <see cref="AutoResolveSummary.For"/>.</summary>
        internal AutoResolveSummary? LastAutoResolve { get; set; }

        /// <summary>The Section types in use, or null when there is no map.</summary>
        public SectionTypeTable? SectionTypes { get; }

        /// <summary>Factions sorted by id.</summary>
        public IReadOnlyList<FactionState> Factions { get; } = new List<FactionState>();

        /// <summary>Locations sorted by id.</summary>
        public IReadOnlyList<LocationState> Locations => _locations;
        private List<LocationState> _locations = new List<LocationState>();

        /// <summary>Adds a location made in play (SUP-014: a Field depot), keeping the list sorted by id. May only be called from inside a command's Apply (DLV-013).</summary>
        internal void AddLocation(LocationState location)
        {
            var at = _locations.FindIndex(l => string.CompareOrdinal(l.Id, location.Id) > 0);
            _locations.Insert(at < 0 ? _locations.Count : at, location);
        }

        /// <summary>
        /// Bridges, sorted by column then row (MAP-054): the map's own plus any built in play. A bridge is terrain, not a location, so it
        /// is not in <see cref="Locations"/>. In the hash, only when there is one.
        /// </summary>
        public IReadOnlyList<HexCoord> Bridges => _bridges;
        private readonly List<HexCoord> _bridges = new List<HexCoord>();

        private readonly Dictionary<HexCoord, string> _bridgeBuilders = new Dictionary<HexCoord, string>();

        public bool HasBridge(HexCoord hex) => _bridges.Contains(hex);

        /// <summary>The Faction that built the bridge on this hex (MAP-057), or null for a bridge from the map or no bridge. Name only: every bridge is neutral.</summary>
        public string? BridgeBuilder(HexCoord hex) => _bridgeBuilders.TryGetValue(hex, out var f) ? f : null;

        /// <summary>
        /// Terrain factor for a Brigade entering the hex, or null when impassable (TRN-024): as <see cref="HexMap.TerrainCostFactor"/>,
        /// except a river hex with a bridge is passable at factor 1 (MAP-054). Enemy occupation (TRN-023) is checked elsewhere.
        /// </summary>
        public int? TerrainCostFactor(HexCoord hex)
        {
            if (Map == null) return null;
            if (Map.Contains(hex) && Map.TerrainAt(hex) == TerrainType.River && HasBridge(hex)) return 1;
            return Map.TerrainCostFactor(hex);
        }

        /// <summary>Why a bridge cannot be added on this hex, or null when it can (MAP-054): the hex must be a river hex without a bridge.</summary>
        internal string? CheckBridge(HexCoord hex)
        {
            if (Map == null) return "There is no map to build a bridge on";
            if (!Map.Contains(hex)) return "Hex " + hex + " is beyond the map edge";
            if (Map.TerrainAt(hex) != TerrainType.River) return "Hex " + hex + " is not a river hex (MAP-054)";
            if (HasBridge(hex)) return "Hex " + hex + " already has a bridge";
            return null;
        }

        /// <summary>Adds a bridge (MAP-054). May only be called from inside a command's Apply after <see cref="CheckBridge"/> passed (DLV-013); throws otherwise.</summary>
        internal void AddBridge(HexCoord hex, string? builder = null)
        {
            var problem = CheckBridge(hex);
            if (problem != null) throw new InvalidOperationException(problem);
            _bridges.Add(hex);
            if (builder != null) _bridgeBuilders[hex] = builder;
            _bridges.Sort((a, b) => { var (ac, ar) = a.ToOffset(); var (bc, br) = b.ToOffset(); return ac != bc ? ac.CompareTo(bc) : ar.CompareTo(br); });
        }

        /// <summary>
        /// Hexes with trenches, sorted by column then row (CRD-028). Trenches are a terrain feature: permanent and owned by no Faction.
        /// In the hash, only when there are any.
        /// </summary>
        public IReadOnlyList<HexCoord> Trenches => _trenches;
        private readonly List<HexCoord> _trenches = new List<HexCoord>();

        public bool HasTrenches(HexCoord hex) => _trenches.Contains(hex);

        /// <summary>Adds trenches to a hex without any (CRD-028). May only be called from inside a command's Apply (DLV-013).</summary>
        internal void AddTrenches(HexCoord hex)
        {
            _trenches.Add(hex);
            _trenches.Sort((a, b) => { var (ac, ar) = a.ToOffset(); var (bc, br) = b.ToOffset(); return ac != bc ? ac.CompareTo(bc) : ar.CompareTo(br); });
        }

        /// <summary>Brigades sorted by id. Ids start at 1.</summary>
        public IReadOnlyList<Brigade> Brigades => _brigades;
        private List<Brigade> _brigades = new List<Brigade>();

        /// <summary>The id the next new Brigade takes. It only goes up, so a disbanded Brigade's id is never used again (BRG-023, TEC-008). In the hash.</summary>
        internal int NextBrigadeId => _nextBrigadeId;
        private int _nextBrigadeId = 1;

        /// <summary>Takes the next never-used Brigade id. Whatever forms a Brigade later calls this. May only be called from inside a command's Apply (DLV-013).</summary>
        internal int TakeBrigadeId() => _nextBrigadeId++;

        /// <summary>Adds a formed Brigade. Whatever forms Brigades later calls this; until then tests use it to place extra Brigades. Take its id from <see cref="TakeBrigadeId"/>.</summary>
        internal void AddBrigade(Brigade brigade)
        {
            brigade.Number = ++Factions.Single(f => f.Id == brigade.Faction).BrigadesFormed; // SCR-020
            _brigades.Add(brigade);
        }

        /// <summary>
        /// Draws <paramref name="count"/> Section types at random from the standard roster (BRG-031, BRG-027): every type in the table,
        /// in id order, each draw one <see cref="SeededRandom.NextInt"/>. May only be called from inside a command's Apply (DLV-013).
        /// </summary>
        internal List<string> DrawSectionTypes(int count)
        {
            var roster = SectionTypes!.All.Select(t => t.Id).ToList();
            var drawn = new List<string>();
            for (var i = 0; i < count; i++) drawn.Add(roster[Random.NextInt(roster.Count)]);
            return drawn;
        }

        /// <summary>
        /// When every Faction has confirmed its starting Brigade the setup phase ends and turn 1 begins (BRG-038, TRN-005): the first
        /// player's start of turn and income run now, not at game creation. Call only from inside a command's Apply (DLV-013).
        /// </summary>
        internal void LeaveSetupIfDone()
        {
            if (!Factions.All(f => f.StartConfirmed)) return;
            foreach (var f in Factions) { f.StartConfirmed = false; f.StartOfficer = null; }
            InSetup = false;
            TurnPhases.BeginTurn(this, ActiveFaction!);
        }

        /// <summary>Takes an available officer to lead a new Brigade (BRG-007); a Generic Officer is not taken from anywhere (OFF-011). Check <see cref="OfficerRoster.IsAvailable"/> first, and call only from inside a command's Apply (DLV-013).</summary>
        internal void TakeOfficer(string faction, string officerId) => Officers.Take(faction, officerId);

        /// <summary>
        /// Removes one Section from a Brigade (the shared step for transfers and desertion). A Brigade left with 0 Sections
        /// is disbanded (BRG-023): it leaves <see cref="Brigades"/>, so its hex is free. When the player chose this, a named officer returns to the roster straight away; a Generic Officer does not (BRG-023, OFF-022).
        /// With <paramref name="wipedOut"/> (desertion took the last Section, UPK-004) the Brigade is wiped out instead: a named officer is wounded and returns after the P-OFF-04 cooldown (OFF-014, OFF-017). After forming there is no minimum size (BRG-020).
        /// May only be called from inside a command's Apply (DLV-013).
        /// </summary>
        internal void RemoveSectionFromBrigade(Brigade brigade, int sectionIndex, bool wipedOut = false)
        {
            brigade.RemoveSection(sectionIndex);
            if (brigade.Sections.Count == 0)
            {
                if (wipedOut) WipeOut(brigade);
                else
                {
                    _brigades.Remove(brigade);
                    Officers.Return(brigade.Faction, brigade.OfficerId);
                }
            }
        }

        /// <summary>
        /// OFF-017, OFF-020 (DEC-177): the countdown steps to start an officer on, so the owner goes without them for <paramref name="turns"/> further turns of their own. An officer who falls during the owner's
        /// own turn, before that turn ends, has the turn they fell in counted at its end, so it is added. The end-of-turn phase counts down before desertion, so a wipe-out by desertion needs nothing added.
        /// </summary>
        private int AwayTurns(string faction, int turns) => faction == ActiveFaction && Phase != TurnPhase.EndOfTurn ? turns + 1 : turns;

        /// <summary>Takes a destroyed Brigade off the map: a named officer is wounded and returns after the P-OFF-04 cooldown (UPK-004, OFF-014, OFF-017). May only be called from inside a command's Apply (DLV-013).</summary>
        internal void WipeOut(Brigade brigade)
        {
            _brigades.Remove(brigade);
            Officers.Wound(brigade.Faction, brigade.OfficerId, AwayTurns(brigade.Faction, OfficerRules!.WipeOutCooldown));
        }

        /// <summary>
        /// Wounds the named officer of a Brigade that survived the battle it fell in, for P-OFF-02 of the owner's turns (OFF-010,
        /// OFF-020). Until acting officers are built the Generic Officer leads (OFF-018, DEC-176). May only be called from inside a command's Apply (DLV-013).
        /// </summary>
        internal void WoundOfficer(Brigade brigade)
        {
            if (brigade.OfficerId == Officer.Generic) return;
            Officers.Wound(brigade.Faction, brigade.OfficerId, AwayTurns(brigade.Faction, OfficerRules!.WoundedTurns()));
            brigade.OfficerId = Officer.Generic;
        }

        /// <summary>
        /// Battles that have started and not been resolved (TRN-003, TRN-008, TRN-036). The battle result command ends one. In the hash, so replay must reproduce it (TEC-008).
        /// </summary>
        public IReadOnlyList<PendingBattle> Battles => _battles;
        private readonly List<PendingBattle> _battles = new List<PendingBattle>();
        internal void StartBattle(int attackerId, int defenderId)
            => _battles.Add(new PendingBattle(attackerId, defenderId, SupplyStateNow(attackerId), SupplyStateNow(defenderId))); // BIN-002
        /// <summary>Clears the battle attacked by this Brigade once it is settled. Call only from inside a command's Apply (DLV-013).</summary>
        internal void EndBattle(int attackerId)
        {
            _battles.RemoveAll(b => b.AttackerId == attackerId);
            LastAutoResolve = null; // BIN-023: a later battle replaces it, however it ends
        }
        /// <summary>Records the defender's choice or the attacker's answer (BIN-004, BIN-005). Call only from inside a command's Apply (DLV-013).</summary>
        internal void SetBattleMode(int attackerId, BattleMode mode)
        {
            var battle = _battles.Single(b => b.AttackerId == attackerId);
            battle.Mode = mode;
            if (mode == BattleMode.AutoResolveOffered) battle.AutoResolveOffered = true;
        }
        /// <summary>Records one side's reinforcement choice; null declines. Call only from inside a command's Apply (DLV-013).</summary>
        internal void SettleReinforcement(int attackerId, bool attackerSide, int? brigadeId)
        {
            var battle = _battles.Single(b => b.AttackerId == attackerId);
            var supply = brigadeId == null ? (SupplyState?)null : SupplyStateNow(brigadeId.Value); // BIN-002
            if (attackerSide) { battle.AttackerReinforcementSettled = true; battle.AttackerReinforcementId = brigadeId; battle.AttackerReinforcementSupply = supply; }
            else { battle.DefenderReinforcementSettled = true; battle.DefenderReinforcementId = brigadeId; battle.DefenderReinforcementSupply = supply; }
        }
        /// <summary>
        /// The pending battle attacked by this Brigade, if the Faction is one of its two sides. Null otherwise, so that to anyone else
        /// an enemy Brigade's battle reads exactly like an unknown Brigade id (FOW-016, FOW-021).
        /// </summary>
        internal PendingBattle? BattleSeenBy(string faction, int attackerId) => _battles.FirstOrDefault(battle =>
            battle.AttackerId == attackerId
            && _brigades.Any(b => (b.Id == battle.AttackerId || b.Id == battle.DefenderId) && b.Faction == faction));

        private SupplyState SupplyStateNow(int brigadeId) => Supply!.StateOf(_brigades.Single(b => b.Id == brigadeId));

        /// <summary>
        /// The one random source. All random draws in the simulation MUST come from here (TEC-012).
        /// Internal, so only commands can draw (DLV-013).
        /// </summary>
        internal SeededRandom Random { get; }

        /// <summary>
        /// Running SHA-256 over the accepted commands: each entry folds into the previous digest, so
        /// hashing the state costs the same however long the log is (TEC-008). Starts as 32 zero bytes.
        /// </summary>
        internal byte[] LogDigest { get; private set; } = new byte[32];

        public CommandLog Log { get; } = new CommandLog();

        /// <summary>Trivial value changed by the test commands.</summary>
        public long Tally { get; internal set; }

        private readonly Dictionary<string, List<EventEntry>> _events = new Dictionary<string, List<EventEntry>>();

        /// <summary>A Faction's event log, oldest first, copied (SCR-013). Derived from the commands applied, so not saved or hashed.</summary>
        internal IReadOnlyList<EventEntry> EventsFor(string faction)
            => _events.TryGetValue(faction, out var list) ? list.ToArray() : new EventEntry[0];

        /// <summary>
        /// The single apply path. Validates first; a rejected command changes nothing and is not logged.
        /// An accepted command is applied and then appended to the log.
        /// </summary>
        public CommandResult ApplyCommand(ICommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var reason = CheckTurn(command) ?? command.Validate(this);
            if (reason != null) return CommandResult.Reject(reason);
            var canonical = Encoding.UTF8.GetBytes(CommandJson.Canonical(command));
            var recorder = Map == null ? null : new EventRecorder(this);
            command.Apply(this);
            UpdateKnowledge();
            if (recorder != null)
                foreach (var (faction, entry) in recorder.Entries(command))
                {
                    if (!_events.TryGetValue(faction, out var list)) _events[faction] = list = new List<EventEntry>();
                    list.Add(entry);
                }
            Log.Append(command);
            LogDigest = Sha256(LogDigest, canonical);
            return CommandResult.Accept();
        }

        /// <summary>
        /// FOW-009, FOW-010: every Faction records the current owner and type of each location in its visible hexes, and
        /// leaves the others as last seen. Runs at game start and after every accepted command, so after the start-of-turn
        /// income and capture that EndTurn runs. Enemy Brigades are not remembered here, except the numbered labels and identified Sections (FOW-018, FOW-019).
        /// </summary>
        private void UpdateKnowledge()
        {
            if (Map == null || FogOfWar == null) return;
            foreach (var f in Factions) UpdateKnowledge(f.Id);
        }

        /// <summary>TRN-041: true when the Faction cannot see this hex now (FOW-004, FOW-005). A query.</summary>
        internal bool IsHidden(string faction, HexCoord hex) => FogOfWar != null && !FogOfWar.VisibleHexes(this, faction).Contains(hex);

        /// <summary>
        /// FOW-013: one Faction records what it sees now. A moving Brigade calls this for its own Faction after each hex it
        /// enters, so a location seen on the way is remembered although the move ends out of sight. Only that Faction's record
        /// changes (MUL-014). Called from Apply only, so a rejected move spots nothing.
        /// </summary>
        internal void UpdateKnowledge(string faction)
        {
            if (Map == null || FogOfWar == null) return;
            var f = Factions.First(x => x.Id == faction);
            // FOW-009, FOW-005, FOW-008 (DEC-130): what the Faction sees is remembered, a Recon reveal included, so it is kept after the reveal ends.
            var visible = new HashSet<HexCoord>(FogOfWar.VisibleHexes(this, faction));
            foreach (var l in Locations)
                if (visible.Contains(l.Position)) f.Remember(l.Id, l.Owner, l.Type);
            // CRD-028 (DEC-146): trenches seen in territory or sight range are remembered like a location.
            foreach (var trench in FogOfWar.TrenchesInView(this, faction, visible)) f.RememberTrenches(trench);
            // MAP-057, FOW-009: a spotted bridge's builder name is remembered. Map bridges have none, so nothing is kept for them.
            foreach (var bridge in _bridges)
                if (visible.Contains(bridge) && _bridgeBuilders.ContainsKey(bridge)) f.RememberBridge(bridge);
            // FOW-018: number each enemy Brigade in sight not yet labelled; lower id first when several appear at once.
            // A Brigade shown by a Recon reveal (FOW-005, FOW-012) is numbered like any other, and Recon never identifies it (FOW-017 below).
            foreach (var b in Brigades.Where(b => b.Faction != faction && visible.Contains(b.Position)).OrderBy(b => b.Id))
                f.Label(b.Id, b.Faction, Map?.FactionName(b.Faction) ?? b.Faction);
            // FOW-020, FOW-008: remember the hex of every enemy Brigade in view (sight or Recon), replacing the old one.
            foreach (var b in Brigades.Where(b => b.Faction != faction && visible.Contains(b.Position)))
                f.SeenAt(b.Id, b.Position);
            // FOW-020 (DEC-132): a remembered hex the viewer can see now, with the Brigade not on it (moved, disbanded or destroyed), is cleared.
            // The label and last-seen values stay.
            foreach (var kv in f.LastKnownHexes.ToList())
                if (visible.Contains(kv.Value) && !Brigades.Any(b => b.Id == kv.Key && b.Position.Equals(kv.Value)))
                    f.ForgetHex(kv.Key);
            // FOW-017, FOW-019: keep the Sections of each enemy Brigade within sight of one of this Faction's Brigades.
            foreach (var b in Brigades.Where(b => b.Faction != faction && FogOfWar.IsIdentified(this, faction, b)).OrderBy(b => b.Id))
                f.Identify(b);
        }

        /// <summary>
        /// TRN-006 and TRN-005: in a campaign only the active Faction may send commands, and a command that names a
        /// phase is accepted only in that phase. Runs before the command's own Validate. A state without a campaign has no turns.
        /// </summary>
        internal string? CheckTurn(ICommand command)
        {
            // MAP-004 (interim, BS1 Feature): once an HQ has fallen no command is accepted, whoever sends it.
            if (Winner != null) return "The game is over; " + Winner + " won (MAP-004)";
            if (IsDraw) return "The game is over; it is a draw (MAP-004, DEC-136)";
            // Keyed on the map, not on ActiveFaction: every campaign state has a map, so clearing ActiveFaction later
            // (e.g. at game over) must not switch the gate off.
            if (Map == null) return null;
            // BRG-038: during setup only the setup commands run, and each Faction sets up on its own, so there is no turn to wait for.
            var isSetup = command is ISetupCommand;
            if (InSetup)
            {
                if (!isSetup) return "The game is in the setup phase; every Faction must confirm its starting Brigade first (BRG-038)";
                if (!Factions.Any(f => f.Id == command.Issuer)) return "There is no Faction " + command.Issuer;
                return null;
            }
            if (command is ISetupOnlyCommand) return "The setup phase is over (BRG-038)";
            // BIN-014: while a battle is unsettled only its choices and its result run. Anything not marked as one is rejected.
            if (_battles.Count > 0 && !(command is IBattleResponseCommand))
                return "A battle is unsettled; only its choices and its result are accepted until it is settled (BIN-014)";
            // A battle starts during the attacker's turn (TRN-008), so the answers to it are not held to the turn order (BIN-009, BIN-010).
            var answersBattle = command is IBattleResponseCommand;
            if (!answersBattle && command.Issuer != ActiveFaction)
                return "It is not " + (command.Issuer.Length == 0 ? "an unnamed Faction" : command.Issuer) + "'s turn; the active Faction is " + ActiveFaction;
            if (!answersBattle && command.RequiredPhase != null && command.RequiredPhase != Phase)
                return "This command is only allowed in the " + command.RequiredPhase + " phase; the phase is " + Phase;
            // CRD-020, CRD-006, CRD-014: a hand over the limit must be discarded down before anything else is done.
            // Interim (BT1-321): the answers to a battle are exempt. Discard is rejected during a battle (BIN-014), so a side over the limit could otherwise never settle it.
            if (_cards != null && !answersBattle && !(command is DiscardCommand))
            {
                var held = Factions.FirstOrDefault(f => f.Id == command.Issuer)?.Hand.Count ?? 0;
                if (held > _handLimit)
                    return command.Issuer + " holds " + held + " Cards; discard down to " + _handLimit + " first (CRD-020)";
            }
            return null;
        }

        /// <summary>
        /// Rebuilds a state from a seed and a log. Throws <see cref="ReplayDivergenceException"/> if an entry
        /// is out of order (step is not its position) or a command is rejected.
        /// </summary>
        public static GameState Replay(ulong seed, CommandLog log, HexMap? map = null, SectionTypeTable? sectionTypes = null, ParameterTable? parameters = null, OfficerSetup? officers = null, CardTable? cards = null)
            => Replay(seed, log, map, sectionTypes, parameters, officers, true, null, cards);

        /// <summary>As the public Replay; <paramref name="startInSetup"/> false is the test seam.</summary>
        internal static GameState Replay(ulong seed, CommandLog log, HexMap? map, SectionTypeTable? sectionTypes, ParameterTable? parameters, OfficerSetup? officers, bool startInSetup, IReadOnlyDictionary<string, string>? seamLeaders = null, CardTable? cards = null, bool fromScenario = false)
        {
            var state = map == null ? new GameState(seed) : new GameState(seed, map, sectionTypes ?? throw new ArgumentNullException(nameof(sectionTypes)), parameters ?? throw new ArgumentNullException(nameof(parameters)), null, officers, startInSetup, seamLeaders, cards, fromScenario);
            for (int i = 0; i < log.Entries.Count; i++)
            {
                var entry = log.Entries[i];
                if (entry.Step != i)
                    throw new ReplayDivergenceException("Log entry at position " + i + " has step " + entry.Step);
                var result = state.ApplyCommand(entry.Command);
                if (!result.Accepted)
                    throw new ReplayDivergenceException("Command at step " + i + " was rejected: " + result.Reason);
            }
            return state;
        }

        /// <summary>
        /// Canonical text of the state content: fixed field order, invariant formatting, and the chained log
        /// digest standing in for the log. No dictionary order, object identity or per-process hash codes.
        /// </summary>
        public string CanonicalText()
        {
            var sb = new StringBuilder();
            sb.Append("weirdwar.state.v1\n");
            sb.Append("seed=").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("random=").Append(Random.Position.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("tally=").Append(Tally.ToString(CultureInfo.InvariantCulture)).Append('\n');
            // The map and Section types are fixed for a game, so they enter as one digest each (the text stays short).
            sb.Append("map=").Append(Map == null ? "none" : Map.Digest()).Append('\n');
            if (Map != null) sb.Append("parameters=").Append(_parametersDigest).Append('\n');
            sb.Append("sectiontypes=").Append(SectionTypes == null ? "none" : Hex(Sha256(Encoding.UTF8.GetBytes(SectionTypes.CanonicalText())))).Append('\n');
            // CMP-014, OFF-009: written only when on, so a game with it off hashes as before.
            if (IronOfficers) sb.Append("ironofficers\n");
            foreach (var f in Factions)
            {
                sb.Append("faction=").Append(f.Id).Append(" reserve=").Append(f.Reserve.ToString(CultureInfo.InvariantCulture))
                  .Append(" cp=").Append(f.Cp.ToString(CultureInfo.InvariantCulture));
                // Written only once a Brigade has been formed (SCR-020).
                if (f.BrigadesFormed > 0) sb.Append(" brigades=").Append(f.BrigadesFormed.ToString(CultureInfo.InvariantCulture));
                // Written only once the Faction has upgraded an FOB, so a game with none hashes as before (MAP-012).
                if (f.FobUpgrades > 0) sb.Append(" fobupgrades=").Append(f.FobUpgrades.ToString(CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            // Written only for a game with Card data, so a game without Cards hashes as before (CRD-003, TEC-019: ids only).
            if (_cards != null)
            {
                sb.Append("cards=").Append(Hex(Sha256(Encoding.UTF8.GetBytes(_cards.CanonicalText())))).Append('\n');
                foreach (var f in Factions)
                    sb.Append("cardstate=").Append(f.Id).Append(" deck=").Append(string.Join(",", f.Deck))
                      .Append(" hand=").Append(string.Join(",", f.Hand)).Append(" discard=").Append(string.Join(",", f.Discard)).Append('\n');
            }
            foreach (var l in Locations)
            {
                sb.Append("location=").Append(l.Id).Append(" owner=").Append(l.Owner ?? "-");
                // Written only for an upgraded location (MAP-012), so a game with none hashes as before.
                if (l.Upgraded) sb.Append(" fob");
                // Written only when below the maximum for its type (MAP-032), so a game with every base at full health hashes as before. An integer (TEC-019).
                if (BaseRules != null && l.Health != BaseRules.MaxHealth(l.Type)) sb.Append(" health=").Append(l.Health.ToString(CultureInfo.InvariantCulture));
                // Written only once the HQ has bombarded (BOM-012), so a game with no bombardment hashes as before.
                if (l.BombardReadyTurn > 0) sb.Append(" reload=").Append(l.BombardReadyTurn.ToString(CultureInfo.InvariantCulture));
                // Written only once the base has attacked (MAP-044), so a game with no base attack hashes as before.
                if (l.AttackedTurn > 0) sb.Append(" attacked=").Append(l.AttackedTurn.ToString(CultureInfo.InvariantCulture));
                // Written only while a capture is pending (TRN-009), so a game with none hashes as before.
                if (l.Capturing != null) sb.Append(" capturing=").Append(l.Capturing).Append(" brigade=").Append(l.CapturingBrigade?.ToString(CultureInfo.InvariantCulture) ?? "-");
                // Written only while Sabotage has paused the income (CRD-024), so a game with none hashes as before.
                if (l.IncomePaused) sb.Append(" paused");
                sb.Append('\n');
            }
            // Written only when there is a bridge, so a game with none hashes as before (MAP-054).
            foreach (var bridge in _bridges)
            {
                var (xc, xr) = bridge.ToOffset();
                sb.Append("bridge=").Append(xc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(xr.ToString(CultureInfo.InvariantCulture));
                // Written only for a bridge a Card built (MAP-057), so a map bridge hashes as before.
                if (_bridgeBuilders.TryGetValue(bridge, out var builder)) sb.Append(" builder=").Append(builder);
                sb.Append('\n');
            }
            // Written only when there are trenches, so a game with none hashes as before (CRD-028). A hex only: no owner.
            foreach (var trench in _trenches)
            {
                var (tc, tr) = trench.ToOffset();
                sb.Append("trench=").Append(tc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(tr.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            Officers.AppendCanonical(sb);
            // FOW-009: what each Faction has spotted, Factions by id then locations by id. Integers and text only (TEC-019).
            foreach (var f in Factions)
                foreach (var l in Locations)
                    if (f.KnownLocations.TryGetValue(l.Id, out var k))
                        sb.Append("known=").Append(f.Id).Append(' ').Append(l.Id).Append(" owner=").Append(k.Owner ?? "-").Append(" type=").Append(k.Type.ToString()).Append('\n');
            // CRD-028: the trenches each Faction has seen, Factions in the order above, then hexes. Written only once seen (TEC-019).
            foreach (var f in Factions)
                foreach (var trench in _trenches.Where(f.KnownTrenches.Contains))
                {
                    var (tc, tr) = trench.ToOffset();
                    sb.Append("knowntrench=").Append(f.Id).Append(' ').Append(tc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(tr.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
            // MAP-057: the Card-built bridges each Faction has spotted. Written only once seen (TEC-019).
            foreach (var f in Factions)
                foreach (var bridge in _bridges.Where(f.KnownBridges.Contains))
                {
                    var (kc, kr) = bridge.ToOffset();
                    sb.Append("knownbridge=").Append(f.Id).Append(' ').Append(kc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(kr.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
            // FOW-018: each viewer's enemy labels, viewers by Faction order then Brigade id. Integers and text only (TEC-019).
            foreach (var f in Factions)
                foreach (var kv in f.EnemyLabels.OrderBy(x => x.Key))
                    sb.Append("label=").Append(f.Id).Append(' ').Append(kv.Key.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(kv.Value.Faction).Append(' ').Append(kv.Value.Number.ToString(CultureInfo.InvariantCulture)).Append('\n');
            // FOW-020: the hex each viewer last saw each labelled enemy Brigade at. Written only once set. Integers only (TEC-019).
            foreach (var f in Factions)
                foreach (var kv in f.LastKnownHexes.OrderBy(x => x.Key))
                {
                    var (hc, hr) = kv.Value.ToOffset();
                    sb.Append("lastknown=").Append(f.Id).Append(' ').Append(kv.Key.ToString(CultureInfo.InvariantCulture)).Append(' ')
                      .Append(hc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(hr.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
            // FOW-019: the last-seen Sections of each identified enemy Brigade. Integers and text only (TEC-019).
            foreach (var f in Factions)
                foreach (var kv in f.IdentifiedBrigades.OrderBy(x => x.Key))
                    sb.Append("identified=").Append(f.Id).Append(' ').Append(kv.Key.ToString(CultureInfo.InvariantCulture))
                      .Append(" number=").Append(f.IdentifiedNumbers[kv.Key].ToString(CultureInfo.InvariantCulture)).Append(" sections=")
                      .Append(string.Join(",", kv.Value.Select(s => s.TypeId + ":" + s.Health.ToString(CultureInfo.InvariantCulture)))).Append('\n');
            if (Map != null) sb.Append("nextbrigade=").Append(_nextBrigadeId.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var b in Brigades)
            {
                sb.Append("brigade=").Append(b.Id.ToString(CultureInfo.InvariantCulture)).Append(" faction=").Append(b.Faction)
                  .Append(" number=").Append(b.Number.ToString(CultureInfo.InvariantCulture))
                  .Append(" sp=").Append(b.SP.ToString(CultureInfo.InvariantCulture)).Append(" sections=");
                for (var i = 0; i < b.Sections.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(b.Sections[i].TypeId).Append(':').Append(b.Sections[i].Health.ToString(CultureInfo.InvariantCulture));
                    // Written only during the turn it matters (BOM-034). The number is the Brigade that may still fire it, 0 for none.
                    if (b.Sections[i].UsedTurn == TurnNumber && TurnNumber > 0)
                        sb.Append("/used=").Append(b.Sections[i].UsedFromBrigadeId.ToString(CultureInfo.InvariantCulture));
                }
                // Written only for a named officer, so a game with Generic Officers hashes as before.
                if (b.OfficerId != Officer.Generic) sb.Append(" officer=").Append(b.OfficerId);
                var (bc, br) = b.Position.ToOffset();
                sb.Append(" at=").Append(bc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(br.ToString(CultureInfo.InvariantCulture));
                // Written only once a Card has raised the Brigade's maximum, so a game with none hashes as before (BRG-022).
                if (b.SectionBonus > 0) sb.Append(" bonus=").Append(b.SectionBonus.ToString(CultureInfo.InvariantCulture));
                // Written only once the Brigade has moved, so a game with no moves hashes as before (SUP-024 Slow cap).
                if (b.MovedHexes > 0)
                    sb.Append(" moved=").Append(b.MovedTurn.ToString(CultureInfo.InvariantCulture)).Append(':').Append(b.MovedHexes.ToString(CultureInfo.InvariantCulture));
                // Written only once the Brigade has limped (TRN-039), so a game with no limp hashes as before.
                if (b.LimpTurn > 0) sb.Append(" limp=").Append(b.LimpTurn.ToString(CultureInfo.InvariantCulture));
                // Written only once the Brigade has fought (TRN-031), so a game with no battle result hashes as before.
                if (b.FoughtTurn > 0) sb.Append(" fought=").Append(b.FoughtTurn.ToString(CultureInfo.InvariantCulture));
                // Written only once the Brigade has bombarded (BOM-011, BOM-023), so a game with no Brigade shot hashes as before.
                if (b.BombardedTurn > 0) sb.Append(" bombarded=").Append(b.BombardedTurn.ToString(CultureInfo.InvariantCulture));
                // Written only while a reload is unfired (BOM-023), so any other game hashes as before.
                if (b.ReloadedTurn > 0) sb.Append(" reloaded=").Append(b.ReloadedTurn.ToString(CultureInfo.InvariantCulture));
                // Written only when it is not P-MOR-01 (MOR-002, MOR-015), whose value is in the parameter digest. An integer (TEC-019).
                if (b.ChangedMorale != null && b.ChangedMorale != BattleRules!.DefaultMorale)
                    sb.Append(" morale=").Append(b.ChangedMorale.Value.ToString(CultureInfo.InvariantCulture));
                // Written only while a halted Forced march has unspent hexes (CRD-031), so any other game hashes as before.
                if (b.MarchHexesLeftIn(TurnNumber) > 0)
                    sb.Append(" march=").Append(b.MarchTurn.ToString(CultureInfo.InvariantCulture)).Append(':').Append(b.MarchHexesLeft.ToString(CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            // Written only while a Brigade is rolled and not confirmed (BRG-037), so a game with none hashes as before; the re-roll count only once above 0 (BRG-003).
            foreach (var f in Factions)
                if (f.PendingRoll != null)
                    // A Card's draw has no location (BRG-008): its line names the Card in place of "at=".
                    sb.Append("roll=").Append(f.Id).Append(f.PendingRoll.CardId == null ? " at=" + f.PendingRoll.LocationId : " card=" + f.PendingRoll.CardId).Append(" sections=").Append(string.Join(",", f.PendingRoll.SectionTypeIds))
                        .Append(f.PendingRoll.RerollCount > 0 ? " rerolls=" + f.PendingRoll.RerollCount.ToString(CultureInfo.InvariantCulture) : "").Append('\n');
            // Written only while a Faction holds free re-rolls from the Card (BRG-024), so a game with none hashes as before.
            foreach (var f in Factions)
                if (f.FreeRerolls > 0) sb.Append("freererolls=").Append(f.Id).Append(' ').Append(f.FreeRerolls.ToString(CultureInfo.InvariantCulture)).Append('\n');
            // Written only during the setup phase (BRG-038), so a started game hashes as before.
            if (InSetup)
            {
                sb.Append("setup=open\n");
                // DEM-007: matters only in setup, where it decides which commands run.
                if (FromScenario) sb.Append("scenario\n");
                foreach (var f in Factions)
                    if (f.StartOfficer != null || f.StartConfirmed)
                        sb.Append("setupfaction=").Append(f.Id).Append(" officer=").Append(f.StartOfficer ?? "-").Append(f.StartConfirmed ? " confirmed" : "").Append('\n');
            }
            // Written only while a battle is pending, so a game with none hashes as before (TRN-008).
            foreach (var battle in Battles)
            {
                sb.Append("battle=").Append(battle.AttackerId.ToString(CultureInfo.InvariantCulture)).Append(',').Append(battle.DefenderId.ToString(CultureInfo.InvariantCulture))
                    .Append(" supply=").Append(battle.AttackerSupply.ToString()).Append(',').Append(battle.DefenderSupply.ToString());
                // Written only once the defender has chosen (BIN-005), so an unanswered battle hashes as before.
                if (battle.Mode != BattleMode.Undecided) sb.Append(" mode=").Append(battle.Mode.ToString());
                // Written only when the attacker insisted against an offer (FOW-016); the other offer modes already imply it.
                if (battle.Mode == BattleMode.Fight && battle.AutoResolveOffered) sb.Append(" offered");
                // Written only once a side has settled its reinforcements (BIN-009, BIN-010), so an unanswered battle hashes as before.
                if (battle.AttackerReinforcementSettled) AppendReinforcement(sb, " attackerjoin=", battle.AttackerReinforcementId, battle.AttackerReinforcementSupply);
                if (battle.DefenderReinforcementSettled) AppendReinforcement(sb, " defenderjoin=", battle.DefenderReinforcementId, battle.DefenderReinforcementSupply);
                sb.Append('\n');
            }
            // Written only once a battle has been auto-resolved, so other games hash as before (BIN-023).
            LastAutoResolve?.AppendTo(sb);
            // Written only while a Recon reveal lasts (FOW-005, FOW-008), so a game with none hashes as before. Insertion order is the play order.
            foreach (var r in _reconReveals)
            {
                var (rc, rr) = r.Centre.ToOffset();
                sb.Append("recon=").Append(r.Faction).Append(" at=").Append(rc.ToString(CultureInfo.InvariantCulture)).Append(',').Append(rr.ToString(CultureInfo.InvariantCulture))
                  .Append(" until=").Append(r.UntilTurn.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            // Written only once the game is over (MAP-004), so a game still on hashes as before.
            if (Winner != null) sb.Append("winner=").Append(Winner).Append('\n');
            if (IsDraw) sb.Append("draw\n");
            if (ActiveFaction != null)
                sb.Append("turn=").Append(TurnNumber.ToString(CultureInfo.InvariantCulture)).Append(" active=").Append(ActiveFaction)
                  .Append(" phase=").Append(Phase.ToString()).Append('\n');
            sb.Append("log=").Append(Log.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("digest=").Append(Hex(LogDigest)).Append('\n');
            return sb.ToString();
        }

        private static void AppendReinforcement(StringBuilder sb, string key, int? brigadeId, SupplyState? supply)
        {
            sb.Append(key);
            if (brigadeId == null) sb.Append("none");
            else sb.Append(brigadeId.Value.ToString(CultureInfo.InvariantCulture)).Append(':').Append(supply.ToString());
        }

        /// <summary>SHA-256 of <see cref="CanonicalText"/> (UTF-8), as lowercase hex.</summary>
        public string ComputeHash()
        {
            return Hex(Sha256(Encoding.UTF8.GetBytes(CanonicalText())));
        }

        private static byte[] Sha256(byte[] first, byte[]? second = null)
        {
            using (var sha = SHA256.Create())
            {
                var data = new byte[first.Length + (second?.Length ?? 0)];
                Buffer.BlockCopy(first, 0, data, 0, first.Length);
                if (second != null) Buffer.BlockCopy(second, 0, data, first.Length, second.Length);
                return sha.ComputeHash(data);
            }
        }

        private static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
