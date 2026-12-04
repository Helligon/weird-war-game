using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>The damage of one hit (HIE-011, HIE-013, HIE-014). P-HIE-03 is read by parameter ID (DLV-014).</summary>
    public sealed class HitRules
    {
        private readonly decimal _ordinaryAgainstArmoured;

        public HitRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            _ordinaryAgainstArmoured = parameters.GetDecimal("P-HIE-03");
            if (_ordinaryAgainstArmoured < 0 || _ordinaryAgainstArmoured > 1)
                throw new ParameterFormatException("P-HIE-03 must be a fraction from 0 to 1 (TEC-018).");
        }

        /// <summary>
        /// The exact, unrounded damage of a hit that gets through. <paramref name="defenceBonus"/> is extra defence as a
        /// fraction (10 percentage points is 0.10), added to the target's own (HIE-014). Never below 0.
        /// </summary>
        public decimal Damage(decimal hitDamage, WeaponKind weapon, SectionType target, decimal defenceBonus = 0m)
        {
            if (weapon == WeaponKind.Ordinary && target.Target == TargetKind.Armoured) hitDamage *= _ordinaryAgainstArmoured;
            return hitDamage * Math.Max(0m, 1m - (target.Defence + defenceBonus));
        }
    }
}
