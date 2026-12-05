using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WeirdWar.Core.Simulation
{
    /// <summary>The Generic Officer: basic stats, no bonuses. Never in the roster, so never taken or returned (OFF-011, OFF-022).</summary>
    public static class Officer
    {
        public const string Generic = "generic";

        /// <summary>
        /// An officer id goes into the hash text (TEC-008), so it must not be empty or hold ',' ':' whitespace or a line
        /// break, which would let two different states write the same text. Throws <see cref="ArgumentException"/>.
        /// </summary>
        public static string CheckId(string? id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("An officer id must not be empty (TEC-008)");
            foreach (var c in id)
                if (c == ',' || c == ':' || char.IsWhiteSpace(c))
                    throw new ArgumentException("The officer id \"" + id + "\" must not contain ',' ':' whitespace or a line break (TEC-008)");
            return id;
        }
    }

    /// <summary>
    /// The named officers each Faction has unlocked (OFF-003, OFF-016): profile data that comes with the game definition
    /// (map, Section types, parameters), not a player choice. Who leads the starting Brigade is chosen by the setup
    /// commands (BRG-038, OFF-022), so it is not here. A Faction with no entry has none unlocked.
    /// </summary>
    public sealed class OfficerSetup
    {
        public OfficerSetup(IReadOnlyDictionary<string, IReadOnlyList<string>> unlocked, bool ironOfficers = false)
        {
            IronOfficers = ironOfficers;
            Unlocked = unlocked ?? throw new ArgumentNullException(nameof(unlocked));
            foreach (var list in unlocked.Values) foreach (var id in list) Officer.CheckId(id);
        }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Unlocked { get; }

        /// <summary>
        /// The Iron Officers setting (CMP-003, OFF-009), off by default. It is part of the game definition kept in a save's header
        /// and, when on, of the state hash (CMP-014); it is not a log entry. Permadeath itself is not built.
        /// </summary>
        public bool IronOfficers { get; }
    }

    /// <summary>
    /// P-OFF-04: the roster cooldown, in the owning Faction's turns, of an officer whose Brigade was wiped out (OFF-017, DLV-014).
    /// Built once at game start, so a missing or bad value fails then.
    /// </summary>
    public sealed class OfficerRules
    {
        private readonly ParameterTable _parameters;

        public OfficerRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            _parameters = parameters;
            WipeOutCooldown = parameters.GetInt("P-OFF-04");
            if (WipeOutCooldown < 1) throw new ParameterFormatException("P-OFF-04 = " + WipeOutCooldown + " must be at least 1.");
        }

        /// <summary>Turns of the owning Faction an officer stays wounded after a wipe-out (P-OFF-04).</summary>
        public int WipeOutCooldown { get; }

        /// <summary>Turns of the owning Faction an officer who fell in battle stays wounded (P-OFF-02, OFF-020). Read when needed, not at game start: adding it to every parameter
        /// table would change the pinned data version of tables that never wound an officer this way.</summary>
        internal int WoundedTurns()
        {
            var turns = _parameters.GetInt("P-OFF-02");
            if (turns < 1) throw new ParameterFormatException("P-OFF-02 = " + turns + " must be at least 1.");
            return turns;
        }
    }

    /// <summary>
    /// The named officers each Faction has available to lead a Brigade (OFF-001, BRG-007). An officer leading a Brigade is
    /// not available. Generic Officers are unlimited and never held here (OFF-022). In the hash, sorted, only for a
    /// Faction that has any available, so a game with no named officers hashes as before.
    /// </summary>
    public sealed class OfficerRoster
    {
        private readonly SortedDictionary<string, SortedSet<string>> _available = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        // Wounded officers by Faction, with the owning Faction's turns left before they return (OFF-014, OFF-017).
        private readonly SortedDictionary<string, SortedDictionary<string, int>> _wounded = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);

        internal OfficerRoster() { }

        /// <summary>The named officers of <paramref name="faction"/> wounded and not yet returned, sorted (OFF-014).</summary>
        public IReadOnlyList<string> Wounded(string faction)
            => _wounded.TryGetValue(faction, out var map) ? map.Keys.ToList() : new List<string>();

        /// <summary>The turns of <paramref name="faction"/> left before a wounded officer returns, or 0 if the officer is not wounded.</summary>
        public int CooldownLeft(string faction, string officerId)
            => _wounded.TryGetValue(faction, out var map) && map.TryGetValue(officerId, out var left) ? left : 0;

        /// <summary>OFF-014, OFF-017: wounds an officer for <paramref name="turns"/> turns. A Generic Officer is never wounded (OFF-022).</summary>
        internal void Wound(string faction, string officerId, int turns)
        {
            if (officerId == Officer.Generic) return;
            Officer.CheckId(officerId);
            if (!_wounded.TryGetValue(faction, out var map)) _wounded[faction] = map = new SortedDictionary<string, int>(StringComparer.Ordinal);
            map[officerId] = turns;
        }

        /// <summary>OFF-017: one of <paramref name="faction"/>'s turns has passed. Its wounded officers count down, and one that reaches 0 returns to the roster.</summary>
        internal void EndTurn(string faction)
        {
            if (!_wounded.TryGetValue(faction, out var map)) return;
            foreach (var id in map.Keys.ToList())
            {
                if (--map[id] > 0) continue;
                map.Remove(id);
                Return(faction, id);
            }
            if (map.Count == 0) _wounded.Remove(faction);
        }

        /// <summary>The named officers available to <paramref name="faction"/>, sorted.</summary>
        public IReadOnlyList<string> Available(string faction)
            => _available.TryGetValue(faction, out var set) ? set.ToList() : new List<string>();

        /// <summary>True for a Generic Officer always (OFF-022), and for a named officer only while it is in the roster.</summary>
        public bool IsAvailable(string faction, string officerId)
            => officerId == Officer.Generic || (_available.TryGetValue(faction, out var set) && set.Contains(officerId));

        /// <summary>Puts a named officer in the roster. A Generic Officer is ignored: it does not return to a pool (OFF-022).</summary>
        internal void Return(string faction, string officerId)
        {
            if (officerId == Officer.Generic) return;
            Officer.CheckId(officerId);
            if (!_available.TryGetValue(faction, out var set)) _available[faction] = set = new SortedSet<string>(StringComparer.Ordinal);
            set.Add(officerId);
        }

        /// <summary>Takes an available officer to lead a Brigade (BRG-007). A Generic Officer is not taken from anywhere. The caller has checked availability.</summary>
        internal void Take(string faction, string officerId)
        {
            if (officerId == Officer.Generic) return;
            Officer.CheckId(officerId);
            if (!_available.TryGetValue(faction, out var set) || !set.Contains(officerId))
                throw new InvalidOperationException("The officer \"" + officerId + "\" is not available to " + faction + " (BRG-007)");
            set.Remove(officerId);
            if (set.Count == 0) _available.Remove(faction);
        }

        internal void AppendCanonical(StringBuilder sb)
        {
            foreach (var pair in _available)
                sb.Append("officers=").Append(pair.Key).Append(':').Append(string.Join(",", pair.Value)).Append('\n');
            // Written only while an officer is wounded, so a game with none hashes as before.
            foreach (var pair in _wounded)
                sb.Append("wounded=").Append(pair.Key).Append(':')
                  .Append(string.Join(",", pair.Value.Select(w => w.Key + "=" + w.Value.ToString(CultureInfo.InvariantCulture)))).Append('\n');
        }
    }
}
