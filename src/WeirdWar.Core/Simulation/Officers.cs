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
    }

    /// <summary>
    /// What a game starts with, per Faction id: the named officers it has unlocked (OFF-003) and which one leads its
    /// starting Brigade (BRG-001). A Faction with no entry has none unlocked and starts with a Generic Officer (OFF-022).
    /// </summary>
    public sealed class OfficerSetup
    {
        public OfficerSetup(IReadOnlyDictionary<string, IReadOnlyList<string>> unlocked, IReadOnlyDictionary<string, string> starting)
        {
            Unlocked = unlocked ?? throw new ArgumentNullException(nameof(unlocked));
            Starting = starting ?? throw new ArgumentNullException(nameof(starting));
        }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Unlocked { get; }
        public IReadOnlyDictionary<string, string> Starting { get; }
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
            if (!_available.TryGetValue(faction, out var set)) _available[faction] = set = new SortedSet<string>(StringComparer.Ordinal);
            set.Add(officerId);
        }

        /// <summary>Takes an available officer to lead a Brigade (BRG-007). A Generic Officer is not taken from anywhere. The caller has checked availability.</summary>
        internal void Take(string faction, string officerId)
        {
            if (officerId == Officer.Generic) return;
            var set = _available[faction];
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
