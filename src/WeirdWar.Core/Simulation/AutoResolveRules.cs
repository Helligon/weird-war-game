using System;
using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Core.Simulation
{
    internal enum AutoResolveOutcome { FirstWins, SecondWins, Draw }

    /// <summary>One Brigade's part in a side: its Sections and the morale each of them starts with (MOR-004).</summary>
    internal sealed class AutoResolveBrigade
    {
        public AutoResolveBrigade(IReadOnlyList<Section> sections, int morale, decimal defenceBonus = 0m, int joinsRound = 1)
        {
            DefenceBonus = defenceBonus;
            JoinsRound = joinsRound;
            if (morale < 0 || morale > BattleRules.MaxMorale) throw new ArgumentOutOfRangeException(nameof(morale));
            Sections = sections ?? throw new ArgumentNullException(nameof(sections));
            Morale = morale;
        }

        public IReadOnlyList<Section> Sections { get; }
        public int Morale { get; }
        /// <summary>Extra defence of its Sections, as a fraction (BIN-022, HIE-014).</summary>
        public decimal DefenceBonus { get; }
        /// <summary>The first round, from 1, it takes part in (BIN-022). Before it, its Sections neither fire nor are targeted.</summary>
        public int JoinsRound { get; }
    }

    /// <summary>
    /// The outcome and, for each Section, its remaining health, morale and whether it routed. Sections are in the order
    /// given, Brigade by Brigade (BIN-019). A routed Section is not destroyed (BIN-021).
    /// </summary>
    internal sealed class AutoResolveResult
    {
        public AutoResolveResult(AutoResolveOutcome outcome, int[] firstHealth, int[] secondHealth,
            int[] firstMorale, int[] secondMorale, bool[] firstRouted, bool[] secondRouted, int rounds)
        {
            Rounds = rounds;
            Outcome = outcome;
            FirstHealth = firstHealth;
            SecondHealth = secondHealth;
            FirstMorale = firstMorale;
            SecondMorale = secondMorale;
            FirstRouted = firstRouted;
            SecondRouted = secondRouted;
        }

        public AutoResolveOutcome Outcome { get; }
        /// <summary>The rounds that were played.</summary>
        public int Rounds { get; }
        public IReadOnlyList<int> FirstHealth { get; }
        public IReadOnlyList<int> SecondHealth { get; }
        public IReadOnlyList<int> FirstMorale { get; }
        public IReadOnlyList<int> SecondMorale { get; }
        public IReadOnlyList<bool> FirstRouted { get; }
        public IReadOnlyList<bool> SecondRouted { get; }
    }

    /// <summary>
    /// The auto-resolve rounds (BIN-019, BIN-020, BIN-021, BIN-024 to BIN-028), with Section morale, routing (MOR-007,
    /// MOR-008, MOR-010, VIC-003) and Medic healing (ROS-009). A calculation only: the Sections given are not
    /// changed. Internal, like <see cref="SeededRandom"/>: only a command may draw (DLV-013).
    /// </summary>
    internal sealed class AutoResolveRules
    {
        public const string MedicTypeId = "medic";
        private const int VariationSteps = 10000;

        private readonly SectionTypeTable _types;
        private readonly HitRules _hits;
        private readonly decimal _variation;
        private readonly int _mostRounds;
        private readonly int _routThreshold;
        private readonly int _routSlope;
        private readonly int _destroyedMoraleLoss;
        private readonly int _healing;
        private readonly decimal _routedHealth;

        public AutoResolveRules(ParameterTable parameters, SectionTypeTable types)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _hits = new HitRules(parameters);
            _variation = parameters.GetDecimal("P-BIN-04");
            if (_variation < 0 || _variation > 1) throw new ParameterFormatException("P-BIN-04 must be a fraction from 0 to 1 (TEC-018).");
            _mostRounds = parameters.GetInt("P-BIN-05");
            if (_mostRounds < 1) throw new ParameterFormatException("P-BIN-05 must be at least 1.");
            _routThreshold = Percentage(parameters, "P-MOR-02");
            _routSlope = Percentage(parameters, "P-MOR-03");
            _destroyedMoraleLoss = Percentage(parameters, "P-BIN-06");
            _healing = parameters.GetInt("P-ROS-02");
            if (_healing < 0) throw new ParameterFormatException("P-ROS-02 must not be negative.");
            _routedHealth = parameters.GetDecimal("P-VIC-01");
            if (_routedHealth < 0 || _routedHealth > 1) throw new ParameterFormatException("P-VIC-01 must be a fraction from 0 to 1 (TEC-018).");
        }

        private static int Percentage(ParameterTable parameters, string id)
        {
            var value = parameters.GetInt(id);
            if (value < 0 || value > 100) throw new ParameterFormatException(id + " must be from 0 to 100.");
            return value;
        }

        /// <summary>One side's changing values during the rounds.</summary>
        private sealed class SideState
        {
            public SideState(IReadOnlyList<AutoResolveBrigade> brigades, SectionTypeTable types)
            {
                var sections = brigades.SelectMany(b => b.Sections).ToArray();
                Types = sections.Select(s => types.Get(s.TypeId)).ToArray();
                Health = sections.Select(s => s.Health).ToArray();
                StartHealth = sections.Select(s => s.Health).ToArray();
                Morale = brigades.SelectMany(b => b.Sections.Select(_ => b.Morale)).ToArray();
                BrigadeOf = brigades.SelectMany((b, i) => b.Sections.Select(_ => i)).ToArray();
                Routed = new bool[sections.Length];
                DefenceBonus = brigades.SelectMany(b => b.Sections.Select(_ => b.DefenceBonus)).ToArray();
                JoinsRound = brigades.SelectMany(b => b.Sections.Select(_ => b.JoinsRound)).ToArray();
            }

            public SectionType[] Types { get; }
            public int[] Health { get; }
            public int[] StartHealth { get; }
            public int[] Morale { get; }
            public int[] BrigadeOf { get; }
            public bool[] Routed { get; }
            public int Count => Health.Length;

            public decimal[] DefenceBonus { get; }
            public int[] JoinsRound { get; }
            /// <summary>The round being played, from 1.</summary>
            public int Round { get; set; }

            /// <summary>Neither destroyed nor routed (BIN-021), whether or not it has arrived yet.</summary>
            public bool Unbeaten(int i) => Health[i] > 0 && !Routed[i];
            /// <summary>Unbeaten and in the battle this round (BIN-022).</summary>
            public bool Standing(int i) => Unbeaten(i) && JoinsRound[i] <= Round;
            // A side with a reinforcement still to arrive has not lost.
            public bool AnyUnbeaten => Enumerable.Range(0, Count).Any(Unbeaten);
            public int UnbeatenHealth => Enumerable.Range(0, Count).Where(Unbeaten).Sum(i => Health[i]);
        }

        public AutoResolveResult Resolve(IReadOnlyList<AutoResolveBrigade> first, IReadOnlyList<AutoResolveBrigade> second, SeededRandom random)
        {
            var a = new SideState(first, _types);
            var b = new SideState(second, _types);

            var rounds = 0;
            while (rounds < _mostRounds && a.AnyUnbeaten && b.AnyUnbeaten)
            {
                a.Round = b.Round = ++rounds;
                // One draw per side per round (BIN-020). Both sides fire at once, so both work from the health at the start.
                var firstFactor = Factor(random);
                var secondFactor = Factor(random);
                var onSecond = Fire(a, b, firstFactor, random);
                var onFirst = Fire(b, a, secondFactor, random);
                EndRound(a, onFirst, random);
                EndRound(b, onSecond, random);
            }

            // A side with nobody standing has a total of 0, so this covers both a broken side (BIN-021, VIC-007) and the
            // round limit (BIN-025).
            var difference = a.UnbeatenHealth.CompareTo(b.UnbeatenHealth);
            var outcome = difference > 0 ? AutoResolveOutcome.FirstWins
                : difference < 0 ? AutoResolveOutcome.SecondWins
                : AutoResolveOutcome.Draw;
            CutRoutedHealth(a);
            CutRoutedHealth(b);
            return new AutoResolveResult(outcome, a.Health, b.Health, a.Morale, b.Morale, a.Routed, b.Routed, rounds);
        }

        /// <summary>The percent chance to rout (MOR-007, MOR-008, P-MOR-02, P-MOR-03).</summary>
        internal int RoutChance(int morale) =>
            morale >= _routThreshold ? 0 : Math.Max(0, 100 - _routSlope * morale);

        /// <summary>Applies a round's damage to one side: morale losses, then rout rolls, then healing.</summary>
        private void EndRound(SideState side, int[] damage, SeededRandom random)
        {
            var shaken = new bool[side.Count];
            var destroyed = 0;
            for (var i = 0; i < side.Count; i++)
            {
                var lost = Math.Min(side.Health[i], damage[i]);
                if (lost == 0) continue;
                side.Health[i] -= lost;
                if (side.Health[i] == 0) destroyed++;
                // Points are the percentage of full health lost, to the nearest whole, halves up (BIN-026).
                var full = side.Types[i].Health;
                var points = (int)((200L * lost + full) / (2L * full));
                LoseMorale(side, i, points);
                shaken[i] = points > 0;
            }

            for (var i = 0; i < side.Count; i++)
            {
                if (!side.Standing(i)) continue;
                if (destroyed > 0 && _destroyedMoraleLoss > 0)
                {
                    LoseMorale(side, i, destroyed * _destroyedMoraleLoss);
                    shaken[i] = true;
                }

                // Only after an event that lowers morale (MOR-010).
                var chance = shaken[i] ? RoutChance(side.Morale[i]) : 0;
                if (chance > 0 && random.NextInt(100) < chance) side.Routed[i] = true;
            }

            // BIN-027, ROS-009: never above the health it started with, so a battle only ever costs health (BIN-019).
            var medics = new HashSet<int>(Enumerable.Range(0, side.Count)
                .Where(i => side.Standing(i) && side.Types[i].Id == MedicTypeId)
                .Select(i => side.BrigadeOf[i]));
            for (var i = 0; i < side.Count; i++)
                if (side.Standing(i) && damage[i] == 0 && medics.Contains(side.BrigadeOf[i]))
                    side.Health[i] = Math.Min(side.StartHealth[i], side.Health[i] + _healing);
        }

        private static void LoseMorale(SideState side, int i, int points) => side.Morale[i] = Math.Max(0, side.Morale[i] - points);

        /// <summary>An escaped routed Section keeps no more than P-VIC-01 of full health, rounded as BIN-028, at least 1 (VIC-003).</summary>
        private void CutRoutedHealth(SideState side)
        {
            for (var i = 0; i < side.Count; i++)
            {
                if (!side.Routed[i]) continue;
                var most = Math.Max(1, (int)Math.Round(side.Types[i].Health * _routedHealth, MidpointRounding.AwayFromZero));
                side.Health[i] = Math.Min(side.Health[i], most);
            }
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

        private int[] Fire(SideState shooters, SideState targets, decimal factor, SeededRandom random)
        {
            var standing = Enumerable.Range(0, targets.Count).Where(targets.Standing).ToList();
            var standingTypes = standing.Select(i => targets.Types[i]).ToList();
            var damage = new int[targets.Count];
            if (standing.Count == 0) return damage; // only a reinforcement still to arrive
            for (var i = 0; i < shooters.Count; i++)
            {
                if (!shooters.Standing(i)) continue;
                var target = standing[PickTarget(shooters.Types[i], standingTypes, random)];
                damage[target] += _hits.WholeDamage(shooters.Types[i].Attack * factor, shooters.Types[i].Weapon, targets.Types[target], targets.DefenceBonus[target]);
            }
            return damage;
        }
    }
}
