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

        private readonly SortedDictionary<string, int> _sprintSpeeds;

        private BattleSettings(int stepsPerSecond, int maxWaypoints, int coverDistance,
            SortedDictionary<string, int> walkSpeeds, SortedDictionary<string, int> sprintSpeeds)
        {
            CoverDistance = coverDistance;
            _sprintSpeeds = sprintSpeeds;
            StepsPerSecond = stepsPerSecond;
            MaxWaypoints = maxWaypoints;
            _walkSpeeds = walkSpeeds;
        }

        /// <summary>How many fixed steps make one second of battle time: the step length (MUL-015).</summary>
        public int StepsPerSecond { get; }

        /// <summary>Most waypoints a Section has queued (CMD-005, CMD-020, P-CMD-01).</summary>
        public int MaxWaypoints { get; }

        /// <summary>How close to cover's edge a waypoint counts as next to it, in metres (CMD-005, P-CMD-04).</summary>
        public int CoverDistance { get; }

        /// <summary>Walking speed of a Section type, in centimetres per second (P-CMD-10).</summary>
        public int WalkSpeed(string typeId) => Speed(_walkSpeeds, "P-CMD-10 walking", typeId);

        /// <summary>Sprint speed of a Section type, in centimetres per second (CMD-024, P-CMD-09).</summary>
        public int SprintSpeed(string typeId) => Speed(_sprintSpeeds, "P-CMD-09 sprint", typeId);

        private static int Speed(SortedDictionary<string, int> speeds, string name, string typeId) =>
            speeds.TryGetValue(typeId, out var speed)
                ? speed
                : throw new FormatException("Battle settings have no " + name + " speed for Section type \"" + typeId + "\".");

        public static BattleSettings Parse(string json)
        {
            var values = Json.Parse(json) as Dictionary<string, object?>
                ?? throw new FormatException("Battle settings must be a JSON object.");
            var stepsPerSecond = Positive(values, "stepsPerSecond", MaxStepsPerSecond);
            return new BattleSettings(stepsPerSecond, Positive(values, "P-CMD-01", int.MaxValue),
                Positive(values, "P-CMD-04", MaxCoverDistance),
                Speeds(values, "P-CMD-10", stepsPerSecond), Speeds(values, "P-CMD-09", stepsPerSecond));
        }

        private static SortedDictionary<string, int> Speeds(Dictionary<string, object?> values, string id, int stepsPerSecond)
        {
            if (!values.TryGetValue(id, out var list) || !(list is Dictionary<string, object?> byType))
                throw new FormatException("Battle settings need \"" + id + "\": a speed for each Section type.");
            var speeds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var type in byType.Keys)
            {
                speeds[type] = Positive(byType, type, MaxSpeed);
                // Under 2 raw units a step, both parts of a diagonal step can round down to 0.
                if (StepDistance(speeds[type], stepsPerSecond).Raw < 2)
                    throw new FormatException("Battle settings: " + id + " for \"" + type + "\" is too slow to move it each step.");
            }
            return speeds;
        }

        /// <summary>The distance per step for a speed in centimetres per second, rounded down.</summary>
        internal static Fixed StepDistance(int speed, int stepsPerSecond) =>
            Fixed.FromRaw(Fixed.FromInt(speed).Raw / (100 * stepsPerSecond));

        // Range limits, not tunables: they keep every step's movement within Fixed.
        private const int MaxStepsPerSecond = 1000;
        private const int MaxSpeed = 10000;
        private const int MaxCoverDistance = 16384;

        private static int Positive(Dictionary<string, object?> values, string key, int max)
        {
            if (!values.TryGetValue(key, out var value) || !(value is long number) || number <= 0 || number > max)
                throw new FormatException("Battle settings need \"" + key + "\": a whole number from 1 to " + max + ".");
            return (int)number;
        }

        public static BattleSettings LoadShipped() => Parse(File.ReadAllText(ParameterTable.ShippedPath("battle.json")));
    }
}
