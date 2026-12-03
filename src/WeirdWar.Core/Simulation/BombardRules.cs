using System;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// HQ bombardment values, read at game start by parameter ID (DLV-014): P-BOM-03 SP cost (BOM-024), P-BOM-04 cooldown in the
    /// owner's turns (BOM-012) and P-BOM-06 range in hexes (BOM-003), each a whole number of at least 1. P-BOM-02, written "damage=6 morale=10"
    /// (TEC-017), is the damage in health points and the fall in base morale in percentage points (BOM-015). P-BOM-05 is the share of it taken off on an ST (BOM-014), HQ or FOB (BOM-025) and P-MAP-07 the further share taken off on a
    /// Major ST (MAP-029), both fractions above 0 and below 1 (TEC-018).
    /// </summary>
    public sealed class BombardRules
    {
        public BombardRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            SpCost = AtLeastOne(parameters, "P-BOM-03");
            Cooldown = AtLeastOne(parameters, "P-BOM-04");
            Range = AtLeastOne(parameters, "P-BOM-06");
            var effect = parameters.GetKeyedInts("P-BOM-02", "damage", "morale");
            foreach (var kv in effect)
                if (kv.Value < 1) throw new ParameterFormatException("P-BOM-02: '" + kv.Key + "' = " + kv.Value + " must be at least 1.");
            Damage = effect["damage"];
            MoraleLoss = effect["morale"];
            _stReduction = Share(parameters, "P-BOM-05");
            _majorDefence = Share(parameters, "P-MAP-07");
        }

        private readonly decimal _stReduction, _majorDefence;

        public int SpCost { get; }
        public int Cooldown { get; }
        public int Range { get; }
        public int Damage { get; }

        /// <summary>Percentage points of base morale a bombarded Brigade loses, never reduced by where it stands (BOM-015, BOM-027).</summary>
        public int MoraleLoss { get; }

        /// <summary>
        /// The damage to a Brigade standing on <paramref name="on"/>, or in a hex with no location when null. On a Major ST the two
        /// reductions multiply. Rounded down once at the end, so an ST always takes less than the open (BOM-014, MAP-029, TEC-019).
        /// An HQ or FOB counts as an ST for the reduction (BOM-025). <paramref name="trenches"/> give the ordinary ST share (BOM-028),
        /// once only: they add nothing on a hex whose ST or base already reduces the damage. This is the Brigade's damage; a base itself takes <see cref="Damage"/>.
        /// </summary>
        public int DamageOn(LocationType? on, bool trenches)
        {
            decimal damage = Damage;
            if (trenches || on == LocationType.Supply || on == LocationType.Command || on == LocationType.Major
            || on == LocationType.Hq || on == LocationType.Fob) damage *= 1 - _stReduction;
            if (on == LocationType.Major) damage *= 1 - _majorDefence;
            return (int)Math.Floor(damage);
        }

        private static decimal Share(ParameterTable parameters, string id)
        {
            var v = parameters.GetDecimal(id);
            if (v <= 0m || v >= 1m) throw new ParameterFormatException(id + " = " + v + " must be above 0 and below 1 (TEC-018).");
            return v;
        }

        private static int AtLeastOne(ParameterTable parameters, string id)
        {
            var v = parameters.GetInt(id);
            if (v < 1) throw new ParameterFormatException(id + " = " + v + " must be at least 1.");
            return v;
        }
    }
}
