using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers;

namespace EtherSharp.Interpreter.Runtime.Memory;

// Borrow the suspended frame's initialized bytes. Only speculative writes need storage.
internal ref struct SpeculativeMemory(ReadOnlySpan<byte> original, int maxSize)
{
    private readonly record struct Write(int Offset, int Length, Bytes32? Value);

    private readonly ReadOnlySpan<byte> _original = original;
    private readonly int _maxSize = maxSize;
    private Write[]? _writes;
    private int _count;
    private int? _size = original.Length;

    public readonly UInt256? Size => _size is { } size ? (UInt256) size : null;

    public Bytes32? Load(in UInt256? offset)
    {
        if(offset is not { } known || !TryAccess(in known, Bytes32.BYTE_LENGTH))
        {
            _size = null;
            return null;
        }

        int start = (int) known;
        Span<byte> word = stackalloc byte[Bytes32.BYTE_LENGTH];
        word.Clear();
        if(start < _original.Length)
        {
            _original.Slice(start, Math.Min(word.Length, _original.Length - start)).CopyTo(word);
        }

        // Replay overlapping writes in order. A later write can make unknown bytes known again.
        uint unknown = 0;
        foreach(ref readonly var write in _writes.AsSpan(0, _count))
        {
            int from = Math.Max(start, write.Offset);
            int to = Math.Min(start + word.Length, write.Offset + write.Length);
            if(from >= to)
            {
                continue;
            }

            uint mask = (UInt32.MaxValue >> (word.Length - (to - from))) << (from - start);
            if(write.Value is not { } value)
            {
                unknown |= mask;
                continue;
            }

            var bytes = value.DangerousGetReadOnlySpan()[^write.Length..];
            bytes.Slice(from - write.Offset, to - from).CopyTo(word[(from - start)..]);
            unknown &= ~mask;
        }

        return unknown == 0 ? Bytes32.FromBytes(word) : null;
    }

    public bool TryStore(in UInt256 offset, in Bytes32? value, bool singleByte)
    {
        int length = singleByte ? 1 : Bytes32.BYTE_LENGTH;
        if(!TryAccess(in offset, (UInt256) length))
        {
            return false;
        }

        Append(new Write((int) offset, length, value));
        return true;
    }

    public bool TryStoreUnknown(in UInt256 offset, in UInt256 length)
    {
        if(!TryAccess(in offset, in length))
        {
            return false;
        }

        Append(new Write((int) offset, (int) length, null));
        return true;
    }

    private bool TryAccess(in UInt256 offset, in UInt256 length)
    {
        if(!LinearMemory.TryGetRequiredSize(in offset, in length, _maxSize, out int requiredSize))
        {
            return false;
        }

        if(requiredSize > _size)
        {
            _size = requiredSize;
        }

        return true;
    }

    private void Append(in Write write)
    {
        _writes ??= ArrayPool<Write>.Shared.Rent(8);
        if(_count == _writes.Length)
        {
            var larger = ArrayPool<Write>.Shared.Rent(_count * 2);
            _writes.CopyTo(larger, 0);
            ArrayPool<Write>.Shared.Return(_writes);
            _writes = larger;
        }

        _writes[_count++] = write;
    }

    public readonly void Dispose()
    {
        if(_writes is not null)
        {
            ArrayPool<Write>.Shared.Return(_writes);
        }
    }
}
