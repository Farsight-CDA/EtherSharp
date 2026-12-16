using EtherSharp.Contract;
using EtherSharp.Interpreter.Forking;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers;

namespace EtherSharp.Interpreter.Runtime;

internal sealed partial class InterpreterData
{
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

            if(count < capacity)
            {
                count += Speculate(frame, speculation.ProgramCounter, speculation.StackDepth, required, requests[count..]);
            }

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
        Span<HostRequest> requests
    )
    {
        using var stack = frame.Stack.CreateOverlay(stackDepth);
        int count = 0;
        var options = runtime.Fork.SpeculativePrefetch;
        // Step zero replays the interrupted opcode before spending the lookahead budget.
        for(long step = 0; step <= options.MaxInstructions && count < requests.Length; step++)
        {
            var opcode = (EvmOpcode) frame.CodeData[programCounter];
            switch(opcode)
            {
                case >= EvmOpcode.Push0 and <= EvmOpcode.Push32:
                {
                    int length = opcode - EvmOpcode.Push0;
                    if(!stack.TryPush(frame.ReadPushData(programCounter, length)))
                    {
                        return count;
                    }

                    programCounter += length;
                    break;
                }
                case EvmOpcode.Pop:
                    if(!stack.TryDrop(1))
                    {
                        return count;
                    }

                    break;
                case >= EvmOpcode.Dup1 and <= EvmOpcode.Dup16:
                    if(!stack.TryDup(opcode - EvmOpcode.Dup1 + 1))
                    {
                        return count;
                    }

                    break;
                case >= EvmOpcode.Swap1 and <= EvmOpcode.Swap16:
                    if(!stack.TrySwap(opcode - EvmOpcode.Swap1 + 1))
                    {
                        return count;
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
                        return count;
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
                        return count;
                    }

                    _ = first is { } a && second is { } b && modulus is { } m
                        ? stack.TryPush(EvmWordOperations.Modular(opcode, in a, in b, in m))
                        : stack.TryPushUnknown();
                    break;
                }
                case EvmOpcode.IsZero or EvmOpcode.Not or EvmOpcode.Clz:
                    if(!stack.TryPop(out UInt256? word))
                    {
                        return count;
                    }

                    _ = word is { } knownWord
                        ? stack.TryPush(EvmWordOperations.Unary(opcode, in knownWord))
                        : stack.TryPushUnknown();
                    break;
                case EvmOpcode.Balance or EvmOpcode.ExtCodeSize or EvmOpcode.ExtCodeHash:
                    if(!stack.TryDrop(1))
                    {
                        return count;
                    }

                    _ = stack.TryPushUnknown();
                    break;
                case EvmOpcode.SelfBalance:
                    if(!stack.TryPushUnknown())
                    {
                        return count;
                    }

                    break;
                case EvmOpcode.ExtCodeCopy:
                    // Stack-only lookahead never observes the memory written by EXTCODECOPY.
                    if(!stack.TryDrop(4))
                    {
                        return count;
                    }

                    break;
                case EvmOpcode.SLoad:
                {
                    if(!stack.TryPop(out Bytes32? slot))
                    {
                        return count;
                    }

                    Bytes32? value = null;
                    if(slot is { } known)
                    {
                        var read = StateRequest.Storage(frame.Call.Address, known);
                        if(TryGetCurrent(read, out var stored))
                        {
                            value = stored;
                        }
                        else
                        {
                            var request = read.CreateHostRequest();
                            if(!required.Contains(request) && !requests[..count].Contains(request))
                            {
                                requests[count++] = request;
                            }
                        }
                    }

                    _ = stack.TryPush(in value);
                    break;
                }
                case EvmOpcode.Jump or EvmOpcode.JumpI:
                {
                    UInt256? condition = null;
                    bool hasOperands = opcode == EvmOpcode.Jump
                        ? stack.TryPop(out UInt256? target)
                        : stack.TryPop(out target, out condition);
                    if(!hasOperands)
                    {
                        return count;
                    }

                    // Predict the jump as taken unless the condition is known to be zero.
                    if(condition?.IsZero == true)
                    {
                        break;
                    }

                    if(target is not { } destination || !frame.Code.IsValidJumpDestination(in destination))
                    {
                        return count;
                    }

                    programCounter = (int) destination;
                    continue;
                }
                case EvmOpcode.JumpDest:
                    break;
                default:
                    return count;
            }

            programCounter++;
        }

        return count;
    }
}
