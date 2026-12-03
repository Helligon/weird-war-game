using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// The further order after a Forced march halted before an unseen enemy (CRD-031): up to the unspent hexes, with no second Card,
    /// CP or SP, until the turn ends. The path rules are the Card's (CRD-022), an attack on the last hex included, and the hexes do not
    /// count toward the Slow cap. CRD-031 (DEC-146): exactly one further order; only if another unseen enemy halts it may the player order again with the hexes still left.
    /// </summary>
    public sealed class ForcedMarchContinueCommand : ICommand, IEquatable<ForcedMarchContinueCommand>
    {
        public const string TypeName = "continueForcedMarch";

        private readonly HexCoord[] _path;

        public ForcedMarchContinueCommand(string? faction, int brigadeId, IEnumerable<HexCoord> path)
        {
            Issuer = faction ?? "";
            BrigadeId = brigadeId;
            _path = path == null ? new HexCoord[0] : path.ToArray(); // as MoveBrigadeCommand: Validate rejects an empty path
        }

        public int BrigadeId { get; }

        /// <summary>The hexes entered, in order; the last may be the enemy attacked.</summary>
        public IReadOnlyList<HexCoord> Path => _path;

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;

        public string? Validate(GameState state)
        {
            if (state.Map == null) return "There is no campaign to march in";
            var mover = state.Brigades.FirstOrDefault(b => b.Id == BrigadeId);
            if (mover == null || mover.Faction != Issuer) return "There is no Brigade " + BrigadeId; // FOW-021
            if (mover.HasFoughtIn(state.TurnNumber)) return ForcedMarchCard.Fought(mover);
            var left = mover.MarchHexesLeftIn(state.TurnNumber);
            if (mover.HasBombardedIn(state.TurnNumber)) return ForcedMarchCard.Bombarded(mover);
            if (left == 0) return "Brigade " + BrigadeId + " has no unspent Forced march hexes (CRD-031)";
            if (_path.Length == 0) return "A further order must enter at least one hex";
            if (_path.Length > left) return "Brigade " + BrigadeId + " has " + left + " unspent Forced march hexes and this path has " + _path.Length + " (CRD-031)";
            return ForcedMarchCard.CheckPath(state, mover, _path);
        }

        public void Apply(GameState state)
        {
            var mover = state.Brigades.Single(b => b.Id == BrigadeId);
            var left = mover.MarchHexesLeftIn(state.TurnNumber);
            var walked = ForcedMarchCard.March(state, mover, _path);
            ForcedMarchCard.KeepUnspent(state, mover, walked == null ? 0 : left - walked.Value);
        }

        // The fields and their form are the move command's.
        public Dictionary<string, object?> ToJson() => new MoveBrigadeCommand(Issuer, BrigadeId, _path).ToJson();

        public static ForcedMarchContinueCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            var move = MoveBrigadeCommand.FromJson(json);
            return new ForcedMarchContinueCommand(move.Issuer, move.BrigadeId, move.Path);
        }

        public bool Equals(ForcedMarchContinueCommand? other) =>
            other != null && other.Issuer == Issuer && other.BrigadeId == BrigadeId && other._path.SequenceEqual(_path);
        public override bool Equals(object? obj) => Equals(obj as ForcedMarchContinueCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, BrigadeId, _path.Length);
    }
}
