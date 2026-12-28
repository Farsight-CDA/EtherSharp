using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers.Binary;
using System.ComponentModel;

namespace EtherSharp.ABI.Types;

/// <summary>
/// Provides ABI encode type wrappers.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class AbiTypes
{
    private static void WriteWord(Span<byte> buffer, uint value)
    {
        buffer[..28].Clear();
        BinaryPrimitives.WriteUInt32BigEndian(buffer[28..32], value);
    }

    private static void WriteWord(Span<byte> buffer, ulong value)
    {
        buffer[..24].Clear();
        BinaryPrimitives.WriteUInt64BigEndian(buffer[24..32], value);
    }

    private static void WriteWord(Span<byte> buffer, long value)
    {
        if(value < 0)
        {
            buffer[..24].Fill(0xFF);
        }
        else
        {
            buffer[..24].Clear();
        }

        BinaryPrimitives.WriteInt64BigEndian(buffer[24..32], value);
    }

    private static void WriteWord(Span<byte> buffer, in Numerics.UInt256 value)
        => BinaryPrimitives.WriteUInt256BigEndian(buffer, in value);

    private static void WriteWord(Span<byte> buffer, in Numerics.Int256 value)
        => BinaryPrimitives.WriteInt256BigEndian(buffer, in value);

    private static void WriteWord(Span<byte> buffer, in EtherSharp.Types.Address value)
    {
        buffer[..12].Clear();
        value.CopyTo(buffer[12..32]);
    }

    private static void WriteWord<TBytes>(Span<byte> buffer, in TBytes value)
        where TBytes : struct, IFixedBytes<TBytes>
    {
        value.CopyTo(buffer[..TBytes.BYTE_LENGTH]);
        buffer[TBytes.BYTE_LENGTH..32].Clear();
    }
}
