using System.Numerics;
using System.Runtime.CompilerServices;

namespace EtherSharp.Numerics;

public readonly partial struct Int256 :
    IComparisonOperators<Int256, Int256, bool>,
    IUnaryPlusOperators<Int256, Int256>,
    IUnaryNegationOperators<Int256, Int256>,
    IAdditionOperators<Int256, Int256, Int256>,
    ISubtractionOperators<Int256, Int256, Int256>,
    IMultiplyOperators<Int256, Int256, Int256>,
    IDivisionOperators<Int256, Int256, Int256>,
    IModulusOperators<Int256, Int256, Int256>,
    IBitwiseOperators<Int256, Int256, Int256>,
    IShiftOperators<Int256, int, Int256>,
    IIncrementOperators<Int256>,
    IDecrementOperators<Int256>
{
    /// <summary>
    /// Determines whether two values are equal.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(in Int256 a, in Int256 b)
        => a.Equals(in b);

    /// <inheritdoc cref="operator ==(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator ==(Int256 a, Int256 b)
        => a == b;

    /// <summary>
    /// Determines whether two values are not equal.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(in Int256 a, in Int256 b)
        => !a.Equals(in b);

    /// <inheritdoc cref="operator !=(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator !=(Int256 a, Int256 b)
        => a != b;

    /// <summary>
    /// Determines whether the first value is less than the second value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <(in Int256 a, in Int256 b)
        => AsUpstream(in a) < AsUpstream(in b);

    /// <inheritdoc cref="operator &lt;(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator <(Int256 a, Int256 b)
        => a < b;

    /// <summary>
    /// Determines whether the first value is greater than the second value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >(in Int256 a, in Int256 b)
        => AsUpstream(in a) > AsUpstream(in b);

    /// <inheritdoc cref="operator >(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator >(Int256 a, Int256 b)
        => a > b;

    /// <summary>
    /// Determines whether the first value is less than or equal to the second value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator <=(in Int256 a, in Int256 b)
        => !(AsUpstream(in a) > AsUpstream(in b));

    /// <inheritdoc cref="operator &lt;=(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator <=(Int256 a, Int256 b)
        => a <= b;

    /// <summary>
    /// Determines whether the first value is greater than or equal to the second value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator >=(in Int256 a, in Int256 b)
        => !(AsUpstream(in a) < AsUpstream(in b));

    /// <inheritdoc cref="operator >=(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static bool operator >=(Int256 a, Int256 b)
        => a >= b;

    /// <summary>
    /// Returns the value unchanged.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator +(in Int256 value)
        => value;

    /// <inheritdoc cref="operator +(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator +(Int256 value)
        => +value;

    /// <summary>
    /// Negates a value, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator -(in Int256 value)
    {
        Negate(in value, out var result);
        return result;
    }

    /// <inheritdoc cref="operator -(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator -(Int256 value)
        => unchecked(-value);

    /// <summary>
    /// Negates a value.
    /// </summary>
    /// <exception cref="OverflowException">The value is <see cref="MinValue"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked -(in Int256 value)
        => value == MinValue
            ? throw new OverflowException()
            : -value;

    /// <inheritdoc cref="operator checked -(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked -(Int256 value)
        => checked(-value);

    /// <summary>
    /// Adds two values, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator +(in Int256 a, in Int256 b)
    {
        Add(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator +(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator +(Int256 a, Int256 b)
        => unchecked(a + b);

    /// <summary>
    /// Adds two values.
    /// </summary>
    /// <exception cref="OverflowException">The sum is outside the signed 256-bit range.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked +(in Int256 a, in Int256 b)
        => Add(in a, in b, out var result)
            ? throw new OverflowException()
            : result;

    /// <inheritdoc cref="operator checked +(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked +(Int256 a, Int256 b)
        => checked(a + b);

    /// <summary>
    /// Subtracts two values, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator -(in Int256 a, in Int256 b)
    {
        Subtract(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator -(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator -(Int256 a, Int256 b)
        => unchecked(a - b);

    /// <summary>
    /// Subtracts two values.
    /// </summary>
    /// <exception cref="OverflowException">The difference is outside the signed 256-bit range.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked -(in Int256 a, in Int256 b)
        => Subtract(in a, in b, out var result)
            ? throw new OverflowException()
            : result;

    /// <inheritdoc cref="operator checked -(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked -(Int256 a, Int256 b)
        => checked(a - b);

    /// <summary>
    /// Multiplies two values, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator *(in Int256 a, in Int256 b)
    {
        Multiply(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator *(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator *(Int256 a, Int256 b)
        => unchecked(a * b);

    /// <summary>
    /// Multiplies two values.
    /// </summary>
    /// <exception cref="OverflowException">The product is outside the signed 256-bit range.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked *(in Int256 a, in Int256 b)
        => MultiplyOverflow(in a, in b, out var result)
            ? throw new OverflowException()
            : result;

    /// <inheritdoc cref="operator checked *(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked *(Int256 a, Int256 b)
        => checked(a * b);

    /// <summary>
    /// Divides two values, returning the quotient truncated toward zero.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="b"/> is zero.</exception>
    /// <exception cref="OverflowException"><paramref name="a"/> is <see cref="MinValue"/> and <paramref name="b"/> is minus one, including in an unchecked context.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator /(in Int256 a, in Int256 b)
    {
        Divide(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator /(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator /(Int256 a, Int256 b)
        => a / b;

    /// <summary>
    /// Computes the remainder of dividing <paramref name="a"/> by <paramref name="b"/>.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="b"/> is zero.</exception>
    /// <exception cref="OverflowException"><paramref name="a"/> is <see cref="MinValue"/> and <paramref name="b"/> is minus one, including in an unchecked context.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator %(in Int256 a, in Int256 b)
    {
        Remainder(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator %(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator %(Int256 a, Int256 b)
        => a % b;

    /// <summary>
    /// Increments a value, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator ++(in Int256 value)
        => unchecked(value + One);

    /// <inheritdoc cref="operator ++(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator ++(Int256 value)
        => unchecked(++value);

    /// <summary>
    /// Increments a value.
    /// </summary>
    /// <exception cref="OverflowException">The value is <see cref="MaxValue"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked ++(in Int256 value)
        => value == MaxValue
            ? throw new OverflowException()
            : unchecked(value + One);

    /// <inheritdoc cref="operator checked ++(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked ++(Int256 value)
        => checked(++value);

    /// <summary>
    /// Decrements a value, wrapping in two's-complement form on overflow.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator --(in Int256 value)
        => unchecked(value - One);

    /// <inheritdoc cref="operator --(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator --(Int256 value)
        => unchecked(--value);

    /// <summary>
    /// Decrements a value.
    /// </summary>
    /// <exception cref="OverflowException">The value is <see cref="MinValue"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator checked --(in Int256 value)
        => value == MinValue
            ? throw new OverflowException()
            : unchecked(value - One);

    /// <inheritdoc cref="operator checked --(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator checked --(Int256 value)
        => checked(--value);

    /// <summary>
    /// Computes the bitwise AND of two 256-bit two's-complement representations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator &(in Int256 a, in Int256 b)
    {
        And(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator &amp;(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator &(Int256 a, Int256 b)
        => a & b;

    /// <summary>
    /// Computes the bitwise OR of two 256-bit two's-complement representations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator |(in Int256 a, in Int256 b)
    {
        Or(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator |(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator |(Int256 a, Int256 b)
        => a | b;

    /// <summary>
    /// Computes the bitwise exclusive OR of two 256-bit two's-complement representations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator ^(in Int256 a, in Int256 b)
    {
        Xor(in a, in b, out var result);
        return result;
    }

    /// <inheritdoc cref="operator ^(in Int256, in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator ^(Int256 a, Int256 b)
        => a ^ b;

    /// <summary>
    /// Complements every bit of the 256-bit two's-complement representation.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator ~(in Int256 value)
    {
        Not(in value, out var result);
        return result;
    }

    /// <inheritdoc cref="operator ~(in Int256)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator ~(Int256 value)
        => ~value;

    /// <summary>
    /// Shifts left, discarding bits shifted out of the two's-complement representation.
    /// </summary>
    /// <remarks>Only the low eight bits of the shift count are used: <c>n &amp; 255</c>.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator <<(in Int256 a, int n)
    {
        ShiftLeft(in a, n, out var result);
        return result;
    }

    /// <inheritdoc cref="operator &lt;&lt;(in Int256, Int32)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator <<(Int256 a, int n)
        => a << n;

    /// <summary>
    /// Shifts right, filling the vacated high bits with the sign bit.
    /// </summary>
    /// <remarks>Only the low eight bits of the shift count are used: <c>n &amp; 255</c>.</remarks>
    // Rider formats this as 'operator >> (' while dotnet format requires 'operator >>(', keep Rider out of it
    // @formatter:off
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator >>(in Int256 a, int n)
    {
        ShiftRightArithmetic(in a, n, out var result);
        return result;
    }

    /// <inheritdoc cref="operator >>(in Int256, Int32)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator >>(Int256 a, int n)
        => a >> n;
    // @formatter:on

    /// <summary>
    /// Shifts right, filling the vacated high bits with zero regardless of the sign.
    /// </summary>
    /// <remarks>Only the low eight bits of the shift count are used: <c>n &amp; 255</c>.</remarks>
    // @formatter:off
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Int256 operator >>>(in Int256 a, int n)
    {
        ShiftRightLogical(in a, n, out var result);
        return result;
    }

    /// <inheritdoc cref="operator >>>(in Int256, Int32)"/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [OverloadResolutionPriority(-1)]
    public static Int256 operator >>>(Int256 a, int n)
        => a >>> n;
    // @formatter:on
}
