using System;
using System.Collections.Generic;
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
        public OfficerSetup(IReadOnlyDictionary<string, IReadOnlyList<string>> unlocked)
        {
            Unlocked = unlocked ?? throw new ArgumentNullException(nameof(unlocked));
            foreach (var list in unlocked.Values) foreach (var id in list) Officer.CheckId(id);
        }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Unlocked { get; }
    }

    /// <summary>
    /// The named officers each Faction has available to lead a Brigade (OFF-001, BRG-007). An officer leading a Brigade is
    /// not available. Generic Officers are unlimited and never held here (OFF-022). In the hash, sorted, only for a
    /// Faction that has any available, so a game with no named officers hashes as before.
    /// </summary>
    public sealed class OfficerRoster
    {
        private readonly SortedDictionary<string, SortedSet<string>> _available = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        internal OfficerRoster() { }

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
        }
    }
}
