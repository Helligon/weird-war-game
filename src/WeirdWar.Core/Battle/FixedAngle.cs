using System;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// An angle as a fraction of a turn: 2^32 units to a full turn, so it wraps by itself. Anticlockwise from the
    /// positive x axis. Trigonometry is integer CORDIC, never the platform's (MUL-016).
    /// </summary>
    public readonly struct FixedAngle : IEquatable<FixedAngle>
    {
        private const long TurnUnits = 1L << 32;
        private const int QuarterTurn = 1 << 30;

        /// <summary>atan(2^-i) in angle units.</summary>
        private static readonly int[] ArcTangents =
        {
            536870912, 316933406, 167458907, 85004756, 42667331, 21354465, 10679838, 5340245, 2670163, 1335087,
            667544, 333772, 166886, 83443, 41722, 20861, 10430, 5215, 2608, 1304, 652, 326, 163, 81, 41, 20, 10,
            5, 3, 1, 1
        };

        /// <summary>The reciprocal of the CORDIC gain, times 2^30.</summary>
        private const long Gain = 652032874;

        private FixedAngle(uint raw) { Raw = raw; }

        public uint Raw { get; }

        public static FixedAngle FromRaw(uint raw) => new FixedAngle(raw);

        /// <summary>Whole degrees; any value, negative included.</summary>
        public static FixedAngle FromDegrees(int degrees) => new FixedAngle(unchecked((uint)(degrees % 360 * TurnUnits / 360)));

        public static FixedAngle operator +(FixedAngle a, FixedAngle b) => new FixedAngle(unchecked(a.Raw + b.Raw));
        public static FixedAngle operator -(FixedAngle a, FixedAngle b) => new FixedAngle(unchecked(a.Raw - b.Raw));

        /// <summary>The shortest way from <paramref name="from"/> to this angle, in angle units; positive is anticlockwise.</summary>
        public int SignedDifference(FixedAngle from) => unchecked((int)(Raw - from.Raw));

        public Fixed Cos() => CosSin().Cos;
        public Fixed Sin() => CosSin().Sin;

        private (Fixed Cos, Fixed Sin) CosSin()
        {
            // CORDIC only converges within a quarter turn either side of zero: turn the far half round and negate.
            long rest = unchecked((int)Raw);
            var flip = rest > QuarterTurn || rest < -QuarterTurn;
            if (flip) rest += rest > 0 ? -2L * QuarterTurn : 2L * QuarterTurn;

            long x = Gain, y = 0;
            for (var i = 0; i < ArcTangents.Length; i++)
            {
                long dx = y >> i, dy = x >> i;
                if (rest >= 0) { x -= dx; y += dy; rest -= ArcTangents[i]; }
                else { x += dx; y -= dy; rest += ArcTangents[i]; }
            }
            if (flip) { x = -x; y = -y; }
            return (ToFixed(x), ToFixed(y));
        }

        /// <summary>From 2^30 scale to Fixed, rounded to nearest.</summary>
        private static Fixed ToFixed(long value) => Fixed.FromRaw((value + (1L << 13)) >> 14);

        /// <summary>The angle of the vector (x, y); zero for the zero vector.</summary>
        public static FixedAngle Atan2(Fixed y, Fixed x)
        {
            long vx = x.Raw, vy = y.Raw;
            if (vx == 0 && vy == 0) return default;

            // Scale to a fixed magnitude so short vectors are as precise as long ones, with room to grow.
            while (vx >= 1L << 41 || vx <= -(1L << 41) || vy >= 1L << 41 || vy <= -(1L << 41)) { vx >>= 1; vy >>= 1; }
            while (vx < 1L << 40 && vx > -(1L << 40) && vy < 1L << 40 && vy > -(1L << 40)) { vx *= 2; vy *= 2; }

            long angle = 0;
            if (vx < 0) { vx = -vx; vy = -vy; angle = 2L * QuarterTurn; }
            for (var i = 0; i < ArcTangents.Length; i++)
            {
                long dx = vy >> i, dy = vx >> i;
                if (vy > 0) { vx += dx; vy -= dy; angle += ArcTangents[i]; }
                else if (vy < 0) { vx -= dx; vy += dy; angle -= ArcTangents[i]; }
            }
            return new FixedAngle(unchecked((uint)angle));
        }

        public bool Equals(FixedAngle other) => Raw == other.Raw;
        public override bool Equals(object? obj) => obj is FixedAngle other && Equals(other);
        public override int GetHashCode() => Raw.GetHashCode();
        public override string ToString() => "FixedAngle(raw " + Raw + ")";
    }
}
