using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Moves one of the issuer's Brigades along a path of adjacent hexes (TRN-002, SUP-005, RES-004). The path lists
    /// the hexes entered, in order, not the start hex. Validation covers the whole path, so a rejected move changes
    /// nothing. Apply then takes the SP hex by hex (TRN-029), spots locations from each hex entered (FOW-013) and counts the hexes moved this turn (SUP-024).
    ///
    /// Rules: SP is the limit (SUP-005); the SP comes only from the Brigade, never the reserve (SUP-015), and the Brigade stops on the last
    /// hex it can pay for (SUP-005, SUP-006; a move that cannot pay for the first hex is rejected). A Brigade with a Slow Section
    /// may move at most P-SUP-10 hexes per turn in total (TAG-010, SUP-024, SUP-025). Where P-DEM-04 is set (the demo), every
    /// Brigade is also held to it, counted the same way (DEM-008). A hex that is impassable terrain,
    /// off the map or held by an enemy cannot be entered (TRN-023, TRN-024). No Brigade may end its move on an occupied
    /// hex, friendly or enemy (TRN-020); a path may pass through a friendly Brigade (TRN-023 lists only enemies as blocking).
    /// An order whose last hex holds an enemy Brigade is an attack: the Brigade walks to the hex before it and the battle starts at once
    /// (TRN-003, TRN-008, BIN-001). It costs P-TRN-02 SP on top of the walk (TRN-036). Being next to an enemy has no effect.
    /// A path that runs into an enemy the issuer cannot see is accepted: the Brigade stops before it and no battle starts (TRN-041).
    /// A Brigade with exactly 0 SP may limp 1 hex for free, once per turn; the limp may be an attack on an adjacent enemy (TRN-039).
    /// A Brigade that has fought a battle cannot be ordered to move again that turn, an attack order included (TRN-031).
    /// A move may be split over the Actions phase (TRN-030) and a Brigade can move the turn it appears (TRN-032).
    /// </summary>
    public sealed class MoveBrigadeCommand : ICommand, IEquatable<MoveBrigadeCommand>
    {
        public const string TypeName = "moveBrigade";

        private readonly HexCoord[] _path;

        public MoveBrigadeCommand(string? faction, int brigadeId, IEnumerable<HexCoord> path)
        {
            Issuer = faction ?? "";
            BrigadeId = brigadeId;
            _path = path == null ? new HexCoord[0] : path.ToArray(); // null becomes an empty path (Validate rejects it): the reflection test GameStateTests.TEC_008_every_command_type... builds every command from null arguments
        }

        public int BrigadeId { get; }

        /// <summary>The hexes entered, in order.</summary>
        public IReadOnlyList<HexCoord> Path => _path;

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        /// <summary>One hex entered and what entering it costs.</summary>
        private readonly struct Step
        {
            public Step(HexCoord hex, int cost) { Hex = hex; Cost = cost; }
            public HexCoord Hex { get; }
            public int Cost { get; }
        }

        /// <summary>What a walk found: the steps to take, and the battle (if any) that starts.</summary>
        private sealed class Walked
        {
            public Brigade? Brigade;
            public List<Step> Steps = new List<Step>();
            /// <summary>Hexes that count towards the Slow cap: the whole ordered path, less an attacked (seen) enemy hex (interim, BT1-318) unless it is a limp attack (TRN-039).</summary>
            public int PathLength;
            /// <summary>The enemy Brigade the battle is against, or null for no battle (TRN-008).</summary>
            public Brigade? Foe;
            /// <summary>SP paid for the attack, on top of the hexes walked (TRN-036, P-TRN-02); 0 for no battle.</summary>
            public int AttackCost;
            /// <summary>True for the 0 SP limp: one hex, moved or attacked, for 0 SP, once per turn (TRN-039).</summary>
            public bool Limp;
            /// <summary>Input: judge the order as if unseen enemies were not there, without the cut before them (for <see cref="Probe"/>).</summary>
            public bool AsIfUnseenAbsent;
            /// <summary>Set when the only fault found by the walk is that the move would end on a friendly Brigade (TRN-020).</summary>
            public bool EndHeld;
        }

        /// <summary>
        /// The single walk along the path, used by both Validate and Apply so they cannot drift apart. It reads the state and
        /// never changes it. Returns a reason the move is rejected, or null.
        /// </summary>
        private string? Walk(GameState state, Walked w)
        {
            if (state.Map == null || state.Supply == null || state.MovementRules == null) return "There is no campaign to move in";
            var mover = state.Brigades.FirstOrDefault(b => b.Id == BrigadeId);
            if (mover == null || mover.Faction != Issuer) return "There is no Brigade " + BrigadeId; // FOW-021
            w.Brigade = mover;
            if (mover.HasFoughtIn(state.TurnNumber)) return "Brigade " + mover.Id + " has fought a battle this turn and cannot move again (TRN-031)";
            if (mover.HasBombardedIn(state.TurnNumber)) return ForcedMarchCard.Bombarded(mover);
            if (_path.Length == 0) return "A move must enter at least one hex";

            var map = state.Map;
            var perHex = state.Supply.CostPerHexOf(mover);
            var from = mover.Position;
            // TRN-041, FOW-003: the order is judged as if enemies the player cannot see were not there, so a rejection tells
            // nothing about them. The walk is cut before the first one only at the end.
            var halt = -1;
            for (var i = 0; i < _path.Length; i++)
            {
                var hex = _path[i];
                if (from.DistanceTo(hex) != 1) return "Hex " + hex + " is not next to " + from;
                if (!map.Contains(hex)) return "Hex " + hex + " is beyond the map edge (TRN-023)";
                var factor = state.TerrainCostFactor(hex);
                if (factor == null) return "Hex " + hex + " is impassable " + map.TerrainAt(hex).ToString().ToLowerInvariant() + " (TRN-023, TRN-024)";
                var holder = state.Brigades.FirstOrDefault(b => b.Id != mover.Id && b.Position == hex);
                if (holder != null && holder.Faction != mover.Faction)
                {
                    // TRN-041: "cannot see" is judged as the order is given.
                    if (state.IsHidden(Issuer, hex)) { if (halt < 0) halt = i; }
                    // TRN-008: an enemy on the last hex is the attack's target, not walked. Anywhere else it blocks (TRN-023).
                    else if (i != _path.Length - 1) return "Hex " + hex + " is held by an enemy Brigade (TRN-023)";
                    else
                    {
                        w.Foe = holder;
                        break;
                    }
                }
                // TRN-020: passing through a friendly Brigade is allowed (TRN-023 lists only enemy Brigades as blocking).
                w.Steps.Add(new Step(hex, perHex * factor.Value));
                from = hex;
            }
            var steps = w.Steps;
            w.PathLength = steps.Count;

            // TRN-008, TRN-020: the hex the attack comes from may not hold a friendly Brigade, however far SP would take the mover.
            if (w.Foe != null)
            {
                var onFrom = state.Brigades.FirstOrDefault(b => b.Id != mover.Id && b.Faction == mover.Faction && b.Position == from);
                if (onFrom != null) return "Hex " + from + " is held by Brigade " + onFrom.Id + "; an attack cannot come from it (TRN-008, TRN-020)";
            }

            // TRN-039 (DEC-127, DEC-141): at exactly 0 SP a one-hex order is free, once per turn, and counts towards the Slow cap
            // (P-SUP-10, PathLength). It may be at an adjacent enemy, which has no step and is not charged P-TRN-02 (TRN-036).
            if (mover.SP == 0)
            {
                if (mover.LimpTurn == state.TurnNumber) return "Brigade " + mover.Id + " has 0 SP and has already used its limp move this turn (TRN-039)";
                if (_path.Length != 1) return "A Brigade with 0 SP may limp 1 hex, not " + _path.Length + " (TRN-039)";
                w.Limp = true;
                w.PathLength = 1;
                if (steps.Count > 0) steps[0] = new Step(steps[0].Hex, 0);
            }

            // SUP-005, SUP-006: the Brigade stops on the last hex its own SP pays for (SUP-015: never the reserve).
            long left = mover.SP;
            var paid = 0;
            while (paid < steps.Count && steps[paid].Cost <= left) left -= steps[paid++].Cost;
            if (paid == 0 && steps.Count > 0) return "The Brigade has " + mover.SP + " SP and cannot pay " + steps[0].Cost + " for the first hex; SP may not go below 0 (SUP-006, SUP-015)";

            // TRN-036: the attack is paid after the whole walk. A Brigade that cannot pay both moves as far as it can and does not attack.
            if (w.Foe != null && !w.Limp)
            {
                var cost = state.MovementRules.AttackCost;
                if (paid == steps.Count && cost <= left) w.AttackCost = cost;
                else if (paid == 0) return "Attacking costs " + cost + " SP (P-TRN-02) and the Brigade has " + mover.SP + " (TRN-036)";
                else w.Foe = null;
            }
            steps.RemoveRange(paid, steps.Count - paid);

            // TRN-020: no Brigade may end its move on an occupied hex, so a move whose end (or SP stop) is a friendly-held
            // hex is rejected. A one-hex attack walks nothing.
            if (steps.Count > 0)
            {
                var end = steps[steps.Count - 1].Hex;
                var onEnd = state.Brigades.FirstOrDefault(b => b.Id != mover.Id && b.Faction == mover.Faction && b.Position == end);
                if (onEnd != null)
                {
                    w.EndHeld = true;
                    return "Hex " + end + " is held by Brigade " + onEnd.Id + "; two Brigades cannot share a hex (TRN-020)";
                }
            }

            // TRN-041: now cut the walk before the unseen enemy. No battle and no attack cost.
            if (halt >= 0 && !w.AsIfUnseenAbsent)
            {
                w.Foe = null;
                w.AttackCost = 0;
                if (steps.Count > halt) steps.RemoveRange(halt, steps.Count - halt);
            }
            return null;
        }

        public string? Validate(GameState state)
        {
            var w = new Walked();
            var reason = Walk(state, w);
            return reason ?? CheckHexCaps(state, w);
        }

        /// <summary>The Slow cap (SUP-025) and the demo's limit for every Brigade (DEM-008), counted the same way.</summary>
        private static string? CheckHexCaps(GameState state, Walked w)
        {
            var b = w.Brigade!;
            var moved = b.HexesMovedIn(state.TurnNumber);

            if (b.Sections.Any(s => state.SectionTypes!.Get(s.TypeId).Slow))
            {
                var cap = state.MovementRules!.SlowCap;
                if (moved + w.PathLength > cap)
                    return "A Slow Brigade may move " + cap + " hexes a turn (P-SUP-10); it has moved " + moved + " and this move adds " + w.PathLength;
            }

            var turnCap = state.MovementRules!.TurnCap;
            if (moved + w.PathLength > turnCap)
                return "A Brigade may move " + turnCap + " hexes a turn (P-DEM-04); it has moved " + moved + " and this move adds " + w.PathLength;

            return null;
        }

        /// <summary>
        /// For the reach query (SCR-015), by the same walk and checks as <see cref="Validate"/>, with unseen enemies taken as absent
        /// (TRN-041). Null unless the whole path can be walked and paid for. CanEnd is false when it can only be passed through
        /// (a friendly Brigade on its last hex, TRN-020). IsAttack is true when its last hex is attacked (TRN-008). Cost is the SP spent.
        /// </summary>
        internal (long Cost, bool CanEnd, bool IsAttack)? Probe(GameState state)
        {
            var w = new Walked { AsIfUnseenAbsent = true };
            var reason = Walk(state, w);
            if (reason != null && !w.EndHeld) return null;
            if (CheckHexCaps(state, w) != null) return null;
            var attack = w.Foe != null;
            if (w.Steps.Count != _path.Length - (attack ? 1 : 0)) return null;
            return (w.Steps.Sum(s => (long)s.Cost) + w.AttackCost, reason == null, attack);
        }

        public void Apply(GameState state)
        {
            var w = new Walked();
            Walk(state, w);
            var b = w.Brigade!;
            // A new turn starts the count afresh (SUP-024).
            if (b.MovedTurn != state.TurnNumber) { b.MovedTurn = state.TurnNumber; b.MovedHexes = 0; }
            if (w.Limp) b.LimpTurn = state.TurnNumber; // TRN-039
            foreach (var step in w.Steps)
            {
                // TRN-029: SP is taken as each hex is entered.
                b.SP -= step.Cost;
                b.Position = step.Hex;
                b.MovedHexes++;
                state.UpdateKnowledge(b.Faction); // FOW-013: spot from every hex entered, not only the last
            }
            // TRN-039: the limp attack walks nothing, but its hex counts toward the Slow cap (P-SUP-10).
            if (w.Limp && w.Foe != null) b.MovedHexes++;
            // TRN-036: the attack costs P-TRN-02 on top of the hexes walked.
            b.SP -= w.AttackCost;
            // TRN-003, TRN-008, BIN-001: "battle started", both Brigades on their own hexes, no outcome.
            if (w.Foe != null) state.StartBattle(b.Id, w.Foe.Id);
        }

        public Dictionary<string, object?> ToJson()
        {
            var path = new List<object?>();
            foreach (var hex in _path)
            {
                var (c, r) = hex.ToOffset();
                path.Add(new List<object?> { (long)c, (long)r });
            }
            return CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["brigade"] = (long)BrigadeId, ["path"] = path }, Issuer);
        }

        public static MoveBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var id = CommandRegistry.RequireLong(json, "brigade");
            if (id < int.MinValue || id > int.MaxValue) throw new JsonException("Field 'brigade' out of range");
            if (!json.TryGetValue("path", out var raw) || !(raw is List<object?> list)) throw new JsonException("Field 'path' must be an array of [column,row] pairs");
            var path = new List<HexCoord>();
            foreach (var item in list)
            {
                if (!(item is List<object?> pair) || pair.Count != 2 || !(pair[0] is long c) || !(pair[1] is long r)
                    || c < 0 || c > 100000 || r < 0 || r > 100000)
                    throw new JsonException("Each path entry must be a [column,row] pair of whole numbers");
                path.Add(HexCoord.FromOffset((int)c, (int)r));
            }
            return new MoveBrigadeCommand(CommandRegistry.OptionalIssuer(json), (int)id, path);
        }

        public bool Equals(MoveBrigadeCommand? other) =>
            other != null && other.Issuer == Issuer && other.BrigadeId == BrigadeId && other._path.SequenceEqual(_path);
        public override bool Equals(object? obj) => Equals(obj as MoveBrigadeCommand);
        public override int GetHashCode()
        {
            var h = new HashCode();
            h.Add(Issuer);
            h.Add(BrigadeId);
            foreach (var hex in _path) h.Add(hex);
            return h.ToHashCode();
        }
    }
}
