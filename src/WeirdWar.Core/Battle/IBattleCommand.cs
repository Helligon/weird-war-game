namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// A battle action (DLV-013): the only way to change <see cref="BattleState"/>, apart from the clock.
    /// Implementations MUST be immutable plain data, because the log keeps them for replay.
    /// </summary>
    public interface IBattleCommand
    {
        /// <summary>The command's type and every field, as invariant text. It enters the state hash.</summary>
        string Canonical { get; }

        /// <summary>Null if the command is legal now, otherwise the reason it is not. MUST NOT change the state.</summary>
        string? Validate(BattleState state);

        /// <summary>
        /// Changes the state. Only called after <see cref="Validate"/> returned null; MUST NOT throw. All range checks,
        /// including that <see cref="Fixed"/> arithmetic will not overflow, belong in <see cref="Validate"/>. A throw
        /// from here is a bug that is fatal to the battle: the state may be partly changed and no longer matches the log,
        /// so it MUST NOT be used further.
        /// </summary>
        void Apply(BattleState state);
    }
}
