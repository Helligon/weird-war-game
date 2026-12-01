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
    ///   P-UPK-03: desertion health loss as a share of a Section's maximum health, "min=0.10 max=0.20" (TEC-017, TEC-018) (UPK-005).
    /// No modifiers are built (UPK-011 says "possible modifiers", none is decided).
    /// </summary>
    public sealed class UpkeepRules
    {
        private readonly int _inside;
        private readonly Dictionary<BrigadeTitle, int> _outside = new Dictionary<BrigadeTitle, int>();
        private readonly decimal _desertionMin;
        private readonly decimal _desertionMax;

        /// <summary>
        /// How finely the share is drawn: the seeded source gives a whole number from 0 to this value, and the share is min plus that
        /// fraction of (max minus min). A fixed implementation detail of "drawn evenly", not a game value.
        /// </summary>
        private const int DrawSteps = 10000;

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
            {
                var due = UpkeepOf(state.BrigadeTitles!.TitleOf(b), territory.Contains(b.Position));
                b.SP = Math.Max(0, b.SP - due);
            }
        }

        /// <summary>
        /// The health a Section of this maximum health loses to desertion for a draw of 0 to <see cref="DrawSteps"/> (UPK-005):
        /// a share of the maximum, rounded up, so at least 1. Exact decimal arithmetic (TEC-008).
        /// </summary>
        internal int LossFor(int maxHealth, int draw)
        {
            var share = _desertionMin + (_desertionMax - _desertionMin) * draw / DrawSteps;
            return Math.Max(1, (int)Math.Ceiling(maxHealth * share));
        }

        /// <summary>
        /// UPK-004, UPK-009, UPK-010: each Brigade of <paramref name="faction"/> left at 0 SP suffers desertion. Every Section loses its
        /// own amount, one seeded draw each, Brigades in list order and Sections in index order (TEC-008, MUL-014). A Section whose
        /// health is no more than its loss is removed; a Brigade left with no Sections is disbanded (BRG-023). Runs after upkeep, so a
        /// Brigade that just paid its last SP, could not pay, or already had 0 SP all count. Only inside a command's Apply.
        /// </summary>
        internal void Desert(GameState state, string faction)
        {
            foreach (var b in state.Brigades.Where(x => x.Faction == faction && x.SP == 0).ToList())
            {
                var losses = new int[b.Sections.Count];
                for (var i = 0; i < losses.Length; i++)
                    losses[i] = LossFor(state.SectionTypes!.Get(b.Sections[i].TypeId).Health, state.Random.NextInt(DrawSteps + 1));
                for (var i = losses.Length - 1; i >= 0; i--)
                {
                    if (b.Sections[i].Health <= losses[i]) state.RemoveSectionFromBrigade(b, i);
                    else b.Sections[i].Health -= losses[i];
                }
            }
        }
    }
}
