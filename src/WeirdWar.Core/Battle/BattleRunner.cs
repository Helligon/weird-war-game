using System;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// Turns real elapsed time into the battle's fixed steps, calling the AI before each one (AIO-008). It is not
    /// part of the state: pausing and frame lengths change only when steps are taken, never what they do (MUL-015).
    /// Player commands go straight to <see cref="State"/> (DLV-013).
    /// The host measures the time and passes it in as whole microseconds: battle code reads no clock (MUL-016).
    /// </summary>
    public sealed class BattleRunner
    {
        private const long MicrosecondsPerSecond = 1_000_000;

        private readonly BattleAi _ai;

        // Time not yet stepped, in microseconds times steps a second, so that a step is a whole number of them.
        private long _pending;

        public BattleRunner(BattleState state, BattleAi ai)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            // DEP-001: the AI side finishes without input. Rejected, so not logged, on a map without zones.
            State.ApplyCommand(new FinishDeployingCommand(ai.Side));
        }

        public BattleState State { get; }

        /// <summary>The side the AI commands, as an index into <see cref="BattleState.Sides"/> (AIO-008).</summary>
        public int AiSide => _ai.Side;

        /// <summary>While on, time passed is dropped, not saved up.</summary>
        public bool Paused { get; set; }

        /// <summary>Takes the steps now due after <paramref name="elapsed"/> real time and returns how many.</summary>
        public int Elapse(long microseconds)
        {
            if (microseconds < 0) throw new ArgumentOutOfRangeException(nameof(microseconds));
            // Nor is time saved up, or any AI order given, while an Officer is still to be chosen (PCH-002) or a side is
            // still deploying (DEP-001).
            if (Paused || State.AwaitsOfficerChoice || State.AwaitsDeployment) return 0;
            _pending = checked(_pending + microseconds * State.Settings.StepsPerSecond);
            var taken = 0;
            while (_pending >= MicrosecondsPerSecond && State.Report == null)
            {
                _pending -= MicrosecondsPerSecond;
                _ai.Command(State);
                State.Advance();
                taken++;
            }
            return taken;
        }
    }
}
