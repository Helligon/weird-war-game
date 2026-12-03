using System;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// Bombardment values, read at game start by parameter ID (DLV-014): P-BOM-03 SP cost (BOM-024), P-BOM-04 cooldown in the
    /// owner's turns (BOM-012) and P-BOM-06 HQ range in hexes (BOM-003), each a whole number of at least 1. P-BOM-01, written "fieldgun=5",
    /// is the field gun's range (BOM-009). P-BOM-03, written "hq=2 fieldgun=2", is the SP cost of a shot by each shooter. P-BOM-02, written
    /// "damage=6 morale=10 fieldgun=4" (TEC-017), is the HQ's damage in health points, the fall in base morale in percentage points for either
    /// shooter (BOM-015) and the damage of each surviving field gun Section (BOM-008, BOM-032). P-BOM-05 is the share of it taken off on an ST (BOM-014), HQ or FOB (BOM-025) and P-MAP-07 the further share taken off on a
    /// Major ST (MAP-029), both fractions above 0 and below 1 (TEC-018).
    /// </summary>
    public sealed class BombardRules
    {
        /// <summary>The Section type id of the field gun (ROS-008), the only Artillery type with a range so far (P-BOM-01).</summary>
        public const string FieldGunTypeId = "field-gun";

        public BombardRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Cooldown = AtLeastOne(parameters, "P-BOM-04");
            HqRange = AtLeastOne(parameters, "P-BOM-06");
            FieldGunRange = Keyed(parameters, "P-BOM-01", "fieldgun")["fieldgun"];
            var cost = Keyed(parameters, "P-BOM-03", "hq", "fieldgun");
            HqSpCost = cost["hq"];
            FieldGunSpCost = cost["fieldgun"];
            var effect = Keyed(parameters, "P-BOM-02", "damage", "morale", "fieldgun");
            Damage = effect["damage"];
            MoraleLoss = effect["morale"];
            FieldGunDamage = effect["fieldgun"];
            _stReduction = Share(parameters, "P-BOM-05");
            _majorDefence = Share(parameters, "P-MAP-07");
        }

        private readonly decimal _stReduction, _majorDefence;

        /// <summary>SP an HQ's shot takes from the reserve (BOM-012, BOM-024).</summary>
        public int HqSpCost { get; }
        public int Cooldown { get; }
        public int HqRange { get; }

        /// <summary>The damage of an HQ's shot.</summary>
        public int Damage { get; }

        public int FieldGunRange { get; }

        /// <summary>SP a Brigade's shot takes from its own SP, however many gun Sections it has (BOM-010, BOM-032).</summary>
        public int FieldGunSpCost { get; }

        /// <summary>Damage each surviving field gun Section adds to a Brigade's shot, whatever its health (BOM-008, BOM-032).</summary>
        public int FieldGunDamage { get; }

        /// <summary>Percentage points of base morale a bombarded Brigade loses, never reduced by where it stands (BOM-015, BOM-027).</summary>
        public int MoraleLoss { get; }

        /// <summary>
        /// The damage to a Brigade standing on <paramref name="on"/>, or in a hex with no location when null. On a Major ST the two
        /// reductions multiply. Rounded down once at the end, so an ST always takes less than the open (BOM-014, MAP-029, TEC-019).
        /// An HQ or FOB counts as an ST for the reduction (BOM-025). <paramref name="trenches"/> give the ordinary ST share (BOM-028),
        /// once only: they add nothing on a hex whose ST or base already reduces the damage. This is the Brigade's damage; a base itself takes the
        /// whole <paramref name="shot"/>, which is <see cref="Damage"/> when not given (an HQ's shot).
        /// </summary>
        public int DamageOn(LocationType? on, bool trenches, int? shot = null)
        {
            decimal damage = shot ?? Damage;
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

        private static System.Collections.Generic.Dictionary<string, int> Keyed(ParameterTable parameters, string id, params string[] keys)
        {
            var values = parameters.GetKeyedInts(id, keys);
            foreach (var kv in values)
                if (kv.Value < 1) throw new ParameterFormatException(id + ": '" + kv.Key + "' = " + kv.Value + " must be at least 1.");
            return values;
        }

        private static int AtLeastOne(ParameterTable parameters, string id)
        {
            var v = parameters.GetInt(id);
            if (v < 1) throw new ParameterFormatException(id + " = " + v + " must be at least 1.");
            return v;
        }
    }
}
