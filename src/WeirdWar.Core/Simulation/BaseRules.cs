using System;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// HQ and FOB health and its recovery (MAP-032, MAP-038). Read at construction by parameter ID (DLV-014), so a missing or
    /// malformed value fails at game start. P-MAP-09 as "hq=40 fob=20": the maximum health of each type. P-MAP-11: the share of
    /// maximum health a base recovers each turn, as a fraction. Supply, Major and Command STs have no health (MAP-032).
    /// </summary>
    public sealed class BaseRules
    {
        private readonly int _hq, _fob;
        private readonly decimal _recovery;

        public BaseRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var v = parameters.GetKeyedInts("P-MAP-09", "hq", "fob");
            foreach (var kv in v)
                if (kv.Value < 1) throw new ParameterFormatException("P-MAP-09: '" + kv.Key + "' = " + kv.Value + " must be at least 1 (MAP-032).");
            _hq = v["hq"]; _fob = v["fob"];
            _recovery = parameters.GetDecimal("P-MAP-11");
            if (_recovery <= 0m || _recovery > 1m) throw new ParameterFormatException("P-MAP-11 = " + _recovery + " must be above 0 and at most 1 (MAP-038, TEC-018).");
        }

        /// <summary>True for the types that have health: HQ and FOB (MAP-032).</summary>
        public static bool HasHealth(LocationType type) => type == LocationType.Hq || type == LocationType.Fob;

        /// <summary>The maximum health of a type, or 0 for a type with no health (MAP-032).</summary>
        public int MaxHealth(LocationType type) => type == LocationType.Hq ? _hq : type == LocationType.Fob ? _fob : 0;

        /// <summary>Health gained per turn: P-MAP-11 of the maximum, rounded up, at least 1 (MAP-038).</summary>
        public int Gain(LocationType type)
        {
            var gain = (int)Math.Ceiling(_recovery * MaxHealth(type));
            return gain < 1 ? 1 : gain;
        }

        /// <summary>Recovers one base, never above its maximum (MAP-038).</summary>
        internal void Recover(LocationState l)
        {
            var max = MaxHealth(l.Type);
            if (max == 0 || l.Health >= max) return;
            l.Health = Math.Min(max, l.Health + Gain(l.Type));
        }
    }
}
