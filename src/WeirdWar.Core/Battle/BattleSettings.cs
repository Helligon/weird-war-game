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
        private BattleSettings(int stepsPerSecond) { StepsPerSecond = stepsPerSecond; }

        /// <summary>How many fixed steps make one second of battle time: the step length (MUL-015).</summary>
        public int StepsPerSecond { get; }

        public static BattleSettings Parse(string json)
        {
            if (!(Json.Parse(json) is Dictionary<string, object?> values)
                || !values.TryGetValue("stepsPerSecond", out var value)
                || !(value is long steps) || steps <= 0 || steps > int.MaxValue)
                throw new FormatException("Battle settings need \"stepsPerSecond\": a whole number above zero.");
            return new BattleSettings((int)steps);
        }

        public static BattleSettings LoadShipped() => Parse(File.ReadAllText(ParameterTable.ShippedPath("battle.json")));
    }
}
