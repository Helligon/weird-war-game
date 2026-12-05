using System;

namespace WeirdWar.Screen
{
    /// <summary>
    /// A turn that eases to its target as a critically damped spring (PCH-012): it speeds up, slows down and does not
    /// pass the target. It is solved exactly, so the frame rate does not matter. Angles are in turns, anticlockwise,
    /// and are not wrapped.
    /// </summary>
    public sealed class EasedTurn
    {
        // About a thousandth of a degree, and as little speed.
        private const double Near = 3e-6;

        private readonly double _rate;
        private double _speed;

        /// <param name="easingSeconds">Roughly the time to cover most of a turn.</param>
        public EasedTurn(double easingSeconds, double start = 0)
        {
            if (easingSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(easingSeconds));
            _rate = 2 / easingSeconds;
            Current = Target = start;
        }

        public double Current { get; private set; }
        public double Target { get; set; }

        public void Advance(double seconds)
        {
            var offset = Current - Target;
            var pull = _speed + _rate * offset;
            var decay = Math.Exp(-_rate * seconds);
            var next = (offset + pull * seconds) * decay;
            _speed = (_speed - _rate * pull * seconds) * decay;
            // Crossing can only happen when the target was pulled back during a turn; stop on it.
            if (offset * next < 0 || (Math.Abs(next) < Near && Math.Abs(_speed) < Near * _rate))
            {
                next = 0;
                _speed = 0;
            }
            Current = Target + next;
        }
    }
}
