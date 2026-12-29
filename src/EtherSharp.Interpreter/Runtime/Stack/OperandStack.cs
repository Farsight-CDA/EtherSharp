using EtherSharp.Contract;
using EtherSharp.Interpreter.Runtime.Tracing;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace EtherSharp.Interpreter.Runtime.Stack;

internal sealed class OperandStack : IInterpreterStack, IDisposable
{
    public int Count { get; private set; }
    public bool IsFull => Count == EvmConstants.MAX_STACK_DEPTH;
    private UInt256[] _values = ArrayPool<UInt256>.Shared.Rent(EvmConstants.MAX_STACK_DEPTH);

    public SpeculativeStack CreateOverlay(int stackDepth)
        => new(_values.AsSpan(0, stackDepth));

    UInt256 IInterpreterStack.Peek(int index)
        => (uint) index < (uint) Count
            ? _values[Count - index - 1]
            : throw new ArgumentOutOfRangeException(nameof(index), index, "Index must refer to a word on the stack.");

    bool IInterpreterStack.TryPeek(int index, out UInt256 value)
    {
        if((uint) index >= (uint) Count)
        {
            value = default;
            return false;
        }

        value = _values[Count - index - 1];
        return true;
    }

    public bool TryPush<T>(in T value)
        where T : struct, IStackValue<T>
    {
        if(IsFull)
        {
            return false;
        }

        Push(in value);
        return true;
    }

    public void Push<T>(in T value)
        where T : struct, IStackValue<T>
    {
        if(IsFull)
        {
            throw new InvalidOperationException("Operand stack is full.");
        }

        _values[Count] = T.ToStackWord(in value);
        Count++;
    }

    public bool TryPop<T>(out T value)
        where T : struct, IStackValue<T>
    {
        if(Count == 0)
        {
            value = default;
            return false;
        }

        Count--;
        value = T.FromStackWord(in _values[Count]);
        return true;
    }

    public bool TryPop<TFirst, TSecond>(out TFirst first, out TSecond second)
        where TFirst : struct, IStackValue<TFirst>
        where TSecond : struct, IStackValue<TSecond>
    {
        if(Count < 2)
        {
            first = default;
            second = default;
            return false;
        }

        Count--;
        first = TFirst.FromStackWord(in _values[Count]);
        Count--;
        second = TSecond.FromStackWord(in _values[Count]);
        return true;
    }

    public bool TryPop<TFirst, TSecond, TThird>(out TFirst first, out TSecond second, out TThird third)
        where TFirst : struct, IStackValue<TFirst>
        where TSecond : struct, IStackValue<TSecond>
        where TThird : struct, IStackValue<TThird>
    {
        if(Count < 3)
        {
            first = default;
            second = default;
            third = default;
            return false;
        }

        Count--;
        first = TFirst.FromStackWord(in _values[Count]);
        Count--;
        second = TSecond.FromStackWord(in _values[Count]);
        Count--;
        third = TThird.FromStackWord(in _values[Count]);
        return true;
    }

    public bool TryPop<TFirst, TSecond, TThird, TFourth>(
        out TFirst first,
        out TSecond second,
        out TThird third,
        out TFourth fourth
    )
        where TFirst : struct, IStackValue<TFirst>
        where TSecond : struct, IStackValue<TSecond>
        where TThird : struct, IStackValue<TThird>
        where TFourth : struct, IStackValue<TFourth>
    {
        if(Count < 4)
        {
            first = default;
            second = default;
            third = default;
            fourth = default;
            return false;
        }

        Count--;
        first = TFirst.FromStackWord(in _values[Count]);
        Count--;
        second = TSecond.FromStackWord(in _values[Count]);
        Count--;
        third = TThird.FromStackWord(in _values[Count]);
        Count--;
        fourth = TFourth.FromStackWord(in _values[Count]);
        return true;
    }

    public readonly ref struct CallOperands(ReadOnlySpan<UInt256> words)
    {
        private readonly ReadOnlySpan<UInt256> _words = words;

        public UInt256 RequestedGas => _words[^1];
        public Address Target => Address.FromRightAligned((Bytes32) _words[^2]);
        public UInt256 Value => _words.Length == 7 ? _words[^3] : UInt256.Zero;
        public UInt256 InputOffset => _words[3];
        public UInt256 InputLength => _words[2];
        public UInt256 OutputOffset => _words[1];
        public UInt256 OutputLength => _words[0];
    }

    // The next push can overwrite the borrowed words.
    public bool TryPopCall(EvmOpcode opcode, out CallOperands operands)
    {
        int count = opcode is EvmOpcode.Call or EvmOpcode.CallCode ? 7 : 6;
        if(Count < count)
        {
            operands = default;
            return false;
        }

        Count -= count;
        operands = new CallOperands(_values.AsSpan(Count, count));
        return true;
    }

    // Replace the deepest operand with the result, avoiding copies of the input words.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryApplyBinary(EvmOpcode opcode)
    {
        if(Count < 2)
        {
            return false;
        }

        _values[Count - 2] = EvmWordOperations.Binary(opcode, in _values[Count - 1], in _values[Count - 2]);
        Count--;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryApplyUnary(EvmOpcode opcode)
    {
        if(Count == 0)
        {
            return false;
        }

        _values[Count - 1] = EvmWordOperations.Unary(opcode, in _values[Count - 1]);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryApplyModular(EvmOpcode opcode)
    {
        if(Count < 3)
        {
            return false;
        }

        _values[Count - 3] = EvmWordOperations.Modular(
            opcode, in _values[Count - 1], in _values[Count - 2], in _values[Count - 3]
        );
        Count -= 2;
        return true;
    }

    public bool TryDup(int depth)
    {
        if(depth <= 0 || depth > Count || IsFull)
        {
            return false;
        }

        _values[Count] = _values[Count - depth];
        Count++;
        return true;
    }

    public bool TrySwap(int depth)
    {
        if(depth <= 0 || depth >= Count)
        {
            return false;
        }

        int topIndex = Count - 1;
        int swapIndex = topIndex - depth;
        (_values[topIndex], _values[swapIndex]) = (_values[swapIndex], _values[topIndex]);
        return true;
    }

    public void Dispose()
    {
        var values = _values;
        _values = [];
        Count = 0;
        if(values.Length != 0)
        {
            ArrayPool<UInt256>.Shared.Return(values);
        }
    }
}
