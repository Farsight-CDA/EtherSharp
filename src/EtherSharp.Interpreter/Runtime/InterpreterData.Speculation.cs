using EtherSharp.Contract;
using EtherSharp.Interpreter.Forking;
using EtherSharp.Interpreter.Runtime.Memory;
using EtherSharp.Interpreter.Runtime.Stack;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Numerics;
using EtherSharp.Types;
using Microsoft.Extensions.Logging;
using System.Buffers;

namespace EtherSharp.Interpreter.Runtime;

internal sealed partial class InterpreterData
{
    private const int MAX_BRANCH_DEPTH = 16;

    private enum SpeculationExitReason
    {
        Opcode,
        Halt,
        MaxInstructions,
        MaxRequests,
        StackUnderflow,
        StackOverflow,
        UnknownMemoryOffset,
        UnknownMemoryLength,
        MemoryLimit,
        UnknownStorageKey,
        WriteProtection,
        UnknownJumpTarget,
        InvalidJumpTarget
    }

    [LoggerMessage(LogLevel.Trace, "Speculation exited: {Reason}, opcode {Opcode}")]
    private static partial void LogSpeculationExit(ILogger logger, SpeculationExitReason reason, EvmOpcode? opcode);

    private int FinishSpeculation(int count, SpeculationExitReason reason, EvmOpcode? opcode = null)
    {
        if(runtime.Fork.SpeculationLogger is { } logger)
        {
            LogSpeculationExit(logger, reason, opcode);
        }

        return count;
    }

    private ValueTask EnsureCachedAsync(
        ReadOnlySpan<HostRequest?> required,
        SpeculationContext speculation,
        ReadOnlySpan<HostRequest?> optional = default
    )
    {
        var options = runtime.Fork.SpeculativePrefetch;
        if(speculation.Frame is not { } frame || !options.IsEnabled)
        {
            return runtime.Fork.EnsureCachedAsync(runtime, required);
        }

        int capacity = (int) Math.Min((long) options.MaxInstructions + optional.Length, options.MaxRequests);
        var buffer = ArrayPool<HostRequest>.Shared.Rent(capacity);
        try
        {
            var requests = buffer.AsSpan(0, capacity);
            int count = 0;
            foreach(var request in optional)
            {
                if(count == capacity)
                {
                    break;
                }

                if(request is not null)
                {
                    requests[count++] = request;
                }
            }

            count = Speculate(frame, speculation.ProgramCounter, speculation.StackDepth, required, requests, count);
            return runtime.Fork.EnsureCachedAsync(runtime, required, requests[..count]);
        }
        finally
        {
            // The fork consumes the span synchronously, before waiting for a response.
            ArrayPool<HostRequest>.Shared.Return(buffer, clearArray: true);
        }
    }

    private int Speculate(
        BytecodeFrame frame,
        int programCounter,
        int stackDepth,
        ReadOnlySpan<HostRequest?> required,
        Span<HostRequest> requests,
        int count
    )
    {
        if(count == requests.Length)
        {
            return FinishSpeculation(count, SpeculationExitReason.MaxRequests);
        }

        var stack = frame.Stack.CreateOverlay(stackDepth);
        var memory = frame.Memory.CreateOverlay();
        var storageWrites = new SpeculativeStorage();
        // Only the root gets an extra step to replay the interrupted opcode.
        long remaining = (long) runtime.Fork.SpeculativePrefetch.MaxInstructions + 1;
        try
        {
            return Explore(
                frame, programCounter, required, requests, count,
                ref stack, ref memory, ref storageWrites, ref remaining, 0
            );
        }
        finally
        {
            storageWrites.Dispose();
            memory.Dispose();
            stack.Dispose();
        }
    }

    private bool TryReadAhead<T>(
        in StateRequest<T> read,
        ReadOnlySpan<HostRequest?> required,
        Span<HostRequest> requests,
        ref int count,
        out T value
    )
    {
        if(TryGetCurrent(in read, out value))
        {
            return true;
        }

        var request = read.CreateHostRequest();
        if(!required.Contains(request) && !requests[..count].Contains(request))
        {
            requests[count++] = request;
        }

        return false;
    }

