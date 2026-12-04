using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Upkeep (UPK-001, UPK-002, UPK-003, UPK-007, UPK-008, UPK-011). Built once at game start from the parameters (DLV-014),
    /// so a missing or malformed value fails at game start:
    ///   P-UPK-01: upkeep inside territory (UPK-001).
    ///   P-UPK-02: upkeep outside territory per title, as "infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2" (TEC-017). Every title needs a value.
    ///   P-UPK-03: desertion health loss range as shares of a Section's maximum health, "min=0.10 max=0.20" (TEC-017, TEC-018) (UPK-005).
    /// No modifiers are built (UPK-011 says "possible modifiers", none is decided).
    /// </summary>
    public sealed class UpkeepRules
    {
        private readonly int _inside;
        private readonly Dictionary<BrigadeTitle, int> _outside = new Dictionary<BrigadeTitle, int>();
        private readonly decimal _desertionMin;
        private readonly decimal _desertionMax;

        public UpkeepRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            _inside = parameters.GetInt("P-UPK-01");
            if (_inside < 0) throw new ParameterFormatException("P-UPK-01 = " + _inside + " must not be negative.");
            var v = parameters.GetKeyedInts("P-UPK-02", "infantry", "artillery", "heavy", "support", "strange", "combined");
            foreach (var kv in v)
                if (kv.Value < 0) throw new ParameterFormatException("P-UPK-02: '" + kv.Key + "' must not be negative.");
            _outside[BrigadeTitle.Infantry] = v["infantry"];
            _outside[BrigadeTitle.Artillery] = v["artillery"];
            _outside[BrigadeTitle.Heavy] = v["heavy"];
            _outside[BrigadeTitle.Support] = v["support"];
            _outside[BrigadeTitle.Strange] = v["strange"];
            _outside[BrigadeTitle.Combined] = v["combined"];
            var text = parameters.Get("P-UPK-03");
            var pairs = text.Split(' ');
            var shares = new decimal[2];
            var keys = new[] { "min", "max" };
            for (var i = 0; i < 2; i++)
            {
                var kv = pairs.Length == 2 ? pairs[i].Split('=') : new string[0];
                if (kv.Length != 2 || kv[0] != keys[i]
                    || !decimal.TryParse(kv[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out shares[i]))
                    throw new ParameterFormatException("P-UPK-03 = '" + text + "' must be key=number pairs for: min max in that order, single-spaced.");
            }
            _desertionMin = shares[0];
            _desertionMax = shares[1];
            if (_desertionMin <= 0 || _desertionMax > 1 || _desertionMin > _desertionMax)
                throw new ParameterFormatException("P-UPK-03 = '" + text + "' must satisfy 0 < min <= max <= 1.");
        }

        /// <summary>The SP a Brigade of this title pays at the end of its owner's turn, inside or outside territory (UPK-001, UPK-011). A Brigade with no Sections pays nothing.</summary>
        public int UpkeepOf(BrigadeTitle title, bool insideTerritory)
            => insideTerritory ? _inside : title == BrigadeTitle.None ? 0 : _outside[title];

        /// <summary>
        /// UPK-008: takes upkeep from each Brigade of <paramref name="faction"/>, from the Brigade's own SP only (UPK-007), never below 0 (SUP-006).
        /// A Brigade that cannot pay in full pays what it has. Territory is MAP-027 territory (UPK-003). Runs only inside a command's Apply.
        /// </summary>
        internal void Apply(GameState state, string faction)
        {
            var territory = new HashSet<HexCoord>(state.Territory!.HexesOf(state, faction));
            foreach (var b in state.Brigades.Where(x => x.Faction == faction))
                b.SP -= Paid(state, b, territory);
        }

        /// <summary>The SP this Brigade actually pays: its upkeep, capped at the SP it has (UPK-007, SUP-006). The one place both the End phase and the projection take it from.</summary>
        private int Paid(GameState state, Brigade b, HashSet<HexCoord> territory)
            => Math.Min(b.SP, UpkeepOf(state.BrigadeTitles!.TitleOf(b), territory.Contains(b.Position)));

        /// <summary>
        /// UPK-012: what the end of <paramref name="faction"/>'s turn will cost, read from the same functions as the End phase so the two
        /// cannot differ. Read-only: nothing is changed and no random draw is made. <see cref="UpkeepProjection.TotalSp"/> is the SP the
        /// Faction's Brigades pay; <see cref="UpkeepProjection.DesertingBrigades"/> lists, in list order, those left at 0 SP after upkeep (UPK-004, UPK-009).
        /// </summary>
        public UpkeepProjection Project(GameState state, string faction)
        {
            var territory = new HashSet<HexCoord>(state.Territory!.HexesOf(state, faction));
            var byBrigade = new List<BrigadeUpkeep>();
            var deserting = new List<int>();
            foreach (var b in state.Brigades.Where(x => x.Faction == faction))
            {
                var paid = Paid(state, b, territory);
                byBrigade.Add(new BrigadeUpkeep(b.Id, paid));
                if (b.SP - paid == 0) deserting.Add(b.Id);
            }
            return new UpkeepProjection(byBrigade, deserting);
        }

        /// <summary>
        /// The whole numbers a Section of this maximum health may lose to desertion, both ends included (UPK-005, DEC-126):
        /// ceil(min x maximum) to ceil(max x maximum). Exact decimal arithmetic (TEC-008, TEC-018); at least 1 because min is above 0.
        /// </summary>
        internal (int Lower, int Upper) LossRange(int maxHealth)
            => ((int)Math.Ceiling(maxHealth * _desertionMin), (int)Math.Ceiling(maxHealth * _desertionMax));

        /// <summary>One seeded draw, even over <see cref="LossRange"/> (UPK-005). A range of one number still takes its draw, so the sequence does not depend on the data.</summary>
        internal int LossFor(int maxHealth, SeededRandom random)
        {
            var (lower, upper) = LossRange(maxHealth);
            return lower + random.NextInt(upper - lower + 1);
        }

        /// <summary>
        /// UPK-004, UPK-009, UPK-010: each Brigade of <paramref name="faction"/> left at 0 SP suffers desertion. Every Section loses its
        /// own amount, one seeded draw each, Brigades in list order and Sections in index order (TEC-008, MUL-014). A Section whose
        /// health is no more than its loss is removed; a Brigade left with no Sections is wiped out and disbanded, and its named officer is wounded (UPK-004, BRG-023, OFF-014). Runs after upkeep, so a
        /// Brigade that just paid its last SP, could not pay, or already had 0 SP all count. Only inside a command's Apply.
        /// </summary>
        internal void Desert(GameState state, string faction)
        {
            foreach (var b in state.Brigades.Where(x => x.Faction == faction && x.SP == 0).ToList())
            {
                var losses = new int[b.Sections.Count];
                for (var i = 0; i < losses.Length; i++)
                    losses[i] = LossFor(state.SectionTypes!.Get(b.Sections[i].TypeId).Health, state.Random);
                for (var i = losses.Length - 1; i >= 0; i--)
                {
                    if (b.Sections[i].Health <= losses[i]) state.RemoveSectionFromBrigade(b, i, wipedOut: true);
                    else b.Sections[i].Health -= losses[i];
                }
            }
        }
    }

    /// <summary>The SP one Brigade pays at the end of its owner's turn.</summary>
    public sealed class BrigadeUpkeep
    {
        public BrigadeUpkeep(int brigadeId, int sp) { BrigadeId = brigadeId; Sp = sp; }
        public int BrigadeId { get; }
        public int Sp { get; }
    }

    /// <summary>The upkeep projection for one Faction (UPK-012).</summary>
    public sealed class UpkeepProjection
    {
        public UpkeepProjection(IReadOnlyList<BrigadeUpkeep> byBrigade, IReadOnlyList<int> desertingBrigades)
        {
            ByBrigade = byBrigade;
            TotalSp = byBrigade.Sum(b => b.Sp);
            DesertingBrigades = desertingBrigades;
        }

        /// <summary>What each of the Faction's Brigades pays from its own SP (UPK-007, SCR-025), in list order.</summary>
        public IReadOnlyList<BrigadeUpkeep> ByBrigade { get; }

        /// <summary>The SP the Faction's Brigades pay at the end of this turn.</summary>
        public int TotalSp { get; }

        /// <summary>The ids of Brigades that will be at 0 SP after upkeep, so will suffer desertion.</summary>
        public IReadOnlyList<int> DesertingBrigades { get; }
    }
}
