using EtherSharp.Numerics;

namespace EtherSharp.Interpreter.Runtime.Memory;

internal readonly struct ReturnDataBuffer(ReadOnlyMemory<byte> data)
{
    public int Length => Data.Length;
    public ReadOnlyMemory<byte> Data { get; } = data;

    public bool TryCopyTo(UInt256 offset, LinearMemory.Slice destination)
    {
        if(offset > (UInt256) Length)
        {
            return false;
        }

        int start = (int) offset;
        if(destination.Length > Length - start)
        {
            return false;
        }

        Data.Span.Slice(start, destination.Length).CopyTo(destination.Span);
        return true;
    }
}
