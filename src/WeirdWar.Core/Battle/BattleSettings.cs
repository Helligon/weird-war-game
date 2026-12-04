using System;
using System.Collections.Generic;
using System.IO;
using WeirdWar.Core.Serialization;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The battle's fixed set-up values, read from Data/battle.json (DLV-014). A missing value is an error.
    /// </summary>
    public sealed class BattleSettings
    {
        private readonly SortedDictionary<string, int> _walkSpeeds;

        private BattleSettings(int stepsPerSecond, int maxWaypoints, SortedDictionary<string, int> walkSpeeds)
        {
            StepsPerSecond = stepsPerSecond;
            MaxWaypoints = maxWaypoints;
            _walkSpeeds = walkSpeeds;
        }

        /// <summary>How many fixed steps make one second of battle time: the step length (MUL-015).</summary>
        public int StepsPerSecond { get; }

        /// <summary>Most waypoints a Section has queued (CMD-005, CMD-020, P-CMD-01).</summary>
        public int MaxWaypoints { get; }

        /// <summary>Walking speed of a Section type, in centimetres per second (P-CMD-10).</summary>
        public int WalkSpeed(string typeId) => _walkSpeeds.TryGetValue(typeId, out var speed)
            ? speed
            : throw new FormatException("Battle settings have no P-CMD-10 walking speed for Section type \"" + typeId + "\".");

        public static BattleSettings Parse(string json)
        {
            var values = Json.Parse(json) as Dictionary<string, object?>
                ?? throw new FormatException("Battle settings must be a JSON object.");
            if (!values.TryGetValue("P-CMD-10", out var list) || !(list is Dictionary<string, object?> byType))
                throw new FormatException("Battle settings need \"P-CMD-10\": a walking speed for each Section type.");
            var speeds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var stepsPerSecond = Positive(values, "stepsPerSecond", MaxStepsPerSecond);
            foreach (var type in byType.Keys)
            {
                speeds[type] = Positive(byType, type, MaxWalkSpeed);
                // Under 2 raw units a step, both parts of a diagonal step can round down to 0.
                if (StepDistance(speeds[type], stepsPerSecond).Raw < 2)
                    throw new FormatException("Battle settings: the speed of \"" + type + "\" is too slow to move it each step.");
            }
            return new BattleSettings(stepsPerSecond, Positive(values, "P-CMD-01", int.MaxValue), speeds);
        }

        /// <summary>The distance per step for a speed in centimetres per second, rounded down.</summary>
        internal static Fixed StepDistance(int speed, int stepsPerSecond) =>
            Fixed.FromRaw(Fixed.FromInt(speed).Raw / (100 * stepsPerSecond));

        // Range limits, not tunables: they keep every step's movement within Fixed.
        private const int MaxStepsPerSecond = 1000;
        private const int MaxWalkSpeed = 10000;

        private static int Positive(Dictionary<string, object?> values, string key, int max)
        {
            if (!values.TryGetValue(key, out var value) || !(value is long number) || number <= 0 || number > max)
                throw new FormatException("Battle settings need \"" + key + "\": a whole number from 1 to " + max + ".");
            return (int)number;
        }

        public static BattleSettings LoadShipped() => Parse(File.ReadAllText(ParameterTable.ShippedPath("battle.json")));
    }
}
