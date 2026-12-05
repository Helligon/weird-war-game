using WeirdWar.Core.Battle;

namespace WeirdWar.Core.Tests;

public class BattleNumberTests
{
    private static Fixed Raw(long raw) => Fixed.FromRaw(raw);

    [Fact]
    public void MUL_016_fixed_point_arithmetic_gives_pinned_values()
    {
        var a = Fixed.FromRatio(7, 2);   // 3.5
        var b = Fixed.FromRatio(-5, 4);  // -1.25

        Assert.Equal(229376, a.Raw);
        Assert.Equal(-81920, b.Raw);
        Assert.Equal(196608, Fixed.FromInt(3).Raw);
        Assert.Equal(147456, (a + b).Raw);
        Assert.Equal(311296, (a - b).Raw);
        Assert.Equal(-286720, (a * b).Raw);
        Assert.Equal(-183500, (a / b).Raw);
        Assert.Equal(81920, (-b).Raw);
        Assert.Equal(81920, Fixed.Abs(b).Raw);
        Assert.Equal(21845, Fixed.FromRatio(1, 3).Raw);
    }

    [Fact]
    public void MUL_016_fixed_point_rounds_toward_zero()
    {
        Assert.Equal(0, (Raw(1) * Raw(1)).Raw);
        Assert.Equal(0, (Raw(-1) * Raw(1)).Raw);
        Assert.Equal(-21845, Fixed.FromRatio(-1, 3).Raw);
    }

    [Fact]
    public void MUL_016_fixed_point_compares_by_value()
    {
        Assert.True(Fixed.FromInt(1) < Fixed.FromInt(2));
        Assert.True(Fixed.FromInt(2) >= Fixed.FromInt(2));
        Assert.True(Fixed.FromInt(-1) <= Fixed.Zero);
        Assert.True(Fixed.One > Fixed.Zero);
        Assert.True(Fixed.FromRatio(4, 2) == Fixed.FromInt(2));
        Assert.True(Fixed.One != Fixed.Zero);
    }

    [Fact]
    public void MUL_016_fixed_point_overflow_and_bad_input_throw_instead_of_wrapping()
    {
        var big = Fixed.FromInt(1_000_000);

        Assert.Throws<OverflowException>(() => big * big);
        Assert.Throws<OverflowException>(() => Raw(long.MaxValue) + Raw(1));
        Assert.Throws<DivideByZeroException>(() => Fixed.One / Fixed.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => Fixed.Sqrt(Raw(-1)));
    }

    [Fact]
    public void MUL_016_square_root_gives_pinned_values()
    {
        Assert.Equal(0, Fixed.Sqrt(Fixed.Zero).Raw);
        Assert.Equal(131072, Fixed.Sqrt(Fixed.FromInt(4)).Raw);
        Assert.Equal(92681, Fixed.Sqrt(Fixed.FromInt(2)).Raw);
    }

    [Fact]
    public void MUL_016_vector_operations_give_pinned_values()
    {
        var a = new FixedVector2(Fixed.FromInt(3), Fixed.FromInt(4));
        var b = new FixedVector2(Fixed.FromInt(-2), Fixed.FromInt(1));

        Assert.Equal(new FixedVector2(Fixed.One, Fixed.FromInt(5)), a + b);
        Assert.Equal(new FixedVector2(Fixed.FromInt(5), Fixed.FromInt(3)), a - b);
        Assert.Equal(new FixedVector2(Fixed.FromInt(6), Fixed.FromInt(8)), a * Fixed.FromInt(2));
        Assert.Equal(Fixed.FromInt(-2), FixedVector2.Dot(a, b));
        Assert.Equal(Fixed.FromInt(11), FixedVector2.Cross(a, b));
        Assert.Equal(Fixed.FromInt(25), a.LengthSquared);
        Assert.Equal(Fixed.FromInt(5), a.Length);
        Assert.Equal(39321, a.Normalized().X.Raw);
        Assert.Equal(52428, a.Normalized().Y.Raw);
        Assert.Equal(default, default(FixedVector2).Normalized());
    }

    [Theory]
    [InlineData(0, 65536, 0)]
    [InlineData(30, 56756, 32768)]
    [InlineData(45, 46341, 46341)]
    [InlineData(90, 0, 65536)]
    [InlineData(135, -46341, 46341)]
    [InlineData(180, -65536, 0)]
    [InlineData(270, 0, -65536)]
    [InlineData(-60, 32768, -56756)]
    public void MUL_016_cosine_and_sine_give_pinned_values(int degrees, long cos, long sin)
    {
        var angle = FixedAngle.FromDegrees(degrees);

        Assert.Equal(cos, angle.Cos().Raw);
        Assert.Equal(sin, angle.Sin().Raw);
    }

    [Theory]
    [InlineData(1, 0, 0L)]
    [InlineData(1, 1, 536870912L)]
    [InlineData(0, 1, 1073741824L)]
    [InlineData(-1, 0, 2147483648L)]
    [InlineData(0, -1, 3221225472L)]
    [InlineData(3, 4, 633866811L)]
    public void MUL_016_the_angle_of_a_vector_is_within_a_pinned_tolerance(int x, int y, long expected)
    {
        var angle = FixedAngle.Atan2(Fixed.FromInt(y), Fixed.FromInt(x));

        // 2^32 units to a turn; 8 units is under a millionth of a degree.
        var error = unchecked((int)(angle.Raw - (uint)expected));
        Assert.InRange(error, -8, 8);
    }

    [Fact]
    public void MUL_016_angle_of_a_vector_is_pinned_exactly_and_zero_for_no_vector()
    {
        var first = FixedAngle.Atan2(Fixed.FromInt(4), Fixed.FromInt(3));

        Assert.Equal(633866810u, first.Raw);
        Assert.Equal(0u, FixedAngle.Atan2(Fixed.Zero, Fixed.Zero).Raw);
    }

    [Fact]
    public void MUL_016_angles_wrap_and_give_the_shortest_signed_difference()
    {
        var a = FixedAngle.FromDegrees(270);
        var b = FixedAngle.FromDegrees(180);

        Assert.Equal(1073741824u, (a + b).Raw);
        Assert.Equal(3221225472u, FixedAngle.FromDegrees(-90).Raw);
        Assert.Equal(1073741824, FixedAngle.FromDegrees(45).SignedDifference(FixedAngle.FromDegrees(315)));
        Assert.Equal(-1073741824, FixedAngle.FromDegrees(315).SignedDifference(FixedAngle.FromDegrees(45)));
    }
}
