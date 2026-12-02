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
        private readonly decimal _recovery, _brigadeHealing;

        public BaseRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var v = parameters.GetKeyedInts("P-MAP-09", "hq", "fob");
            foreach (var kv in v)
                if (kv.Value < 1) throw new ParameterFormatException("P-MAP-09: '" + kv.Key + "' = " + kv.Value + " must be at least 1 (MAP-032).");
            _hq = v["hq"]; _fob = v["fob"];
            _recovery = parameters.GetDecimal("P-MAP-11");
            if (_recovery <= 0m || _recovery > 1m) throw new ParameterFormatException("P-MAP-11 = " + _recovery + " must be above 0 and at most 1 (MAP-038, TEC-018).");
            _brigadeHealing = parameters.GetDecimal("P-MAP-12");
            if (_brigadeHealing <= 0m || _brigadeHealing > 1m) throw new ParameterFormatException("P-MAP-12 = " + _brigadeHealing + " must be above 0 and at most 1 (MAP-039, TEC-018).");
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

        /// <summary>Health a repair Card restores: its share of the maximum, rounded up, at least 1 (MAP-040; the rounding is the Feature's interim).</summary>
        public int RepairAmount(LocationType type, decimal share)
        {
            var amount = (int)Math.Ceiling(share * MaxHealth(type));
            return amount < 1 ? 1 : amount;
        }

        /// <summary>Recovers one base, never above its maximum (MAP-038).</summary>
        internal void Recover(LocationState l)
        {
            var max = MaxHealth(l.Type);
            if (max == 0 || l.Health >= max) return;
            l.Health = Math.Min(max, l.Health + Gain(l.Type));
        }

        /// <summary>
        /// Heals a Brigade on a friendly HQ or FOB (MAP-039): P-MAP-12 of its maximum total health, rounded up, at least 1, spread over
        /// its Sections as whole numbers (BRG-041). Each Section takes an even share, capped at its damage. The leftover and any points a
        /// nearly full Section could not take go one each to the most damaged Sections that still have room, ties by Section order, until
        /// none is left or all are full. No random draw.
        /// </summary>
        internal void Heal(Brigade b, SectionTypeTable types)
        {
            var n = b.Sections.Count;
            if (n == 0) return;
            var max = new int[n];
            var total = 0;
            for (var i = 0; i < n; i++) { max[i] = types.Get(b.Sections[i].TypeId).Health; total += max[i]; }
            var amount = (int)Math.Ceiling(_brigadeHealing * total);
            if (amount < 1) amount = 1;
            var share = amount / n;
            var pool = amount;
            for (var i = 0; i < n; i++)
            {
                var take = Math.Min(share, max[i] - b.Sections[i].Health);
                if (take < 0) take = 0;
                b.Sections[i].Health += take;
                pool -= take;
            }
            while (pool > 0)
            {
                var order = new System.Collections.Generic.List<int>();
                for (var i = 0; i < n; i++) if (b.Sections[i].Health < max[i]) order.Add(i);
                if (order.Count == 0) return;
                // Most damaged first; List.Sort is not stable, so the Section index is the tie-break.
                order.Sort((x, y) =>
                {
                    var c = (max[y] - b.Sections[y].Health).CompareTo(max[x] - b.Sections[x].Health);
                    return c != 0 ? c : x.CompareTo(y);
                });
                foreach (var i in order)
                {
                    if (pool == 0) break;
                    b.Sections[i].Health++;
                    pool--;
                }
            }
        }
    }
}
