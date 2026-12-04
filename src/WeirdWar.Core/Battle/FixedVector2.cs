using System;

namespace WeirdWar.Core.Battle
{
    /// <summary>A point or direction on the battlefield plane, in fixed-point (MUL-016).</summary>
    public readonly struct FixedVector2 : IEquatable<FixedVector2>
    {
        public FixedVector2(Fixed x, Fixed y) { X = x; Y = y; }

        public Fixed X { get; }
        public Fixed Y { get; }

        public static FixedVector2 operator +(FixedVector2 a, FixedVector2 b) => new FixedVector2(a.X + b.X, a.Y + b.Y);
        public static FixedVector2 operator -(FixedVector2 a, FixedVector2 b) => new FixedVector2(a.X - b.X, a.Y - b.Y);
        public static FixedVector2 operator *(FixedVector2 a, Fixed scale) => new FixedVector2(a.X * scale, a.Y * scale);

        public static Fixed Dot(FixedVector2 a, FixedVector2 b) => a.X * b.X + a.Y * b.Y;
        public static Fixed Cross(FixedVector2 a, FixedVector2 b) => a.X * b.Y - a.Y * b.X;

        public Fixed LengthSquared => Dot(this, this);

        /// <summary>The length, rounded down. Taken from the raw values, so squaring loses no precision.</summary>
        public Fixed Length =>
            Fixed.FromRaw(Fixed.IntegerSqrt(checked((ulong)(X.Raw * X.Raw) + (ulong)(Y.Raw * Y.Raw))));

        /// <summary>The direction with length one (rounded toward zero), or zero for the zero vector.</summary>
        public FixedVector2 Normalized()
        {
            var length = Length;
            return length == Fixed.Zero ? default : new FixedVector2(X / length, Y / length);
        }

        public bool Equals(FixedVector2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object? obj) => obj is FixedVector2 other && Equals(other);
        public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Y.GetHashCode());
        public override string ToString() => "(" + X + ", " + Y + ")";
    }
}
