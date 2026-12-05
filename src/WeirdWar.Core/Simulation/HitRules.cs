using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>The damage of one hit (HIE-011, HIE-013, HIE-014). P-HIE-03 is read by parameter ID (DLV-014).</summary>
    public sealed class HitRules
    {
        private readonly decimal _ordinaryAgainstArmoured;

        /// <summary>P-HIE-03 as the battle's number type (MUL-016).</summary>
        internal Battle.Fixed ArmourShare => ToFixed(_ordinaryAgainstArmoured);

        /// <summary>A data fraction as fixed-point, rounded toward zero. Decimal arithmetic is the same on every platform.</summary>
        internal static Battle.Fixed ToFixed(decimal fraction) => Battle.Fixed.FromRaw((long)(fraction * Battle.Fixed.One.Raw));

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
            if (hitDamage < 0) throw new ArgumentOutOfRangeException(nameof(hitDamage));
            if (defenceBonus < 0) throw new ArgumentOutOfRangeException(nameof(defenceBonus));
            if (weapon == WeaponKind.Ordinary && target.Target == TargetKind.Armoured) hitDamage *= _ordinaryAgainstArmoured;
            return hitDamage * Math.Max(0m, 1m - (target.Defence + defenceBonus));
        }

        /// <summary>
        /// The health a hit takes off (BIN-028): <see cref="Damage"/> to the nearest whole point, halves up, and at least 1
        /// for a hit that gets through, however high the defence. No damage to deal, or a P-HIE-03 of 0 against armour, is 0.
        /// </summary>
        public int WholeDamage(decimal hitDamage, WeaponKind weapon, SectionType target, decimal defenceBonus = 0m)
        {
            var exact = Damage(hitDamage, weapon, target, defenceBonus);
            var stopped = weapon == WeaponKind.Ordinary && target.Target == TargetKind.Armoured && _ordinaryAgainstArmoured == 0;
            if (hitDamage == 0 || stopped) return 0;
            return Math.Max(1, (int)Math.Round(exact, MidpointRounding.AwayFromZero));
        }
    }
}
