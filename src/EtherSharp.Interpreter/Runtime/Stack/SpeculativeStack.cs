using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers;

namespace EtherSharp.Interpreter.Runtime.Stack;

// The untouched prefix is borrowed from the suspended frame. Only the suffix is writable.
// A null word is an unknown value, distinct from an empty stack.
internal ref struct SpeculativeStack
{
    public readonly ref struct Checkpoint
    {
        private readonly UInt256?[]? _buffer;

        public int PrefixLength { get; }
        public ReadOnlySpan<UInt256?> Suffix { get; }

        public Checkpoint(int prefixLength, scoped ReadOnlySpan<UInt256?> suffix)
        {
            PrefixLength = prefixLength;
            if(!suffix.IsEmpty)
            {
                _buffer = ArrayPool<UInt256?>.Shared.Rent(suffix.Length);
                suffix.CopyTo(_buffer);
                Suffix = _buffer.AsSpan(0, suffix.Length);
            }
        }

        public void Dispose()
        {
            if(_buffer is not null)
            {
                ArrayPool<UInt256?>.Shared.Return(_buffer);
            }
        }
    }

    private readonly ReadOnlySpan<UInt256> _original;
    private readonly UInt256?[] _overlay;
    private int _prefixLength;
    private int _count;

    public readonly bool IsFull => _count == EvmConstants.MAX_STACK_DEPTH;

    public SpeculativeStack(ReadOnlySpan<UInt256> original)
    {
        _original = original;
        _overlay = ArrayPool<UInt256?>.Shared.Rent(EvmConstants.MAX_STACK_DEPTH);
        _prefixLength = _original.Length;
        _count = _prefixLength;
    }

    public readonly Checkpoint CreateCheckpoint()
        => new Checkpoint(_prefixLength, _overlay.AsSpan(_prefixLength, _count - _prefixLength));

    public void Restore(scoped in Checkpoint checkpoint)
    {
        _prefixLength = checkpoint.PrefixLength;
        _count = _prefixLength + checkpoint.Suffix.Length;
        checkpoint.Suffix.CopyTo(_overlay.AsSpan(_prefixLength));
    }

    public bool TryPush<T>(in T value)
        where T : struct, IStackValue<T>
        => TryPushWord(T.ToStackWord(in value));

    public bool TryPush<T>(in T? value)
        where T : struct, IStackValue<T>
        => value is { } known
            ? TryPush(in known)
            : TryPushUnknown();

    public bool TryPushUnknown()
        => TryPushWord(null);

    private bool TryPushWord(UInt256? value)
    {
        if(IsFull)
        {
            return false;
        }

        _overlay[_count++] = value;
        return true;
    }

    public bool TryPop<T>(out T? value)
        where T : struct, IStackValue<T>
    {
        if(_count == 0)
        {
            value = null;
            return false;
        }

        value = Pop<T>();
        return true;
    }

    public bool TryPop<TFirst, TSecond>(out TFirst? first, out TSecond? second)
        where TFirst : struct, IStackValue<TFirst>
        where TSecond : struct, IStackValue<TSecond>
    {
        if(_count < 2)
        {
            first = null;
            second = null;
            return false;
        }

        first = Pop<TFirst>();
        second = Pop<TSecond>();
        return true;
    }

    public bool TryPop<TFirst, TSecond, TThird>(out TFirst? first, out TSecond? second, out TThird? third)
        where TFirst : struct, IStackValue<TFirst>
        where TSecond : struct, IStackValue<TSecond>
        where TThird : struct, IStackValue<TThird>
    {
        if(_count < 3)
        {
            first = null;
            second = null;
            third = null;
            return false;
        }

        first = Pop<TFirst>();
        second = Pop<TSecond>();
        third = Pop<TThird>();
        return true;
    }

    private T? Pop<T>()
        where T : struct, IStackValue<T>
    {
        _count--;
        var word = _count < _prefixLength ? _original[--_prefixLength] : _overlay[_count];
        return word is { } known ? T.FromStackWord(in known) : null;
    }

    public bool TryDrop(int count)
    {
        if(_count < count)
        {
            return false;
        }

        _count -= count;
        _prefixLength = Math.Min(_prefixLength, _count);
        return true;
    }

    public bool TryDup(int depth)
    {
        int index = _count - depth;
        return index >= 0 && TryPushWord(index < _prefixLength ? _original[index] : _overlay[index]);
    }

    public bool TrySwap(int depth)
    {
        int top = _count - 1;
        int index = top - depth;
        if(index < 0)
        {
            return false;
        }

        // SWAP is the only operation that writes below the top of the stack.
        while(_prefixLength > index)
        {
            _prefixLength--;
            _overlay[_prefixLength] = _original[_prefixLength];
        }

        (_overlay[top], _overlay[index]) = (_overlay[index], _overlay[top]);
        return true;
    }

    public readonly void Dispose()
        => ArrayPool<UInt256?>.Shared.Return(_overlay);
}
