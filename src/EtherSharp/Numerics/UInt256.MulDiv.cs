using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.X86;

namespace EtherSharp.Numerics;

public readonly partial struct UInt256
{
    /// <summary>
    /// Divides the exact product of two values by <paramref name="denominator"/>, checking whether the quotient exceeds <see cref="MaxValue"/>.
    /// </summary>
    /// <param name="x">The first factor.</param>
    /// <param name="y">The second factor.</param>
    /// <param name="denominator">The divisor.</param>
    /// <param name="result">The quotient rounded down, or zero if it overflows.</param>
    /// <returns><see langword="true"/> if the quotient overflows; otherwise, <see langword="false"/>.</returns>
    /// <remarks>The product is not truncated to 256 bits before division.</remarks>
    /// <exception cref="DivideByZeroException"><paramref name="denominator"/> is zero.</exception>
    [SkipLocalsInit]
    public static bool MulDivOverflow(in UInt256 x, in UInt256 y, in UInt256 denominator, out UInt256 result)
    {
        if(denominator.IsZero)
        {
            throw new DivideByZeroException();
        }

        Multiply(in x, in y, out var productLow, out var productHigh);
        // Match the scalar limb stores from the full-width multiplication.
        if((productHigh._u0 | productHigh._u1 | productHigh._u2 | productHigh._u3) == 0)
        {
            Divide(in productLow, in denominator, out result);
            return false;
        }

        // The quotient fits exactly when the divisor exceeds the high half.
        if(denominator <= productHigh)
        {
            result = default;
            return true;
        }

        int shift = TrailingZeroCount(in denominator);
        if((denominator >> shift).IsOne)
        {
            result = (productLow >> shift) | (productHigh << (256 - shift));
            return false;
        }

        Divide512By256(in productLow, in productHigh, in denominator, out result);
        return false;
    }

    /// <summary>
    /// Divides the 512-bit value <paramref name="high"/>:<paramref name="low"/> by <paramref name="divisor"/> using Knuth's Algorithm D.
    /// </summary>
    /// <remarks>Requires <paramref name="high"/> to be below <paramref name="divisor"/>, so the quotient fits in 256 bits.</remarks>
    [SkipLocalsInit]
    private static void Divide512By256(in UInt256 low, in UInt256 high, in UInt256 divisor, out UInt256 quotient)
    {
        int divisorLength = divisor._u3 != 0 ? 4 : divisor._u2 != 0 ? 3 : divisor._u1 != 0 ? 2 : 1;
        if(divisorLength == 1)
        {
            // The high half is below the divisor, so it is the running remainder of the leading limbs.
            ulong d = divisor._u0;
            ulong q3 = DivideRemainder128By64(high._u0, low._u3, d, out ulong remainder);
            ulong q2 = DivideRemainder128By64(remainder, low._u2, d, out remainder);
            ulong q1 = DivideRemainder128By64(remainder, low._u1, d, out remainder);
            ulong q0 = DivideRemainder128By64(remainder, low._u0, d, out _);
            quotient = new UInt256(q0, q1, q2, q3);
            return;
        }

        Span<ulong> dividend = stackalloc ulong[9];
        Span<ulong> normalizedDivisor = stackalloc ulong[4];
        Span<ulong> digits = stackalloc ulong[4];

        dividend[0] = low._u0;
        dividend[1] = low._u1;
        dividend[2] = low._u2;
        dividend[3] = low._u3;
        dividend[4] = high._u0;
        dividend[5] = high._u1;
        dividend[6] = high._u2;
        dividend[7] = high._u3;
        dividend[8] = 0;

        normalizedDivisor[0] = divisor._u0;
        normalizedDivisor[1] = divisor._u1;
        normalizedDivisor[2] = divisor._u2;
        normalizedDivisor[3] = divisor._u3;
        normalizedDivisor = normalizedDivisor[..divisorLength];

        // Shift the divisor's top bit into place so each quotient digit estimate is off by at most two.
        int shift = BitOperations.LeadingZeroCount(normalizedDivisor[^1]);
        if(shift != 0)
        {
            int reverseShift = 64 - shift;
            for(int i = normalizedDivisor.Length - 1; i > 0; i--)
            {
                normalizedDivisor[i] = (normalizedDivisor[i] << shift) | (normalizedDivisor[i - 1] >> reverseShift);
            }

            normalizedDivisor[0] <<= shift;
            for(int i = dividend.Length - 1; i > 0; i--)
            {
                dividend[i] = (dividend[i] << shift) | (dividend[i - 1] >> reverseShift);
            }

            dividend[0] <<= shift;
        }

        ulong divisorTop = normalizedDivisor[^1];
        ulong divisorNext = normalizedDivisor[^2];

        // The high half is below the divisor, so the quotient has exactly four digits.
        for(int j = 3; j >= 0; j--)
        {
            var window = dividend.Slice(j, divisorLength + 1);
            ulong windowTop = window[^1];
            ulong windowNext = window[^2];
            ulong windowThird = window[^3];

            ulong estimate;
            ulong estimateRemainder;
            bool remainderOverflow = false;
            if(windowTop >= divisorTop)
            {
                estimate = UInt64.MaxValue;
                estimateRemainder = windowNext + divisorTop;
                remainderOverflow = estimateRemainder < windowNext;
            }
            else
            {
                estimate = DivideRemainder128By64(windowTop, windowNext, divisorTop, out estimateRemainder);
            }

            // Correct the estimate using the next divisor limb; once the remainder overflows a limb the test can no longer hold.
            while(!remainderOverflow)
            {
                ulong productHigh = Math.BigMul(estimate, divisorNext, out ulong productLow);
                if(productHigh < estimateRemainder || (productHigh == estimateRemainder && productLow <= windowThird))
                {
                    break;
                }

                estimate--;
                ulong previousRemainder = estimateRemainder;
                estimateRemainder += divisorTop;
                remainderOverflow = estimateRemainder < previousRemainder;
            }

            ulong carry = 0;
            ulong borrow = 0;
            for(int i = 0; i < normalizedDivisor.Length; i++)
            {
                ulong productHigh = Math.BigMul(estimate, normalizedDivisor[i], out ulong productLow);
                productLow += carry;
                carry = productHigh + (productLow < carry ? 1UL : 0UL);

                ulong limb = window[i];
                ulong difference = limb - productLow;
                ulong differenceWithBorrow = difference - borrow;
                borrow = (difference > limb ? 1UL : 0UL) + (differenceWithBorrow > difference ? 1UL : 0UL);
                window[i] = differenceWithBorrow;
            }

            ulong subtrahend = carry + borrow;
            window[^1] = windowTop - subtrahend;

            // The estimate was one too large: add the divisor back.
            if(subtrahend > windowTop || subtrahend < carry)
            {
                estimate--;
                ulong addCarry = 0;
                for(int i = 0; i < normalizedDivisor.Length; i++)
                {
                    ulong limb = window[i];
                    ulong sum = limb + normalizedDivisor[i];
                    ulong sumWithCarry = sum + addCarry;
                    addCarry = (sum < limb ? 1UL : 0UL) + (sumWithCarry < sum ? 1UL : 0UL);
                    window[i] = sumWithCarry;
                }

                window[^1] += addCarry;
            }

            digits[j] = estimate;
        }

        quotient = new UInt256(digits[0], digits[1], digits[2], digits[3]);
    }

    /// <summary>
    /// Divides the 128-bit value <paramref name="high"/>:<paramref name="low"/> by <paramref name="divisor"/>.
    /// </summary>
    /// <remarks>Requires <paramref name="high"/> to be below <paramref name="divisor"/>, so the quotient fits in 64 bits.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong DivideRemainder128By64(ulong high, ulong low, ulong divisor, out ulong remainder)
    {
        if(X86Base.X64.IsSupported)
        {
#pragma warning disable SYSLIB5004 // DivRem is experimental.
            (ulong hardwareQuotient, remainder) = X86Base.X64.DivRem(low, high, divisor);
#pragma warning restore SYSLIB5004
            return hardwareQuotient;
        }

        ulong quotient = (ulong) (new UInt128(high, low) / divisor);
        // The remainder is below the divisor, so it is exact modulo 2^64.
        remainder = low - (quotient * divisor);
        return quotient;
    }
}
