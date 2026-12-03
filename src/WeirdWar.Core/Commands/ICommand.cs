using System.Collections.Generic;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// A player action (DLV-013). The only way to change <see cref="GameState"/> is to apply a command
    /// through <see cref="GameState.ApplyCommand"/>. Commands are plain data so they can be saved or
    /// sent over a network (TEC-008): they serialise to JSON and read back equal.
    /// Implementations MUST override Equals and GetHashCode by value.
    /// </summary>
    public interface ICommand
    {
        /// <summary>Stable name used in the serialised form. Never rename once saved data exists.</summary>
        string Type { get; }

        /// <summary>
        /// Id of the Faction that issues the command (TRN-006). "" means no Faction: only a state without a campaign
        /// (no map, so no turns) accepts such a command.
        /// </summary>
        string Issuer { get; }

        /// <summary>
        /// The turn phase the command may be sent in (TRN-005), or null for any phase. Action commands (TRN-002)
        /// return <see cref="TurnPhase.Actions"/>. <see cref="GameState.ApplyCommand"/> checks this and the issuer
        /// before <see cref="Validate"/>, so a command cannot forget to.
        /// </summary>
        TurnPhase? RequiredPhase { get; }

        /// <summary>Returns null if the command is legal in this state, otherwise the reason it is not. MUST NOT change the state.</summary>
        string? Validate(GameState state);

        /// <summary>
        /// Changes the state. Only called after <see cref="Validate"/> returned null. MUST NOT throw once
        /// Validate has passed: a throw part-way would leave the state half-changed and the command unlogged.
        /// Do every check in Validate.
        /// </summary>
        void Apply(GameState state);

        /// <summary>The command's fields as JSON values (see Json). The "type" key is added by the serialiser.</summary>
        Dictionary<string, object?> ToJson();
    }
}

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Marks a command that may run in the setup phase (BRG-038). While <see cref="GameState.InSetup"/> only these are accepted,
    /// from any Faction and in any turn phase. The forming commands (BRG-037) are among them: the same commands form the starting Brigade.
    /// </summary>
    public interface ISetupCommand : ICommand
    {
    }

    /// <summary>
    /// Marks a command that answers a pending battle: one of its choices or its result. Only these are accepted while a battle is
    /// unsettled (BIN-014), so a command without this mark is locked out by default. Either side may send it whoever's turn it is, because the battle starts
    /// during the attacker's turn (TRN-008) and the defender chooses too (BIN-009). Validate MUST check the issuer is the right side.
    /// </summary>
    public interface IBattleResponseCommand : ICommand
    {
    }

    /// <summary>A setup command that exists only in the setup phase (pick officer, BRG-038): rejected once the game has left setup.</summary>
    public interface ISetupOnlyCommand : ISetupCommand
    {
    }
}
