using System;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The number type of battle state (MUL-016): a signed 64-bit count of 1/65536ths. Integer arithmetic only, so
    /// every platform gets the same result. Multiplying and dividing round toward zero. Overflow throws.
    /// <para>The usable range is smaller than the 64 bits suggest. <c>a * b</c> throws once the size of the product
    /// reaches 2^31 (about 2.1 billion), and <c>a / b</c> once the size of <c>a</c> reaches 2^31. So squaring, as in
    /// <see cref="FixedVector2.LengthSquared"/> and <see cref="FixedVector2.Length"/>, throws for a vector component
    /// of 46,341 or more.</para>
    /// </summary>
    public readonly struct Fixed : IEquatable<Fixed>, IComparable<Fixed>
    {
        private const long Scale = 1L << 16;

        private Fixed(long raw) { Raw = raw; }

        /// <summary>The value times 65536.</summary>
        public long Raw { get; }

        public static Fixed Zero => default;
        public static Fixed One => new Fixed(Scale);

        public static Fixed FromRaw(long raw) => new Fixed(raw);
        public static Fixed FromInt(int value) => new Fixed(value * Scale);
        public static Fixed FromRatio(int numerator, int denominator) => FromInt(numerator) / FromInt(denominator);

        public static Fixed operator +(Fixed a, Fixed b) => new Fixed(checked(a.Raw + b.Raw));
        public static Fixed operator -(Fixed a, Fixed b) => new Fixed(checked(a.Raw - b.Raw));
        public static Fixed operator -(Fixed a) => new Fixed(checked(-a.Raw));
        public static Fixed operator *(Fixed a, Fixed b) => new Fixed(checked(a.Raw * b.Raw) / Scale);
        public static Fixed operator /(Fixed a, Fixed b) => new Fixed(checked(a.Raw * Scale) / b.Raw);

        public static bool operator ==(Fixed a, Fixed b) => a.Raw == b.Raw;
        public static bool operator !=(Fixed a, Fixed b) => a.Raw != b.Raw;
        public static bool operator <(Fixed a, Fixed b) => a.Raw < b.Raw;
        public static bool operator >(Fixed a, Fixed b) => a.Raw > b.Raw;
        public static bool operator <=(Fixed a, Fixed b) => a.Raw <= b.Raw;
        public static bool operator >=(Fixed a, Fixed b) => a.Raw >= b.Raw;

        public static Fixed Abs(Fixed a) => a.Raw < 0 ? -a : a;

        /// <summary>The square root, rounded down.</summary>
        public static Fixed Sqrt(Fixed a)
        {
            if (a.Raw < 0) throw new ArgumentOutOfRangeException(nameof(a));
            return new Fixed(IntegerSqrt(checked((ulong)a.Raw * (ulong)Scale)));
        }

        /// <summary>Bit-by-bit integer square root, rounded down.</summary>
        internal static long IntegerSqrt(ulong value)
        {
            ulong result = 0;
            ulong bit = 1UL << 62;
            while (bit > value) bit >>= 2;
            while (bit != 0)
            {
                if (value >= result + bit)
                {
                    value -= result + bit;
                    result = (result >> 1) + bit;
                }
                else result >>= 1;
                bit >>= 2;
            }
            return (long)result;
        }

        public bool Equals(Fixed other) => Raw == other.Raw;
        public override bool Equals(object? obj) => obj is Fixed other && Equals(other);
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fixed other) => Raw.CompareTo(other.Raw);
        public override string ToString() => "Fixed(raw " + Raw + ")";
    }
}
