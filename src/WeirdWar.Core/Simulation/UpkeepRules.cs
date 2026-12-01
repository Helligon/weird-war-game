using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Upkeep (UPK-001, UPK-002, UPK-003, UPK-007, UPK-008, UPK-011). Built once at game start from the parameters (DLV-014),
    /// so a missing or malformed value fails at game start:
    ///   P-UPK-01: upkeep inside territory (UPK-001).
    ///   P-UPK-02: upkeep outside territory per title, as "infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2" (TEC-017). Every title needs a value.
    /// No modifiers are built (UPK-011 says "possible modifiers", none is decided). Desertion (UPK-004) is a later Story.
    /// </summary>
    public sealed class UpkeepRules
    {
        private readonly int _inside;
        private readonly Dictionary<BrigadeTitle, int> _outside = new Dictionary<BrigadeTitle, int>();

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
    }
}
