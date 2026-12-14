using EtherSharp.Contract.Sections;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers.Binary;
using System.Numerics;

namespace EtherSharp.Contract;

/// <summary>
/// Represents EVM bytecode without a specific role.
/// </summary>
/// <remarks>
/// Use <see cref="EvmRuntimeCode"/> for code stored at an account and <see cref="EvmInitCode"/> for contract creation code.
/// Instances can be shared across calls and interpreters, including their lazily initialized analysis.
/// </remarks>
/// <param name="byteCode">The bytecode bytes. The backing memory must not be modified while the bytecode is in use.</param>
public closed class EvmByteCode(ReadOnlyMemory<byte> byteCode) : IEquatable<EvmByteCode>
{
    private byte[]? _pushDataBits;
    private PushDataMap PushDataMap => new(
        Volatile.Read(ref _pushDataBits)
        ?? Interlocked.CompareExchange(ref _pushDataBits, PushDataMap.BuildBits(ByteCode.Span), null)
        ?? _pushDataBits!
    );

    /// <summary>
    /// Raw bytecode bytes.
    /// </summary>
    public ReadOnlyMemory<byte> ByteCode { get; } = byteCode;

    /// <summary>
    /// The length of the bytecode.
    /// </summary>
    public int Length => ByteCode.Length;

    /// <summary>
    /// Checks whether a <c>JUMP</c> or <c>JUMPI</c> instruction can target the given byte offset.
    /// </summary>
    /// <param name="destination">The zero-based byte offset in the bytecode.</param>
    /// <returns>
    /// <see langword="true"/> if the offset is in bounds and points to a <c>JUMPDEST</c> opcode
    /// outside <c>PUSH</c> data; otherwise, <see langword="false"/>.
    /// </returns>
    public bool IsValidJumpDestination(in UInt256 destination)
        => destination < (UInt256) Length
            && ByteCode.Span[(int) destination] == (byte) EvmOpcode.JumpDest
            && !PushDataMap.IsPushData((int) destination);

    /// <inheritdoc/>
    public bool Equals(EvmByteCode? other)
        => other is not null && GetType() == other.GetType() && ByteCode.Equals(other.ByteCode);

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => obj is EvmByteCode other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
        => ByteCode.GetHashCode();

    /// <summary>Checks whether two values have the same role and refer to the same bytecode memory and slice.</summary>
    public static bool operator ==(EvmByteCode? left, EvmByteCode? right)
        => ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    /// <summary>Checks whether two values differ in role, bytecode memory, or slice.</summary>
    public static bool operator !=(EvmByteCode? left, EvmByteCode? right)
        => !(left == right);

    /// <summary>
    /// Checks if the given opcode exists in the contract code, ignoring bytes used as PUSH data and compiler metadata.
    /// </summary>
    /// <param name="opcode">The opcode to find.</param>
    /// <returns>True if the opcode appears outside PUSH data; otherwise false.</returns>
    public bool ContainsOpcode(EvmOpcode opcode)
    {
        var byteCode = EvmBytecodeMetadata.GetExecutableByteCode(ByteCode).Span;

        for(int i = 0; i < byteCode.Length; i++)
        {
            byte currentOpcode = byteCode[i];

            if(currentOpcode == (byte) opcode)
            {
                return true;
            }

            if(EvmOpcodeUtils.TryGetPushLength(currentOpcode, out int pushLength))
            {
                i += pushLength;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if the given contract code implements the function from the given function section.
    /// </summary>
    /// <typeparam name="TFunctionsSection"></typeparam>
    /// <returns></returns>
    public bool HasFunctions<TFunctionsSection>()
        where TFunctionsSection : IFunctionsSection
        => HasFunctions(TFunctionsSection.GetSelectors());

    /// <summary>
    /// Checks if the given contract code implements the function from the given generated function type.
    /// </summary>
    /// <typeparam name="TFunction"></typeparam>
    /// <returns></returns>
    public bool HasFunction<TFunction>()
        where TFunction : IGeneratedFunction
        => HasFunction(TFunction.Selector);

    /// <summary>
    /// Heuristically checks for the generated function's selector in PUSH constants.
    /// </summary>
    /// <typeparam name="TFunction"></typeparam>
    /// <returns></returns>
    public bool ContainsCallSelector<TFunction>()
        where TFunction : IGeneratedFunction
        => ContainsCallSelector(TFunction.Selector);

    /// <summary>
    /// Heuristically checks for a function selector in PUSH constants.
    /// </summary>
    /// <param name="selector"></param>
    /// <returns></returns>
    public bool ContainsCallSelector(Bytes4 selector)
        => CountPushedSelector(selector, 1) > 0;

    /// <summary>
    /// Heuristically counts the PUSH constants containing the generated function's selector.
    /// </summary>
    /// <typeparam name="TFunction"></typeparam>
    /// <returns>The number of PUSH instructions whose data contains the selector.</returns>
    public int CountCallSelector<TFunction>()
        where TFunction : IGeneratedFunction
        => CountCallSelector(TFunction.Selector);

    /// <summary>
    /// Heuristically counts the PUSH constants containing a function selector.
    /// </summary>
    /// <param name="selector"></param>
    /// <returns>The number of PUSH instructions whose data contains the selector.</returns>
    public int CountCallSelector(Bytes4 selector)
        => CountPushedSelector(selector, Int32.MaxValue);

    /// <summary>
    /// Heuristically checks for all given function selectors in PUSH constants.
    /// </summary>
    /// <param name="selectors"></param>
    /// <returns></returns>
    public bool ContainsCallSelector(params ReadOnlySpan<Bytes4> selectors)
    {
        foreach(var selector in selectors)
        {
            if(!ContainsCallSelector(selector))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements a set of function selectors
    /// </summary>
    /// <param name="selectors"></param>
    /// <returns></returns>
    public bool HasFunctions(IEnumerable<ReadOnlyMemory<byte>> selectors)
    {
        foreach(var requiredSelector in selectors)
        {
            if(!HasFunctionSelector(requiredSelector.Span))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements all given function selectors.
    /// </summary>
    /// <param name="selectors"></param>
    /// <returns></returns>
    public bool HasFunctions(params ReadOnlySpan<Bytes4> selectors)
    {
        foreach(var selector in selectors)
        {
            if(!HasFunction(selector))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements a function selector.
    /// </summary>
    /// <param name="selector"></param>
    /// <returns></returns>
    public bool HasFunction(Bytes4 selector)
    {
        Span<byte> selectorBytes = stackalloc byte[Bytes4.BYTE_LENGTH];
        selector.CopyTo(selectorBytes);
        return HasFunctionSelector(selectorBytes);
    }

    /// <summary>
    /// Checks if the given contract code implements the events from the given logs section.
    /// </summary>
    /// <typeparam name="TLogsSection"></typeparam>
    /// <returns></returns>
    public bool HasEvents<TLogsSection>()
        where TLogsSection : ILogsSection
        => HasEvents(TLogsSection.GetTopics());

    /// <summary>
    /// Checks if the given contract code implements the event from the given generated log type.
    /// </summary>
    /// <typeparam name="TLog"></typeparam>
    /// <returns></returns>
    public bool HasEvent<TLog>()
        where TLog : IGeneratedLog
        => HasEvent(TLog.Topic);

    /// <summary>
    /// Checks if the given contract code implements a set of event topics
    /// </summary>
    /// <param name="topics"></param>
    /// <returns></returns>
    public bool HasEvents(IEnumerable<ReadOnlyMemory<byte>> topics)
    {
        foreach(var requiredTopic in topics)
        {
            if(!HasEventTopic(requiredTopic.Span))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements all given event topics.
    /// </summary>
    /// <param name="topics"></param>
    /// <returns></returns>
    public bool HasEvents(params ReadOnlySpan<Bytes32> topics)
    {
        foreach(var topic in topics)
        {
            if(!HasEvent(topic))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements an event topic.
    /// </summary>
    /// <param name="topic"></param>
    /// <returns></returns>
    public bool HasEvent(Bytes32 topic)
    {
        Span<byte> topicBytes = stackalloc byte[Bytes32.BYTE_LENGTH];
        topic.CopyTo(topicBytes);
        return HasEventTopic(topicBytes);
    }

    /// <summary>
    /// Checks if the given contract code implements the errors from the given errors section.
    /// </summary>
    /// <typeparam name="TErrorsSection"></typeparam>
    /// <returns></returns>
    public bool HasErrors<TErrorsSection>()
        where TErrorsSection : IErrorsSection
        => HasErrors(TErrorsSection.GetSelectors());

    /// <summary>
    /// Checks if the given contract code implements the error from the given generated error type.
    /// </summary>
    /// <typeparam name="TError"></typeparam>
    /// <returns></returns>
    public bool HasError<TError>()
        where TError : ISolidityError<TError>
        => HasError(TError.Selector);

    /// <summary>
    /// Checks if the given contract code implements a set of error signatures.
    /// </summary>
    /// <param name="signatures"></param>
    /// <returns></returns>
    public bool HasErrors(IEnumerable<Bytes4> signatures)
    {
        foreach(var requiredSignature in signatures)
        {
            if(!HasError(requiredSignature))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements all given error signatures.
    /// </summary>
    /// <param name="signatures"></param>
    /// <returns></returns>
    public bool HasErrors(params ReadOnlySpan<Bytes4> signatures)
    {
        foreach(var signature in signatures)
        {
            if(!HasError(signature))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the given contract code implements an error signature.
    /// </summary>
    /// <param name="signature"></param>
    /// <returns></returns>
    public bool HasError(Bytes4 signature)
        => CountPushedSelector(signature, 1) > 0;

    private bool HasFunctionSelector(ReadOnlySpan<byte> selector)
    {
        var byteCode = EvmBytecodeMetadata.GetExecutableByteCode(ByteCode).Span;
        var normalizedSelector = selector.TrimStart((byte) 0);
        normalizedSelector = normalizedSelector.IsEmpty ? selector : normalizedSelector;

        for(int i = 0; i < byteCode.Length; i++)
        {
            if(!EvmOpcodeUtils.TryGetPushLength(byteCode[i], out int pushLength))
            {
                continue;
            }

            int pushValueIndex = i + 1;
            int pushEndIndex = pushValueIndex + pushLength;

            if(pushEndIndex > byteCode.Length)
            {
                break;
            }

            if(pushLength == normalizedSelector.Length
                && byteCode[pushValueIndex..pushEndIndex].SequenceEqual(normalizedSelector)
                && pushEndIndex < byteCode.Length
                && EvmOpcodeUtils.ComparisonOpcodes.Contains(byteCode[pushEndIndex]))
            {
                return true;
            }

            i += pushLength;
        }

        return false;
    }

    private bool HasEventTopic(ReadOnlySpan<byte> topic)
    {
        var byteCode = EvmBytecodeMetadata.GetExecutableByteCode(ByteCode).Span;

        if(byteCode.IndexOf(topic) != -1)
        {
            return true;
        }

        var normalizedTopic = topic.TrimStart((byte) 0);
        normalizedTopic = normalizedTopic.IsEmpty ? topic : normalizedTopic;

        return normalizedTopic.Length != topic.Length
            && byteCode.IndexOf(normalizedTopic) != -1;
    }

    private int CountPushedSelector(Bytes4 signature, int maxCount)
    {
        Span<byte> signatureBytes = stackalloc byte[Bytes4.BYTE_LENGTH];
        signature.CopyTo(signatureBytes);
        var byteCode = EvmBytecodeMetadata.GetExecutableByteCode(ByteCode).Span;
        uint selector = BinaryPrimitives.ReadUInt32BigEndian(signatureBytes);
        selector >>= BitOperations.TrailingZeroCount(selector);
        int selectorBits = Math.Max(1, 32 - BitOperations.LeadingZeroCount(selector));
        ulong mask = (1UL << selectorBits) - 1;
        int count = 0;

        for(int i = 0; i < byteCode.Length && count < maxCount; i++)
        {
            if(byteCode[i] == (byte) EvmOpcode.Push0 && selector == 0)
            {
                count++;
                continue;
            }

            if(!EvmOpcodeUtils.TryGetPushLength(byteCode[i], out int pushLength))
            {
                continue;
            }

            int pushValueIndex = i + 1;
            int pushEndIndex = pushValueIndex + pushLength;

            if(pushEndIndex > byteCode.Length)
            {
                break;
            }

            if(PushDataContainsSelector(byteCode[pushValueIndex..pushEndIndex], selector, selectorBits, mask))
            {
                count++;
            }

            i += pushLength;
        }

        return count;
    }

    private static bool PushDataContainsSelector(ReadOnlySpan<byte> pushData, uint selector, int selectorBits, ulong mask)
    {
        // Search significant bits so byte padding, partial shifts, and optimized factoring all match.
        ulong value = 0;
        int bitCount = 0;
        foreach(byte currentByte in pushData)
        {
            value = (value << 8) | currentByte;
            bitCount += 8;
            for(int shift = 0; shift < 8 && shift <= bitCount - selectorBits; shift++)
            {
                if(((value >> shift) & mask) == selector)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