    private int Explore(
        BytecodeFrame frame,
        int programCounter,
        ReadOnlySpan<HostRequest?> required,
        Span<HostRequest> requests,
        int count,
        ref SpeculativeStack stack,
        ref SpeculativeMemory memory,
        ref SpeculativeStorage storageWrites,
        ref long remaining,
        int depth
    )
    {
        while(remaining > 0 && count < requests.Length)
        {
            remaining--;
            var opcode = (EvmOpcode) frame.CodeData[programCounter];
            switch(opcode)
            {
                case EvmOpcode.Stop:
                    return FinishSpeculation(count, SpeculationExitReason.Halt, opcode);
                case >= EvmOpcode.Push0 and <= EvmOpcode.Push32:
                {
                    int length = opcode - EvmOpcode.Push0;
                    if(!stack.TryPush(frame.ReadPushData(programCounter, length)))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackOverflow, opcode);
                    }

                    programCounter += length;
                    break;
                }
                case EvmOpcode.Pop:
                    if(!stack.TryDrop(1))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    break;
                case >= EvmOpcode.Dup1 and <= EvmOpcode.Dup16:
                    if(!stack.TryDup(opcode - EvmOpcode.Dup1 + 1))
                    {
                        var reason = stack.IsFull
                            ? SpeculationExitReason.StackOverflow
                            : SpeculationExitReason.StackUnderflow;
                        return FinishSpeculation(count, reason, opcode);
                    }

                    break;
                case >= EvmOpcode.Swap1 and <= EvmOpcode.Swap16:
                    if(!stack.TrySwap(opcode - EvmOpcode.Swap1 + 1))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    break;
                case >= EvmOpcode.Add and <= EvmOpcode.SMod:
                case EvmOpcode.Exp or EvmOpcode.SignExtend:
                case >= EvmOpcode.Lt and <= EvmOpcode.Eq:
                case >= EvmOpcode.And and <= EvmOpcode.Xor:
                case >= EvmOpcode.Byte and <= EvmOpcode.Sar:
                {
                    if(!stack.TryPop(out UInt256? first, out UInt256? second))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = first is { } a && second is { } b
                        ? stack.TryPush(EvmWordOperations.Binary(opcode, in a, in b))
                        : stack.TryPushUnknown();
                    break;
                }
                case EvmOpcode.AddMod or EvmOpcode.MulMod:
                {
                    if(!stack.TryPop(out UInt256? first, out UInt256? second, out UInt256? modulus))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = first is { } a && second is { } b && modulus is { } m
                        ? stack.TryPush(EvmWordOperations.Modular(opcode, in a, in b, in m))
                        : stack.TryPushUnknown();
                    break;
                }
                case EvmOpcode.IsZero or EvmOpcode.Not or EvmOpcode.Clz:
                    if(!stack.TryPop(out UInt256? word))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = word is { } knownWord
                        ? stack.TryPush(EvmWordOperations.Unary(opcode, in knownWord))
                        : stack.TryPushUnknown();
                    break;
                case EvmOpcode.Keccak256:
                {
                    if(!stack.TryPop(out UInt256? memoryOffset, out UInt256? length))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = stack.TryPush(memory.Hash(in memoryOffset, in length));
                    break;
                }
                case EvmOpcode.Address or EvmOpcode.Origin or EvmOpcode.Caller or EvmOpcode.Coinbase:
                    if(!stack.TryPush(runtime.ReadEnvironmentAddress(opcode, frame)))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackOverflow, opcode);
                    }

                    break;
                case EvmOpcode.CallValue:
                case EvmOpcode.CallDataSize or EvmOpcode.CodeSize or EvmOpcode.GasPrice or EvmOpcode.ReturnDataSize:
                case >= EvmOpcode.Timestamp and <= EvmOpcode.ChainId:
                case EvmOpcode.BaseFee or EvmOpcode.BlobBaseFee or EvmOpcode.Pc:
                {
                    bool pushed = runtime.TryReadEnvironmentWord(opcode, frame, programCounter, out var value)
                        ? stack.TryPush(in value)
                        : stack.TryPushUnknown();
                    if(!pushed)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackOverflow, opcode);
                    }

                    break;
                }
                case EvmOpcode.CallDataLoad:
                    if(!stack.TryPop(out UInt256? offset))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = offset is { } knownOffset
                        ? stack.TryPush(frame.CallData.ReadAtOffset(in knownOffset))
                        : stack.TryPushUnknown();
                    break;
                case EvmOpcode.Balance or EvmOpcode.ExtCodeSize:
                {
                    if(!stack.TryPop(out Address? target))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    UInt256? value = (opcode, target) switch
                    {
                        (EvmOpcode.Balance, { } address) when TryReadAhead(StateRequest.Balance(address), required, requests, ref count, out var balance)
                            => balance,
                        (EvmOpcode.ExtCodeSize, { } address) when TryReadAhead(StateRequest.Code(address), required, requests, ref count, out var code)
                            => (UInt256) code.Length,
                        _ => null
                    };
                    _ = stack.TryPush(in value);
                    break;
                }
                case EvmOpcode.ExtCodeHash:
                    if(!stack.TryDrop(1))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = stack.TryPushUnknown();
                    break;
                case EvmOpcode.Gas or EvmOpcode.SelfBalance:
                    if(!stack.TryPushUnknown())
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackOverflow, opcode);
                    }

                    break;
                case EvmOpcode.ExtCodeCopy:
                {
                    if(!stack.TryDrop(1) || !stack.TryPop(out UInt256? destination, out UInt256? _, out UInt256? length))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(length?.IsZero == true)
                    {
                        break;
                    }

                    if(destination is not { } start)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownMemoryOffset, opcode);
                    }

                    if(length is not { } size)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownMemoryLength, opcode);
                    }

                    if(!memory.TryStoreUnknown(in start, in size))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.MemoryLimit, opcode);
                    }

                    break;
                }
                case EvmOpcode.MLoad:
                {
                    if(!stack.TryPop(out UInt256? memoryOffset))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    _ = stack.TryPush(memory.Load(in memoryOffset));
                    break;
                }
                case EvmOpcode.MStore or EvmOpcode.MStore8:
                {
                    if(!stack.TryPop(out UInt256? memoryOffset, out Bytes32? value))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(memoryOffset is not { } start)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownMemoryOffset, opcode);
                    }

                    if(!memory.TryStore(in start, in value, opcode == EvmOpcode.MStore8))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.MemoryLimit, opcode);
                    }

                    break;
                }
                case EvmOpcode.MSize:
                    if(!stack.TryPush(memory.Size))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackOverflow, opcode);
                    }

                    break;
                case EvmOpcode.SLoad:
                {
                    if(!stack.TryPop(out Bytes32? slot))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    Bytes32? value = null;
                    if(slot is { } known
                        && !storageWrites.TryLoad(in known, out value)
                        && TryReadAhead(StateRequest.Storage(frame.Call.Address, known), required, requests, ref count, out var stored))
                    {
                        value = stored;
                    }

                    _ = stack.TryPush(in value);
                    break;
                }
                case EvmOpcode.SStore:
                {
                    if(frame.Call.IsStatic)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.WriteProtection, opcode);
                    }

                    if(!stack.TryPop(out Bytes32? key, out Bytes32? value))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(key is not { } known)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownStorageKey, opcode);
                    }

                    storageWrites.Store(in known, in value);
                    break;
                }
                case EvmOpcode.Jump:
                {
                    if(!stack.TryPop(out UInt256? target))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(target is not { } destination)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownJumpTarget, opcode);
                    }

                    if(!frame.Code.IsValidJumpDestination(in destination))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.InvalidJumpTarget, opcode);
                    }

                    programCounter = (int) destination;
                    continue;
                }
                case EvmOpcode.JumpI:
                {
                    if(!stack.TryPop(out UInt256? target, out UInt256? condition))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(condition?.IsZero == true)
                    {
                        break;
                    }

                    if(target is not { } destination)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.UnknownJumpTarget, opcode);
                    }

                    if(!frame.Code.IsValidJumpDestination(in destination))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.InvalidJumpTarget, opcode);
                    }

                    if(condition is not null || depth >= MAX_BRANCH_DEPTH || remaining < 2)
                    {
                        programCounter = (int) destination;
                        continue;
                    }

                    using var stackCheckpoint = stack.CreateCheckpoint();
                    var memoryCheckpoint = memory.CreateCheckpoint();
                    var storageCheckpoint = storageWrites.CreateCheckpoint();

                    // Explore taken first. Only the overlays roll back for fall-through.
                    count = Explore(
                        frame, (int) destination, required, requests, count,
                        ref stack, ref memory, ref storageWrites, ref remaining, depth + 1
                    );

                    if(remaining == 0 || count == requests.Length)
                    {
                        return count;
                    }

                    stack.Restore(in stackCheckpoint);
                    memory.Restore(memoryCheckpoint);
                    storageWrites.Restore(storageCheckpoint);
                    break;
                }
                case EvmOpcode.JumpDest:
                    break;
                case >= EvmOpcode.Log0 and <= EvmOpcode.Log4:
                {
                    if(frame.Call.IsStatic)
                    {
                        return FinishSpeculation(count, SpeculationExitReason.WriteProtection, opcode);
                    }

                    int topicCount = (byte) opcode - (byte) EvmOpcode.Log0;
                    if(!stack.TryPop(out UInt256? memoryOffset, out UInt256? length) || !stack.TryDrop(topicCount))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.StackUnderflow, opcode);
                    }

                    if(!memory.TryExpand(in memoryOffset, in length))
                    {
                        return FinishSpeculation(count, SpeculationExitReason.MemoryLimit, opcode);
                    }

                    break;
                }
                default:
                    return FinishSpeculation(count, SpeculationExitReason.Opcode, opcode);
            }

            programCounter++;
        }

        return FinishSpeculation(
            count,
            count == runtime.Fork.SpeculativePrefetch.MaxRequests
                ? SpeculationExitReason.MaxRequests
                : SpeculationExitReason.MaxInstructions
        );
    }
}
