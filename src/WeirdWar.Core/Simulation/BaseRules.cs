using System;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// HQ and FOB health and its recovery (MAP-032, MAP-038). Read at construction by parameter ID (DLV-014), so a missing or
    /// malformed value fails at game start. P-MAP-09 as "hq=40 fob=20": the maximum health of each type. P-MAP-11: the share of
    /// maximum health a base recovers each turn, as a fraction, or the word "off" for no recovery (DEM-006). Supply, Major and Command STs have no health (MAP-032).
    /// </summary>
    public sealed class BaseRules
    {
        private readonly int _hq, _fob;
        private readonly decimal _recovery, _brigadeHealing, _bonus;

        public BaseRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var v = parameters.GetKeyedInts("P-MAP-09", "hq", "fob");
            foreach (var kv in v)
                if (kv.Value < 1) throw new ParameterFormatException("P-MAP-09: '" + kv.Key + "' = " + kv.Value + " must be at least 1 (MAP-032).");
            _hq = v["hq"]; _fob = v["fob"];
            var off = parameters.Get("P-MAP-11") == "off";
            _recovery = off ? 0m : parameters.GetDecimal("P-MAP-11");
            if (!off && (_recovery <= 0m || _recovery > 1m)) throw new ParameterFormatException("P-MAP-11 = " + _recovery + " must be above 0 and at most 1 (MAP-038, TEC-018).");
            _brigadeHealing = parameters.GetDecimal("P-MAP-12");
            if (_brigadeHealing <= 0m || _brigadeHealing > 1m) throw new ParameterFormatException("P-MAP-12 = " + _brigadeHealing + " must be above 0 and at most 1 (MAP-039, TEC-018).");
            _bonus = parameters.GetDecimal("P-MAP-01");
            if (_bonus <= 0m || _bonus > 1m) throw new ParameterFormatException("P-MAP-01 = " + _bonus + " must be above 0 and at most 1 (MAP-009, TEC-018).");
        }

        /// <summary>True for the types that have health: HQ and FOB (MAP-032).</summary>
        public static bool HasHealth(LocationType type) => type == LocationType.Hq || type == LocationType.Fob;

        /// <summary>The maximum health of a type, or 0 for a type with no health (MAP-032).</summary>
        public int MaxHealth(LocationType type) => type == LocationType.Hq ? _hq : type == LocationType.Fob ? _fob : 0;

        /// <summary>Health gained per turn: P-MAP-11 of the maximum, rounded up, at least 1 (MAP-038); 0 when recovery is off (DEM-006).</summary>
        public int Gain(LocationType type)
        {
            if (_recovery == 0m) return 0;
            var gain = (int)Math.Ceiling(_recovery * MaxHealth(type));
            return gain < 1 ? 1 : gain;
        }

        /// <summary>
        /// Health a repair Card restores: its share of the maximum, rounded up (MAP-040; the rounding is the Feature's interim). It is
        /// at least 1 without a clamp, because a Card's share is above 0 (checked when Cards load) and a base's maximum is at least 1.
        /// </summary>
        public int RepairAmount(LocationType type, decimal share) => (int)Math.Ceiling(share * MaxHealth(type));

        /// <summary>The FOB-loss bonus for one amount of the first FOB upgrade cost: P-MAP-01 of it, rounded up (MAP-009). Interim: may need tweaking.</summary>
        public int Bonus(int firstUpgradeCost) => (int)Math.Ceiling(_bonus * firstUpgradeCost);

        /// <summary>
        /// Takes <paramref name="amount"/> off a base's health, not below 0 (MAP-032). <paramref name="source"/> is the Faction that
        /// dealt the damage, or null when a Brigade of a neutral faction did (MAP-009; the core has two Factions only, so a neutral
        /// source is this marker until a rule adds neutral Brigades). Bombardment calls it (BOM-016). An FOB that reaches 0 is
        /// levelled (MAP-010): see <see cref="Level"/>.
        /// </summary>
        internal void ReduceHealth(GameState state, LocationState l, int amount, string? source)
        {
            if (!HasHealth(l.Type)) throw new InvalidOperationException(l.Id + " has no health (MAP-032).");
            if (amount < 1) throw new ArgumentOutOfRangeException(nameof(amount), "Damage must be at least 1.");
            l.Health = Math.Max(0, l.Health - amount);
            if (l.Health == 0 && l.Type == LocationType.Fob) Level(state, l, source);
            if (l.Health == 0 && l.Type == LocationType.Hq) HqFalls(state, l, source);
        }

        /// <summary>
        /// An HQ at 0 health ends the game (MAP-004, CMP-008, TRN-009), whoever or whatever took it there: the other Faction wins. If
        /// every HQ is at 0 (both fell in one action, DEC-134) the Faction that dealt the damage wins. If a neutral source (null) took
        /// them all to 0 in one action the game is a draw (DEC-136). "One action" is the same log length; a later action does not change
        /// the end. Interim (BS1 Feature): later commands are rejected.
        /// </summary>
        private static void HqFalls(GameState state, LocationState l, string? source)
        {
            if (state.IsDraw) return; // a draw is final: nobody wins it (DEC-136)
            if (l.Owner == null) return;
            if (state.Winner == null)
            {
                state.Winner = state.Factions.First(f => f.Id != l.Owner).Id;
                state.NeutralWinnerAtLog = source == null ? state.Log.Count : -1;
            }
            if (!state.Locations.Where(x => x.Type == LocationType.Hq).All(x => x.Health == 0)) return;
            if (source != null) state.Winner = source;
            else if (state.NeutralWinnerAtLog == state.Log.Count) { state.Winner = null; state.IsDraw = true; }
        }

        /// <summary>
        /// An FOB at 0 health becomes a neutral Supply ST (MAP-010, MAP-014, MAP-041): no owner, no health, no capture in progress, no
        /// Sabotage pause (CRD-024, DEC-135). Brigades on the hex stay. The bonus is paid now, once (MAP-009, interim: MAP-034 is
        /// proposed): half the first upgrade cost in SP to the reserve and CP, to the Faction that does not own the FOB, and to nobody
        /// when <paramref name="source"/> is null (a neutral faction took it).
        /// </summary>
        private void Level(GameState state, LocationState l, string? source)
        {
            var owner = l.Owner;
            if (source != null && owner != null)
            {
                var winner = state.Factions.First(f => f.Id != owner);
                winner.Reserve += Bonus(state.FobRules!.SpCost);
                winner.Cp += Bonus(state.FobRules.CpCost(0));
            }
            // The type of a card-placed FOB is in its Location, so the location is replaced (Location is immutable).
            l.Location = new Location(l.Id, LocationType.Supply, l.Position, null);
            l.Upgraded = false;
            l.Owner = null;
            l.Health = 0;
            l.Capturing = null;
            l.CapturingBrigade = null;
            l.IncomePaused = false;
            // FOW-022: the owner sees its FOB levelled, in sight or not. Only this location's record changes.
            if (owner != null) state.Factions.Single(f => f.Id == owner).Remember(l.Id, l.Owner, l.Type);
            // BRG-039: the owner no longer owns the location, so a roll made there is dropped.
            foreach (var f in state.Factions)
                if (f.PendingRoll != null && f.PendingRoll.LocationId == l.Id) f.PendingRoll = null;
        }

        /// <summary>Recovers one base, never above its maximum (MAP-038).</summary>
        internal void Recover(LocationState l)
        {
            var max = MaxHealth(l.Type);
            if (max == 0 || l.Health >= max) return;
            l.Health = Math.Min(max, l.Health + Gain(l.Type));
        }

        /// <summary>
        /// Heals a Brigade on a friendly HQ or FOB (MAP-039): P-MAP-12 of its maximum total health, rounded up, at least 1, spread over
        /// its Sections as whole numbers (BRG-041). Each Section takes an even share, capped at its damage. The leftover and any points a
        /// nearly full Section could not take go one each to the most damaged Sections that still have room, ties by Section order, until
        /// none is left or all are full. No random draw.
        /// </summary>
        internal void Heal(Brigade b, SectionTypeTable types)
        {
            var amount = (int)Math.Ceiling(_brigadeHealing * MaxTotal(b, types));
            if (amount < 1) amount = 1;
            Spread(b, types, amount);
        }

        /// <summary>A Brigade's maximum total health: the sum of its Sections' maximums.</summary>
        internal static int MaxTotal(Brigade b, SectionTypeTable types)
        {
            var total = 0;
            foreach (var s in b.Sections) total += types.Get(s.TypeId).Health;
            return total;
        }

        /// <summary>
        /// Spreads <paramref name="amount"/> points of health over a Brigade's Sections by BRG-041 and DEC-134: an even whole-number share
        /// each, capped at the Section's damage, then the rest one each to the most damaged Sections with room, ties by Section order.
        /// Shared by the turn-start healing (MAP-039) and the Heal Brigade Card. No random draw.
        /// </summary>
        internal static void Spread(Brigade b, SectionTypeTable types, int amount)
        {
            var n = b.Sections.Count;
            if (n == 0) return;
            var max = new int[n];
            for (var i = 0; i < n; i++) max[i] = types.Get(b.Sections[i].TypeId).Health;
            var share = amount / n;
            var pool = amount;
            for (var i = 0; i < n; i++)
            {
                var take = Math.Min(share, max[i] - b.Sections[i].Health);
                if (take < 0) take = 0;
                b.Sections[i].Health += take;
                pool -= take;
            }
            while (pool > 0)
            {
                var order = new System.Collections.Generic.List<int>();
                for (var i = 0; i < n; i++) if (b.Sections[i].Health < max[i]) order.Add(i);
                if (order.Count == 0) return;
                // Most damaged first; List.Sort is not stable, so the Section index is the tie-break.
                order.Sort((x, y) =>
                {
                    var c = (max[y] - b.Sections[y].Health).CompareTo(max[x] - b.Sections[x].Health);
                    return c != 0 ? c : x.CompareTo(y);
                });
                foreach (var i in order)
                {
                    if (pool == 0) break;
                    b.Sections[i].Health++;
                    pool--;
                }
            }
        }

        /// <summary>
        /// Takes <paramref name="amount"/> points of health from a Brigade's Sections by BRG-041: an even whole-number share each, capped
        /// at the Section's health, then the rest one each to the least damaged Sections still standing, ties by Section order, until
        /// none is left or all are at 0. A Section at 0 is destroyed, and a Brigade with none left is wiped out (BOM-017, BRG-023,
        /// UPK-004). No random draw. May only be called from inside a command's Apply (DLV-013).
        /// </summary>
        internal static void Damage(GameState state, Brigade b, int amount)
        {
            var n = b.Sections.Count;
            if (n == 0) return;
            var share = amount / n;
            var pool = amount;
            foreach (var s in b.Sections)
            {
                var take = Math.Min(share, s.Health);
                s.Health -= take;
                pool -= take;
            }
            // How far a Section is below its type's maximum; OrderBy is stable, so ties keep Section order.
            int Taken(Section s) => state.SectionTypes!.Get(s.TypeId).Health - s.Health;
            while (pool > 0 && b.Sections.Any(s => s.Health > 0))
                foreach (var s in b.Sections.Where(s => s.Health > 0).OrderBy(Taken).ToList())
                {
                    if (pool == 0) break;
                    s.Health--;
                    pool--;
                }
            for (var i = b.Sections.Count - 1; i >= 0; i--)
                if (b.Sections[i].Health == 0) state.RemoveSectionFromBrigade(b, i, wipedOut: true);
        }
    }
}
