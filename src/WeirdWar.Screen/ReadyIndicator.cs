using System;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>Whether the Officer's weapon can fire now (CMD-029).</summary>
    public enum WeaponState { NotReady, Waiting, Ready }

    /// <summary>
    /// What the third-person ready indicator shows (CMD-029, DEC-179): ready, waiting for the next shot (CMD-022) with the
    /// time left, or not ready because firing is refused for another reason: sprinting (CMD-025), or the battle not yet
    /// started. It only reads the battle, so the state hash is the same with or without it.
    /// </summary>
    public readonly struct ReadyIndicator
    {
        private ReadyIndicator(WeaponState state, float charged, float secondsLeft)
        {
            State = state;
            Charged = charged;
            SecondsLeft = secondsLeft;
        }

        public WeaponState State { get; }

        /// <summary>How far on the way to the next shot, 0 to 1: a bar's fill. 1 when ready, 0 when not ready.</summary>
        public float Charged { get; }

        /// <summary>Seconds until the weapon is ready again. 0 unless waiting.</summary>
        public float SecondsLeft { get; }

        /// <summary>The words to show.</summary>
        public string Text => State == WeaponState.Ready ? "READY"
            : State == WeaponState.Waiting ? "RELOAD " + SecondsLeft.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s"
            : "NOT READY";

        /// <summary>The indicator for this Officer now. Rate of fire and the next shot's time are read from the battle.</summary>
        public static ReadyIndicator Of(BattleState state, BattleOfficer officer)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (officer == null) throw new ArgumentNullException(nameof(officer));
            if (officer.IsDead || state.AwaitsDeployment || state.AwaitsOfficerChoice || officer.IsSprinting)
                return new ReadyIndicator(WeaponState.NotReady, 0, 0);
            var left = officer.NextFiringStep - state.Step;
            if (left <= 0) return new ReadyIndicator(WeaponState.Ready, 1, 0);
            var steps = (float)state.Settings.StepsPerSecond;
            var charged = officer.FiringInterval > 0 ? 1 - Math.Min(1f, left / (float)officer.FiringInterval) : 0;
            return new ReadyIndicator(WeaponState.Waiting, charged, left / steps);
        }
    }
}
