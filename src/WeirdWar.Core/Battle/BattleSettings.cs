using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The battle's fixed set-up values, read from Data/battle.json (DLV-014). A missing value is an error.
    /// </summary>
    public sealed class BattleSettings
    {
        private readonly SortedDictionary<string, int> _walkSpeeds;

        private readonly SortedDictionary<string, int> _sprintSpeeds;

        private readonly SortedDictionary<string, Weapon> _weapons;

        private BattleSettings(int officerHealth, SortedDictionary<string, Weapon> weapons, int movingSpread, Fixed targetRadius,
            Fixed unitSpacing, Fixed protectDistance, int stepsPerSecond, int maxWaypoints, int coverDistance,
            SortedDictionary<string, int> walkSpeeds, SortedDictionary<string, int> sprintSpeeds, int lowCoverDefence)
        {
            OfficerHealth = officerHealth;
            _weapons = weapons;
            MovingSpread = movingSpread;
            TargetRadius = targetRadius;
            UnitSpacing = unitSpacing;
            ProtectDistance = protectDistance;
            CoverDistance = coverDistance;
            LowCoverDefence = lowCoverDefence;
            _sprintSpeeds = sprintSpeeds;
            StepsPerSecond = stepsPerSecond;
            MaxWaypoints = maxWaypoints;
            _walkSpeeds = walkSpeeds;
        }

        /// <summary>Morale points a Well Supplied Brigade's Sections start with on top of base (MOR-019, P-MOR-05).</summary>
        public int WellSuppliedMorale { get; private set; }

        /// <summary>The same for an Overextended Brigade: 0 or less (MOR-019, P-MOR-05).</summary>
        public int OverextendedMorale { get; private set; }

        /// <summary>Morale for each share of full health lost: 0 or less (MOR-019, P-MOR-05).</summary>
        public int CasualtyMorale { get; private set; }

        /// <summary>That share, as a percentage of full health (P-MOR-05).</summary>
        public int CasualtyHealthPercent { get; private set; }

        /// <summary>Morale of nearby friends when a Section is destroyed: 0 or less (P-MOR-05).</summary>
        public int FriendlyDestroyedMorale { get; private set; }

        /// <summary>Morale of nearby friends when a Section routs: 0 or less (P-MOR-05).</summary>
        public int FriendlyRoutedMorale { get; private set; }

        /// <summary>Morale of each Section that fired on an enemy that is destroyed or routs (P-MOR-05).</summary>
        public int EnemyDestroyedMorale { get; private set; }

        /// <summary>Morale of a side's Sections when one of its Officers dies: 0 or less (P-MOR-05).</summary>
        public int OfficerDeathMorale { get; private set; }

        /// <summary>How near counts as nearby, in metres (P-MOR-05).</summary>
        public int MoraleNearby { get; private set; }

        /// <summary>Points lost on top when a side's last Officer dies (PCH-005, P-PCH-01).</summary>
        public int LeaderlessPenalty { get; private set; }

        /// <summary>Morale recovered each second while not taking fire (MOR-013, P-MOR-06).</summary>
        public int MoraleRecovery { get; private set; }

        /// <summary>What recovery is multiplied by in cover near a friendly Officer (MOR-019, P-MOR-05).</summary>
        public int CoverRecoveryFactor { get; private set; }

        /// <summary>Seconds after the last shot that a Section still counts as taking fire (MOR-014, P-MOR-09).</summary>
        public int TakingFireSeconds { get; private set; }

        /// <summary>Seconds a routing Section shot at in cover waits before it can run on (MOR-012, P-MOR-10).</summary>
        public int RunOnSeconds { get; private set; }

        // DEP-006: P-DEP-05, and the longer P-DEP-03 for an Overextended Brigade.
        private int _reinforcementSeconds;
        private int _overextendedReinforcementSeconds;

        /// <summary>Seconds before a reinforcing Brigade in this supply state arrives (DEP-006, P-DEP-03, P-DEP-05).</summary>
        public int ReinforcementSeconds(SupplyState supply) =>
            supply == SupplyState.Overextended ? _overextendedReinforcementSeconds : _reinforcementSeconds;

        /// <summary>Health a Medic gives a Section back each minute (ROS-009, P-ROS-02).</summary>
        public int HealingPerMinute { get; private set; }

        /// <summary>How near a Medic a Section is healed, in metres (ROS-009, P-ROS-02).</summary>
        public int HealingReach { get; private set; }

        /// <summary>The key for Officers in the values listed by type: an Officer is not a Section type (HIE-006).</summary>
        internal const string OfficerKey = "officer";

        /// <summary>An Officer's health at the start of a battle (P-HIE-02).</summary>
        public int OfficerHealth { get; }

        /// <summary>How many fixed steps make one second of battle time: the step length (MUL-015).</summary>
        public int StepsPerSecond { get; }

        /// <summary>Most waypoints a Section has queued (CMD-005, CMD-020, P-CMD-01).</summary>
        public int MaxWaypoints { get; }

        /// <summary>How close to cover's edge a waypoint counts as next to it, in metres (CMD-005, P-CMD-04).</summary>
        public int CoverDistance { get; }

        /// <summary>How near cover must be for a Section with no orders to take it, in metres (DAI-001, P-DAI-01).</summary>
        public int NearbyCoverDistance { get; private set; }

        /// <summary>How near an uncontrolled Officer keeps to the Section it protects, in metres (DAI-005, P-DAI-02).</summary>
        public Fixed OfficerProtectDistance { get; private set; }

        /// <summary>The least seconds between an uncontrolled Officer's firings (DAI-007, P-DAI-03).</summary>
        public int OfficerAiFiringSeconds { get; private set; }

        /// <summary>Spread an uncontrolled Officer adds, in tenths of a degree (DAI-007, PCH-014, P-DAI-05).</summary>
        public int OfficerAiSpread { get; private set; }

        /// <summary>An uncontrolled Officer's firing interval as a percentage of its weapon's (DAI-007, P-DAI-06).</summary>
        public int OfficerAiIntervalPercent { get; private set; }

        internal string OfficerAiText() => string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}",
            OfficerProtectDistance.Raw, OfficerAiFiringSeconds, OfficerAiSpread, OfficerAiIntervalPercent);

        /// <summary>Defence low cover adds against a shot that crossed it, in percentage points (HIE-017, P-HIE-05).</summary>
        public int LowCoverDefence { get; }

        /// <summary>Spread added while moving, in tenths of a degree (CMD-023, P-CMD-08).</summary>
        public int MovingSpread { get; }

        /// <summary>The radius of a Unit or Officer as something to hit, in metres (HIE-012, P-CMD-12).</summary>
        public Fixed TargetRadius { get; }

        /// <summary>The gap between neighbouring Units of a Section, in metres (P-CMD-14).</summary>
        public Fixed UnitSpacing { get; }

        /// <summary>How near a protecting Section keeps to the Section it guards, in metres (CMD-010, P-CMD-15).</summary>
        public Fixed ProtectDistance { get; }

        /// <summary>The weapon a Section type's Units carry.</summary>
        public Weapon Weapon(string typeId) =>
            _weapons.TryGetValue(typeId, out var weapon)
                ? weapon
                : throw new FormatException("Battle settings have no weapon for Section type \"" + typeId + "\".");

        /// <summary>Walking speed of a Section type, in centimetres per second (P-CMD-10).</summary>
        public int WalkSpeed(string typeId) => Speed(_walkSpeeds, "P-CMD-10 walking", typeId);

        /// <summary>Sprint speed of a Section type, in centimetres per second (CMD-024, P-CMD-09).</summary>
        public int SprintSpeed(string typeId) => Speed(_sprintSpeeds, "P-CMD-09 sprint", typeId);

        private static int Speed(SortedDictionary<string, int> speeds, string name, string typeId) =>
            speeds.TryGetValue(typeId, out var speed)
                ? speed
                : throw new FormatException("Battle settings have no " + name + " speed for Section type \"" + typeId + "\".");

        /// <summary>Every value as stable text, for the data version. Comments in the data are not part of it.</summary>
        internal string CanonicalText()
        {
            var text = new StringBuilder();
            void Line(params object[] parts) => text.Append(string.Join(" ",
                parts.Select(p => Convert.ToString(p, CultureInfo.InvariantCulture)))).Append('\n');
            Line("battle", StepsPerSecond, MaxWaypoints, CoverDistance, OfficerHealth, MovingSpread,
                TargetRadius.Raw, UnitSpacing.Raw, ProtectDistance.Raw, LowCoverDefence, NearbyCoverDistance);
            Line("officerai", OfficerAiText());
            Line("morale", WellSuppliedMorale, OverextendedMorale);
            Line("moraleevents", MoraleEventText());
            Line("moralerecovery", MoraleRecoveryText());
            Line("healing", HealingText());
            Line("reinforcement", _reinforcementSeconds, _overextendedReinforcementSeconds);
            foreach (var speed in _walkSpeeds) Line("walk", speed.Key, speed.Value);
            foreach (var speed in _sprintSpeeds) Line("sprint", speed.Key, speed.Value);
            foreach (var carried in _weapons)
            {
                var w = carried.Value;
                Line("weapon", carried.Key, w.Id, w.Range, w.RoundsPerMinute, w.Spread, w.ShotsPerFiring, w.Damage);
            }
            return text.ToString();
        }

        internal string MoraleEventText() => string.Join(" ", new[]
            {
                CasualtyMorale, CasualtyHealthPercent, FriendlyDestroyedMorale, EnemyDestroyedMorale, OfficerDeathMorale,
                MoraleNearby, LeaderlessPenalty, FriendlyRoutedMorale,
            }.Select(v => v.ToString(CultureInfo.InvariantCulture)));

        internal string MoraleRecoveryText() => string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}",
            MoraleRecovery, CoverRecoveryFactor, TakingFireSeconds, RunOnSeconds);

        internal string HealingText() => string.Format(CultureInfo.InvariantCulture, "{0} {1}", HealingPerMinute, HealingReach);

        public static BattleSettings Parse(string json)
        {
            var values = Json.Parse(json) as Dictionary<string, object?>
                ?? throw new FormatException("Battle settings must be a JSON object.");
            var stepsPerSecond = Positive(values, "stepsPerSecond", MaxStepsPerSecond);
            var maxWaypoints = Positive(values, "P-CMD-01", int.MaxValue);
            var coverDistance = Positive(values, "P-CMD-04", MaxCoverDistance);
            var walkSpeeds = Speeds(values, "P-CMD-10", stepsPerSecond);
            var sprintSpeeds = Speeds(values, "P-CMD-09", stepsPerSecond);
            var morale = Group(values, "P-MOR-05");
            var healing = Group(values, "P-ROS-02");
            var reinforcementSeconds = Positive(values, "P-DEP-05", MaxReinforcementSeconds);
            return new BattleSettings(Positive(Group(values, "P-HIE-02"), OfficerKey, MaxHealth), Weapons(values), Number(values, "P-CMD-08", 0, MaxSpread),
                Metres(values, "P-CMD-12"), Metres(values, "P-CMD-14"), Metres(values, "P-CMD-15"), stepsPerSecond, maxWaypoints, coverDistance,
                walkSpeeds, sprintSpeeds, Number(values, "P-HIE-05", 0, 100))
            {
                _reinforcementSeconds = reinforcementSeconds,
                _overextendedReinforcementSeconds = Number(values, "P-DEP-03", reinforcementSeconds + 1, MaxReinforcementSeconds),
                NearbyCoverDistance = Positive(values, "P-DAI-01", MaxCoverDistance),
                OfficerProtectDistance = Fixed.FromInt(Positive(values, "P-DAI-02", MaxRange)),
                OfficerAiFiringSeconds = Positive(values, "P-DAI-03", MaxAiFiringSeconds),
                OfficerAiSpread = Positive(values, "P-DAI-05", MaxSpread),
                // Above 100, so that it is always slower than the player (DAI-007).
                OfficerAiIntervalPercent = Number(values, "P-DAI-06", 101, MaxAiIntervalPercent),
                WellSuppliedMorale = Number(morale, "well-supplied", 0, BattleRules.MaxMorale),
                OverextendedMorale = Number(morale, "overextended", -BattleRules.MaxMorale, 0),
                CasualtyMorale = Number(morale, "casualty", -BattleRules.MaxMorale, 0),
                CasualtyHealthPercent = Number(morale, "casualty-health-percent", 1, 100),
                FriendlyDestroyedMorale = Number(morale, "friendly-destroyed", -BattleRules.MaxMorale, 0),
                FriendlyRoutedMorale = Number(morale, "friendly-routed", -BattleRules.MaxMorale, 0),
                EnemyDestroyedMorale = Number(morale, "enemy-destroyed", 0, BattleRules.MaxMorale),
                OfficerDeathMorale = Number(morale, "officer-death", -BattleRules.MaxMorale, 0),
                MoraleNearby = Positive(morale, "nearby", MaxRange),
                LeaderlessPenalty = Number(values, "P-PCH-01", 0, BattleRules.MaxMorale),
                MoraleRecovery = Number(values, "P-MOR-06", 0, BattleRules.MaxMorale),
                CoverRecoveryFactor = Number(morale, "cover-recovery-factor", 1, MaxRecoveryFactor),
                TakingFireSeconds = Number(values, "P-MOR-09", 0, MaxTakingFireSeconds),
                RunOnSeconds = Number(values, "P-MOR-10", 1, MaxTakingFireSeconds),
                HealingPerMinute = Number(healing, "health-per-minute", 0, MaxHealingPerMinute),
                HealingReach = Positive(healing, "reach", MaxRange),
            };
        }

        private static Dictionary<string, object?> Group(Dictionary<string, object?> values, string key) =>
            values.TryGetValue(key, out var value) && value is Dictionary<string, object?> group
                ? group
                : throw new FormatException("Battle settings need \"" + key + "\": a list of values by name.");

        // Which weapon each Section type carries; every weapon carried needs every value (DLV-014).
        private static SortedDictionary<string, Weapon> Weapons(Dictionary<string, object?> values)
        {
            var carried = Group(values, "weapons");
            var range = Group(values, "P-CMD-05");
            var rate = Group(values, "P-CMD-06");
            var spread = Group(values, "P-CMD-07");
            var shots = Group(values, "P-CMD-11");
            var damage = Group(values, "P-CMD-13");
            var weapons = new SortedDictionary<string, Weapon>(StringComparer.Ordinal);
            foreach (var type in carried)
            {
                var id = type.Value as string
                    ?? throw new FormatException("Battle settings: \"weapons\" must name a weapon for \"" + type.Key + "\".");
                weapons[type.Key] = new Weapon(id, Positive(range, id, MaxRange), Positive(rate, id, MaxRate),
                    Number(spread, id, 0, MaxSpread), Positive(shots, id, MaxShots), Positive(damage, id, MaxDamage));
            }
            return weapons;
        }

        // Centimetres in the data, metres in the simulation.
        private static Fixed Metres(Dictionary<string, object?> values, string key) =>
            Fixed.FromInt(Positive(values, key, MaxSize)) / Fixed.FromInt(100);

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
        private const int MaxRange = 16384;
        private const int MaxRate = 60000;
        private const int MaxSpread = 300;
        private const int MaxShots = 100;
        private const int MaxDamage = 10000;
        private const int MaxSize = 10000;
        private const int MaxHealth = 10000;
        private const int MaxRecoveryFactor = 10;
        private const int MaxTakingFireSeconds = 3600;
        private const int MaxReinforcementSeconds = 3600;
        private const int MaxHealingPerMinute = 60000;
        private const int MaxAiFiringSeconds = 3600;
        private const int MaxAiIntervalPercent = 1000;

        private static int Positive(Dictionary<string, object?> values, string key, int max) => Number(values, key, 1, max);

        private static int Number(Dictionary<string, object?> values, string key, int min, int max)
        {
            if (!values.TryGetValue(key, out var value) || !(value is long number) || number < min || number > max)
                throw new FormatException("Battle settings need \"" + key + "\": a whole number from " + min + " to " + max + ".");
            return (int)number;
        }

        /// <summary>
        /// The radius of the area the player's Target ground order covers, in metres (CMD-009), from the shipped data.
        /// Each command carries its own radius, so it is not a setting of the battle.
        /// </summary>
        public static int LoadShippedGroundAreaRadius() => Positive(
            Json.Parse(File.ReadAllText(ParameterTable.ShippedPath("battle.json"))) as Dictionary<string, object?>
                ?? throw new FormatException("Battle settings must be a JSON object."), "ground-area-radius", MaxRange);

        public static BattleSettings LoadShipped() => Parse(File.ReadAllText(ParameterTable.ShippedPath("battle.json")));
    }
}
