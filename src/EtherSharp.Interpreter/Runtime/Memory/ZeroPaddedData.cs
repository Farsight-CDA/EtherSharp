using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.Interpreter.Runtime.Memory;

internal readonly struct ZeroPaddedData(ReadOnlyMemory<byte> data)
{
    public int Length => data.Length;
    public ReadOnlyMemory<byte> Data => data;

    public byte this[int index]
    {
        get {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return index < Length ? data.Span[index] : (byte) 0;
        }
    }

    public Bytes32 ReadAtOffset(in UInt256 offset)
        => offset >= (UInt256) Length
            ? Bytes32.Zero
            : ReadAtOffset((int) offset);

    private Bytes32 ReadAtOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);

        return (Length - offset) switch
        {
            >= Bytes32.BYTE_LENGTH => Bytes32.FromBytes(data.Span.Slice(offset, Bytes32.BYTE_LENGTH)),
            <= 0 => Bytes32.Zero,
            _ => ReadPartialWord(data.Span[offset..])
        };
    }

    private static Bytes32 ReadPartialWord(ReadOnlySpan<byte> remaining)
    {
        Span<byte> value = stackalloc byte[Bytes32.BYTE_LENGTH];
        value.Clear();
        remaining.CopyTo(value);
        return Bytes32.FromBytes(value);
    }

    public void CopyTo(UInt256 offset, LinearMemory.Slice destination)
    {
        destination.Span.Clear();
        if(offset >= (UInt256) Length)
        {
            return;
        }

        int start = (int) offset;
        data.Span.Slice(start, Math.Min(destination.Length, Length - start)).CopyTo(destination.Span);
    }
}
