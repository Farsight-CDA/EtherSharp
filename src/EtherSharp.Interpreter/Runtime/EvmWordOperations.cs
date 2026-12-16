using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace EtherSharp.Interpreter.Runtime;

internal static class EvmWordOperations
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static UInt256 Unary(EvmOpcode opcode, in UInt256 value)
        => opcode switch
        {
            EvmOpcode.IsZero => value.IsZero ? UInt256.One : UInt256.Zero,
            EvmOpcode.Not => ~value,
            EvmOpcode.Clz => (UInt256) UInt256.LeadingZeroCount(in value),
            _ => throw new UnreachableException()
        };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static UInt256 Binary(EvmOpcode opcode, in UInt256 first, in UInt256 second)
        => opcode switch
        {
            EvmOpcode.Add => first + second,
            EvmOpcode.Mul => first * second,
            EvmOpcode.Sub => first - second,
            EvmOpcode.Div or EvmOpcode.SDiv or EvmOpcode.Mod or EvmOpcode.SMod when second.IsZero => UInt256.Zero,
            EvmOpcode.Div => first / second,
            // EVM SDIV wraps MinValue / -1 back to MinValue.
            EvmOpcode.SDiv when second == UInt256.MaxValue && first == (UInt256) Int256.MinValue => first,
            EvmOpcode.SDiv => (UInt256) ((Int256) first / (Int256) second),
            EvmOpcode.Mod => first % second,
            EvmOpcode.SMod when second == UInt256.MaxValue => UInt256.Zero,
            EvmOpcode.SMod => (UInt256) ((Int256) first % (Int256) second),
            EvmOpcode.Exp => UInt256.Pow(first, second),
            EvmOpcode.SignExtend => SignExtend(in first, in second),
            EvmOpcode.Lt => first < second ? UInt256.One : UInt256.Zero,
            EvmOpcode.Gt => first > second ? UInt256.One : UInt256.Zero,
            EvmOpcode.SLt => (Int256) first < (Int256) second ? UInt256.One : UInt256.Zero,
            EvmOpcode.SGt => (Int256) first > (Int256) second ? UInt256.One : UInt256.Zero,
            EvmOpcode.Eq => first == second ? UInt256.One : UInt256.Zero,
            EvmOpcode.And => first & second,
            EvmOpcode.Or => first | second,
            EvmOpcode.Xor => first ^ second,
            EvmOpcode.Byte => first < Bytes32.BYTE_LENGTH ? (UInt256) ((Bytes32) second)[(int) first] : UInt256.Zero,
            EvmOpcode.Shl => first >= Bytes32.BIT_LENGTH ? UInt256.Zero : second << (int) first,
            EvmOpcode.Shr => first >= Bytes32.BIT_LENGTH ? UInt256.Zero : second >> (int) first,
            EvmOpcode.Sar when first >= Bytes32.BIT_LENGTH => ((Int256) second).IsNegative ? UInt256.MaxValue : UInt256.Zero,
            EvmOpcode.Sar => (UInt256) ((Int256) second >> (int) first),
            _ => throw new UnreachableException()
        };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static UInt256 Modular(EvmOpcode opcode, in UInt256 first, in UInt256 second, in UInt256 modulus)
    {
        if(modulus.IsZero)
        {
            return UInt256.Zero;
        }

        UInt256 result;
        switch(opcode)
        {
            case EvmOpcode.AddMod:
                UInt256.AddMod(first, second, modulus, out result);
                break;
            case EvmOpcode.MulMod:
                UInt256.MultiplyMod(first, second, modulus, out result);
                break;
            default:
                throw new UnreachableException();
        }

        return result;
    }

    private static UInt256 SignExtend(in UInt256 byteIndex, in UInt256 value)
    {
        if(byteIndex >= Bytes32.BYTE_LENGTH)
        {
            return value;
        }

        int shift = (Bytes32.BYTE_LENGTH - 1 - (int) byteIndex) * 8;
        return (UInt256) (((Int256) value << shift) >> shift);
    }
}
