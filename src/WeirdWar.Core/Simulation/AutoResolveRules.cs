using System;
using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    internal enum AutoResolveOutcome { FirstWins, SecondWins, Draw }

    /// <summary>The outcome and each Section's remaining health, in the order the Sections were given (BIN-019).</summary>
    internal sealed class AutoResolveResult
    {
        public AutoResolveResult(AutoResolveOutcome outcome, int[] firstHealth, int[] secondHealth)
        {
            Outcome = outcome;
            FirstHealth = firstHealth;
            SecondHealth = secondHealth;
        }

        public AutoResolveOutcome Outcome { get; }
        public IReadOnlyList<int> FirstHealth { get; }
        public IReadOnlyList<int> SecondHealth { get; }
    }

    /// <summary>
    /// The auto-resolve rounds (BIN-019, BIN-020, BIN-024, BIN-025, BIN-028). A calculation only: the Sections given are not
    /// changed. Internal, like <see cref="SeededRandom"/>: only a command may draw (DLV-013).
    /// </summary>
    internal sealed class AutoResolveRules
    {
        private const int VariationSteps = 10000;

        private readonly SectionTypeTable _types;
        private readonly HitRules _hits;
        private readonly decimal _variation;
        private readonly int _mostRounds;

        public AutoResolveRules(ParameterTable parameters, SectionTypeTable types)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _hits = new HitRules(parameters);
            _variation = parameters.GetDecimal("P-BIN-04");
            if (_variation < 0 || _variation > 1) throw new ParameterFormatException("P-BIN-04 must be a fraction from 0 to 1 (TEC-018).");
            _mostRounds = parameters.GetInt("P-BIN-05");
            if (_mostRounds < 1) throw new ParameterFormatException("P-BIN-05 must be at least 1.");
        }

        public AutoResolveResult Resolve(IReadOnlyList<Section> first, IReadOnlyList<Section> second, SeededRandom random)
        {
            var firstTypes = first.Select(s => _types.Get(s.TypeId)).ToArray();
            var secondTypes = second.Select(s => _types.Get(s.TypeId)).ToArray();
            var firstHealth = first.Select(s => s.Health).ToArray();
            var secondHealth = second.Select(s => s.Health).ToArray();

            for (var round = 0; round < _mostRounds && firstHealth.Any(h => h > 0) && secondHealth.Any(h => h > 0); round++)
            {
                // One draw per side per round (BIN-020). Both sides fire at once, so both work from the health at the start.
                var firstFactor = Factor(random);
                var secondFactor = Factor(random);
                var onSecond = Fire(firstTypes, firstHealth, secondTypes, secondHealth, firstFactor, random);
                var onFirst = Fire(secondTypes, secondHealth, firstTypes, firstHealth, secondFactor, random);
                Apply(firstHealth, onFirst);
                Apply(secondHealth, onSecond);
            }

            // A side with nothing left has a total of 0, so this covers both a wipe-out (VIC-007) and the round limit (BIN-025).
            var difference = firstHealth.Sum().CompareTo(secondHealth.Sum());
            var outcome = difference > 0 ? AutoResolveOutcome.FirstWins
                : difference < 0 ? AutoResolveOutcome.SecondWins
                : AutoResolveOutcome.Draw;
            return new AutoResolveResult(outcome, firstHealth, secondHealth);
        }

        /// <summary>An index into <paramref name="targets"/>: one it prefers if there is one, else any, at random (BIN-024).</summary>
        internal static int PickTarget(SectionType shooter, IReadOnlyList<SectionType> targets, SeededRandom random)
        {
            var preferred = shooter.Weapon == WeaponKind.AntiArmour ? TargetKind.Armoured : TargetKind.Soft;
            var choices = Enumerable.Range(0, targets.Count).Where(i => targets[i].Target == preferred).ToList();
            if (choices.Count == 0) choices = Enumerable.Range(0, targets.Count).ToList();
            return choices[random.NextInt(choices.Count)];
        }

        /// <summary>From 1 - P-BIN-04 to 1 + P-BIN-04, both included, in equal steps (BIN-020).</summary>
        private decimal Factor(SeededRandom random) =>
            1m - _variation + 2m * _variation * random.NextInt(VariationSteps + 1) / VariationSteps;

        private int[] Fire(SectionType[] shooters, int[] shooterHealth, SectionType[] targets, int[] targetHealth, decimal factor, SeededRandom random)
        {
            var standing = Enumerable.Range(0, targets.Length).Where(i => targetHealth[i] > 0).ToList();
            var standingTypes = standing.Select(i => targets[i]).ToList();
            var damage = new int[targets.Length];
            for (var i = 0; i < shooters.Length; i++)
            {
                if (shooterHealth[i] <= 0) continue;
                var target = standing[PickTarget(shooters[i], standingTypes, random)];
                damage[target] += _hits.WholeDamage(shooters[i].Attack * factor, shooters[i].Weapon, targets[target]);
            }
            return damage;
        }

        private static void Apply(int[] health, int[] damage)
        {
            for (var i = 0; i < health.Length; i++) health[i] = Math.Max(0, health[i] - damage[i]);
        }
    }
}
