using EtherSharp.Contract;
using EtherSharp.Crypto;
using EtherSharp.Interpreter.Runtime.Memory;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.Interpreter.Runtime;

internal sealed partial class InterpreterRuntime
{
    private async ValueTask<ExecutionResult> ExecuteOpcodesAsync(BytecodeFrame callFrame)
    {
        int programCounter = 0;

        while(true)
        {
            var opcode = (EvmOpcode) callFrame.CodeData[programCounter];

            if(_executionState!.Hooks is not null)
            {
                await _executionState.Hooks.OnInstructionAsync(callFrame, programCounter, opcode, Data);
            }

            if(!callFrame.Call.Gas.TryCharge(_executionSpec.FixedOpcodeGasCosts[(byte) opcode]))
            {
                return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
            }

            switch(opcode)
            {
                case EvmOpcode.Stop:
                    return ExecutionResult.Success();
                case >= EvmOpcode.Add and <= EvmOpcode.SMod:
                case EvmOpcode.Exp or EvmOpcode.SignExtend:
                case >= EvmOpcode.Lt and <= EvmOpcode.Eq:
                case >= EvmOpcode.And and <= EvmOpcode.Xor:
                case >= EvmOpcode.Byte and <= EvmOpcode.Sar:
                {
                    if(!callFrame.Stack.TryApplyBinary(opcode))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    break;
                }
                case EvmOpcode.AddMod or EvmOpcode.MulMod:
                {
                    if(!callFrame.Stack.TryApplyModular(opcode))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    break;
                }
                case EvmOpcode.IsZero or EvmOpcode.Not or EvmOpcode.Clz:
                {
                    if(!callFrame.Stack.TryApplyUnary(opcode))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    break;
                }
                case EvmOpcode.Keccak256:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 offset, out UInt256 length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(offset, length, out var data))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callFrame.Stack.Push(Keccak256.HashData(data.Span));
                    break;
                }
                case EvmOpcode.Address:
                    if(!callFrame.Stack.TryPush(callFrame.Call.Address))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Balance:
                {
                    var speculation = callFrame.CaptureSpeculationContext(programCounter);
                    if(!callFrame.Stack.TryPop(out Address address))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var balance = await Data.GetOrFetchAsync(StateRequest.Balance(address), speculation);
                    callFrame.Stack.Push(in balance);
                    break;
                }
                case EvmOpcode.Origin:
                    if(!callFrame.Stack.TryPush(callFrame.Call.Origin))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Caller:
                    if(!callFrame.Stack.TryPush(callFrame.Call.Caller))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.CallValue:
                    if(!callFrame.Stack.TryPush(callFrame.Call.Value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.CallDataLoad:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 offset))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.Stack.Push(callFrame.CallData.ReadAtOffset(in offset));
                    break;
                }
                case EvmOpcode.CallDataSize:
                    if(!callFrame.Stack.TryPush((UInt256) callFrame.CallData.Length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.CallDataCopy:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 destinationOffset,
                        out UInt256 sourceOffset,
                        out UInt256 length
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(destinationOffset, length, out var destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callFrame.CallData.CopyTo(sourceOffset, destination);
                    break;
                }
                case EvmOpcode.CodeSize:
                    if(!callFrame.Stack.TryPush((UInt256) callFrame.Code.Length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.CodeCopy:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 destinationOffset,
                        out UInt256 sourceOffset,
                        out UInt256 length
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(destinationOffset, length, out var destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callFrame.CodeData.CopyTo(sourceOffset, destination);
                    break;
                }
                case EvmOpcode.GasPrice:
                    if(!callFrame.Stack.TryPush(_executionState!.Transaction.EffectiveGasPrice))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.ExtCodeSize:
                {
                    var speculation = callFrame.CaptureSpeculationContext(programCounter);
                    if(!callFrame.Stack.TryPop(out Address address))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var byteCode = await Data.GetOrFetchAsync(StateRequest.Code(address), speculation);
                    callFrame.Stack.Push((UInt256) byteCode.Length);
                    break;
                }
                case EvmOpcode.ExtCodeCopy:
                {
                    var speculation = callFrame.CaptureSpeculationContext(programCounter);
                    if(!callFrame.Stack.TryPop(
                        out Address address,
                        out UInt256 destinationOffset,
                        out UInt256 sourceOffset,
                        out UInt256 length
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var byteCode = await Data.GetOrFetchAsync(StateRequest.Code(address), speculation);
                    var externalCode = new ZeroPaddedData(byteCode.ByteCode);
                    if(!callFrame.Memory.TryAccess(destinationOffset, length, out var destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    externalCode.CopyTo(sourceOffset, destination);
                    break;
                }
                case EvmOpcode.ReturnDataSize:
                    if(!callFrame.Stack.TryPush((UInt256) callFrame.ReturnData.Length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.ReturnDataCopy:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 destinationOffset,
                        out UInt256 sourceOffset,
                        out UInt256 length
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(destinationOffset, length, out var destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    if(!callFrame.ReturnData.TryCopyTo(sourceOffset, destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.ReturnDataOutOfBounds);
                    }

                    break;
                }
                case EvmOpcode.ExtCodeHash:
                {
                    var speculation = callFrame.CaptureSpeculationContext(programCounter);
                    if(!callFrame.Stack.TryPop(out Address address))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.Stack.Push(await Data.GetExtCodeHashAsync(address, speculation));
                    break;
                }
                case EvmOpcode.BlockHash:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 blockNumber))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(blockNumber >= (UInt256) _context.BlockNumber)
                    {
                        callFrame.Stack.Push(Bytes32.Zero);
                        break;
                    }

                    var distance = (UInt256) _context.BlockNumber - blockNumber;
                    var recentBlockHashes = _context.RecentBlockHashes.Span;
                    callFrame.Stack.Push(
                        distance <= EvmConstants.MAX_RECENT_BLOCK_HASHES && distance <= (UInt256) recentBlockHashes.Length
                            ? recentBlockHashes[(int) distance - 1]
                            : Bytes32.Zero
                    );
                    break;
                }
                case EvmOpcode.Coinbase:
                    if(!callFrame.Stack.TryPush(_context.Coinbase))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Timestamp:
                    if(!callFrame.Stack.TryPush((UInt256) _context.BlockTimestamp.ToUnixTimeSeconds()))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Number:
                    if(!callFrame.Stack.TryPush((UInt256) _context.BlockNumber))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.PrevRandao:
                    if(!callFrame.Stack.TryPush(_context.PrevRandao))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.GasLimit:
                    if(!callFrame.Stack.TryPush(_context.GasLimit))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.ChainId:
                    if(!callFrame.Stack.TryPush((UInt256) _context.ChainId))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.SelfBalance:
                {
                    var balance = await Data.GetOrFetchAsync(
                        StateRequest.Balance(callFrame.Call.Address),
                        callFrame.CaptureSpeculationContext(programCounter)
                    );

                    if(!callFrame.Stack.TryPush(in balance))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                }
                case EvmOpcode.BaseFee:
                    if(!_context.BaseFee.HasValue)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidOpcode);
                    }

                    if(!callFrame.Stack.TryPush(_context.BaseFee.Value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.BlobHash:
                    if(!_context.BlobBaseFee.HasValue)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidOpcode);
                    }

                    if(!callFrame.Stack.TryPop(out UInt256 blobIndex))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.Stack.Push(
                        blobIndex < (UInt256) _executionState!.Transaction.BlobHashes.Length
                            ? _executionState.Transaction.BlobHashes.Span[(int) blobIndex]
                            : Bytes32.Zero
                    );
                    break;
                case EvmOpcode.BlobBaseFee:
                    if(!_context.BlobBaseFee.HasValue)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidOpcode);
                    }

                    if(!callFrame.Stack.TryPush(_context.BlobBaseFee.Value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Pop:
                    if(!callFrame.Stack.TryPop(out Bytes32 _))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    break;
                case EvmOpcode.MLoad:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 offset))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(offset, Bytes32.BYTE_LENGTH, out var data))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callFrame.Stack.Push(Bytes32.FromBytes(data.Span));
                    break;
                }
                case EvmOpcode.MStore:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 offset, out Bytes32 value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(offset, Bytes32.BYTE_LENGTH, out var data))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    value.CopyTo(data.Span);
                    break;
                }
                case EvmOpcode.MStore8:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 offset, out Bytes32 value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(offset, 1, out var data))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    data.Span[0] = value[^1];
                    break;
                }
                case EvmOpcode.SLoad:
                {
                    var speculation = callFrame.CaptureSpeculationContext(programCounter);
                    if(!callFrame.Stack.TryPop(out Bytes32 key))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var value = await Data.GetOrFetchAsync(StateRequest.Storage(callFrame.Call.Address, key), speculation);
                    callFrame.Stack.Push(in value);
                    break;
                }
                case EvmOpcode.SStore:
                {
                    if(callFrame.Call.IsStatic)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    if(!callFrame.Stack.TryPop(out Bytes32 key, out Bytes32 value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.AccountStorage.SStore(in key, in value);
                    break;
                }
                case EvmOpcode.Jump:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Code.IsValidJumpDestination(in destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidJumpDestination);
                    }

                    programCounter = (int) destination;
                    continue;
                }
                case EvmOpcode.JumpI:
                {
                    if(!callFrame.Stack.TryPop(out UInt256 destination, out UInt256 condition))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(condition.IsZero)
                    {
                        break;
                    }

                    if(!callFrame.Code.IsValidJumpDestination(in destination))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidJumpDestination);
                    }

                    programCounter = (int) destination;
                    continue;
                }
                case EvmOpcode.Pc:
                    if(!callFrame.Stack.TryPush((UInt256) programCounter))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.MSize:
                    if(!callFrame.Stack.TryPush((UInt256) callFrame.Memory.Size))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.Gas:
                    if(!callFrame.Stack.TryPush((UInt256) callFrame.Call.Gas.Remaining))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    break;
                case EvmOpcode.JumpDest:
                    break;
                case EvmOpcode.TLoad:
                {
                    if(!callFrame.Stack.TryPop(out Bytes32 key))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.Stack.Push(callFrame.AccountStorage.TLoad(in key));
                    break;
                }
                case EvmOpcode.TStore:
                {
                    if(callFrame.Call.IsStatic)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    if(!callFrame.Stack.TryPop(out Bytes32 key, out Bytes32 value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    callFrame.AccountStorage.TStore(in key, in value);
                    break;
                }
                case EvmOpcode.MCopy:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 destinationOffset,
                        out UInt256 sourceOffset,
                        out UInt256 length
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryCopy(destinationOffset, sourceOffset, length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    break;
                }
                case >= EvmOpcode.Push0 and <= EvmOpcode.Push32:
                {
                    int pushLength = (byte) opcode - (byte) EvmOpcode.Push0;
                    var value = callFrame.ReadPushData(programCounter, pushLength);
                    if(!callFrame.Stack.TryPush(in value))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackOverflow);
                    }

                    programCounter += pushLength;
                    break;
                }
                case >= EvmOpcode.Dup1 and <= EvmOpcode.Dup16:
                {
                    int depth = (byte) opcode - ((byte) EvmOpcode.Dup1 - 1);
                    if(!callFrame.Stack.TryDup(depth))
                    {
                        return ExecutionResult.ExceptionalHalt(callFrame.Stack.IsFull
                            ? ExceptionalHaltReason.StackOverflow
                            : ExceptionalHaltReason.StackUnderflow
                        );
                    }

                    break;
                }
                case >= EvmOpcode.Swap1 and <= EvmOpcode.Swap16:
                {
                    int depth = (byte) opcode - ((byte) EvmOpcode.Swap1 - 1);
                    if(!callFrame.Stack.TrySwap(depth))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    break;
                }
                case >= EvmOpcode.Log0 and <= EvmOpcode.Log4:
                {
                    if(callFrame.Call.IsStatic)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    int topicCount = (byte) opcode - (byte) EvmOpcode.Log0;
                    if(!callFrame.Stack.TryPop(out UInt256 offset, out UInt256 length))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var topics = new Bytes32[topicCount];
                    for(int i = 0; i < topics.Length; i++)
                    {
                        if(!callFrame.Stack.TryPop(out topics[i]))
                        {
                            return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                        }
                    }

                    if(!callFrame.Memory.TryAccess(offset, length, out var memory))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    byte[] data = memory.Span.ToArray();
                    _storage.AddLog(callFrame.Call.Address, topics, data);
                    if(_executionState!.Hooks is not null)
                    {
                        await _executionState.Hooks.OnLogAsync(callFrame, topics, data, Data);
                    }

                    break;
                }
                case EvmOpcode.Create or EvmOpcode.Create2:
                {
                    if(callFrame.Call.IsStatic)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    Bytes32 salt = default;
                    bool hasOperands = opcode == EvmOpcode.Create
                        ? callFrame.Stack.TryPop(out UInt256 endowment, out UInt256 offset, out UInt256 length)
                        : callFrame.Stack.TryPop(out endowment, out offset, out length, out salt);
                    if(!hasOperands)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(length > (UInt256) _executionSpec.MaxInitCodeLength)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InitCodeTooLarge);
                    }

                    var (creatorBalance, creatorNonce) = await Data.GetOrFetchAsync(
                        endowment.IsZero
                            ? StateRequest.Default<UInt256>()
                            : StateRequest.Balance(callFrame.Call.Address),
                        StateRequest.Nonce(callFrame.Call.Address),
                        default
                    );

                    if(!callFrame.Memory.TryAccess(offset, length, out var initCode))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    var createdAddress = opcode == EvmOpcode.Create
                        ? Address.DeriveCreate(callFrame.Call.Address, creatorNonce)
                        : Address.DeriveCreate2(callFrame.Call.Address, salt, Keccak256.HashData(initCode.Span));
                    var child = CallFrame.CreateContractCreation(
                        checked(_executionState!.NextFrameId++),
                        opcode,
                        callFrame.Call,
                        createdAddress,
                        endowment,
                        initCode.ReadOnlyMemory
                    );
                    var creationResult = await ExecuteContractCreationAsync(
                        child,
                        creatorBalance,
                        creatorNonce
                    );
                    callFrame.Call.Gas.Return(child.Gas.Remaining);
                    callFrame.ReturnData = new(creationResult.IsRevert(out var revertData)
                        ? revertData
                        : ReadOnlyMemory<byte>.Empty
                    );
                    callFrame.Stack.Push(creationResult.IsSuccess
                        ? createdAddress
                        : Address.Zero
                    );

                    break;
                }
                case EvmOpcode.Call:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 requestedGas,
                        out Address address,
                        out UInt256 value,
                        out UInt256 inputOffset,
                        out UInt256 inputLength,
                        out UInt256 outputOffset,
                        out UInt256 outputLength
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(callFrame.Call.IsStatic && !value.IsZero)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out _)
                        || !callFrame.Memory.TryAccess(inputOffset, inputLength, out var input))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    var child = CallFrame.CreateMessageCall(
                        checked(_executionState!.NextFrameId++),
                        EvmOpcode.Call,
                        callFrame.Call,
                        requestedGas,
                        address,
                        input.ReadOnlyMemory,
                        value
                    );
                    var callResult = await ExecuteMessageCallAsync(child);
                    callFrame.Call.Gas.Return(child.Gas.Remaining);
                    callFrame.ReturnData = new(callResult.Data);
                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out var output))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callResult.Data.Span[..Math.Min(callResult.Data.Length, output.Length)].CopyTo(output.Span);
                    callFrame.Stack.Push(callResult.IsSuccess ? UInt256.One : UInt256.Zero);
                    break;
                }
                case EvmOpcode.CallCode:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 requestedGas,
                        out Address codeAddress,
                        out UInt256 value,
                        out UInt256 inputOffset,
                        out UInt256 inputLength,
                        out UInt256 outputOffset,
                        out UInt256 outputLength
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out _)
                        || !callFrame.Memory.TryAccess(inputOffset, inputLength, out var input))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    var child = CallFrame.CreateMessageCall(
                        checked(_executionState!.NextFrameId++),
                        EvmOpcode.CallCode,
                        callFrame.Call,
                        requestedGas,
                        codeAddress,
                        input.ReadOnlyMemory,
                        value
                    );
                    var callResult = await ExecuteMessageCallAsync(child);
                    callFrame.Call.Gas.Return(child.Gas.Remaining);
                    callFrame.ReturnData = new(callResult.Data);
                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out var output))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callResult.Data.Span[..Math.Min(callResult.Data.Length, output.Length)].CopyTo(output.Span);
                    callFrame.Stack.Push(callResult.IsSuccess ? UInt256.One : UInt256.Zero);
                    break;
                }
                case EvmOpcode.Return:
                {
                    return !callFrame.Stack.TryPop(out UInt256 offset, out UInt256 length)
                        ? ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow)
                        : callFrame.Memory.TryAccess(offset, length, out var data)
                            // Frame memory is pooled, so the result must not alias it.
                            ? ExecutionResult.Success(data.Span.ToArray())
                            : ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                }
                case EvmOpcode.DelegateCall:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 requestedGas,
                        out Address codeAddress,
                        out UInt256 inputOffset,
                        out UInt256 inputLength,
                        out UInt256 outputOffset,
                        out UInt256 outputLength
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out _)
                        || !callFrame.Memory.TryAccess(inputOffset, inputLength, out var input))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    var child = CallFrame.CreateMessageCall(
                        checked(_executionState!.NextFrameId++),
                        EvmOpcode.DelegateCall,
                        callFrame.Call,
                        requestedGas,
                        codeAddress,
                        input.ReadOnlyMemory
                    );
                    var callResult = await ExecuteMessageCallAsync(child);
                    callFrame.Call.Gas.Return(child.Gas.Remaining);
                    callFrame.ReturnData = new(callResult.Data);
                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out var output))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callResult.Data.Span[..Math.Min(callResult.Data.Length, output.Length)].CopyTo(output.Span);
                    callFrame.Stack.Push(callResult.IsSuccess ? UInt256.One : UInt256.Zero);
                    break;
                }
                case EvmOpcode.StaticCall:
                {
                    if(!callFrame.Stack.TryPop(
                        out UInt256 requestedGas,
                        out Address address,
                        out UInt256 inputOffset,
                        out UInt256 inputLength,
                        out UInt256 outputOffset,
                        out UInt256 outputLength
                    ))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out _)
                        || !callFrame.Memory.TryAccess(inputOffset, inputLength, out var input))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    var child = CallFrame.CreateMessageCall(
                        checked(_executionState!.NextFrameId++),
                        EvmOpcode.StaticCall,
                        callFrame.Call,
                        requestedGas,
                        address,
                        input.ReadOnlyMemory
                    );
                    var callResult = await ExecuteMessageCallAsync(child);
                    callFrame.Call.Gas.Return(child.Gas.Remaining);
                    callFrame.ReturnData = new(callResult.Data);
                    if(!callFrame.Memory.TryAccess(outputOffset, outputLength, out var output))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                    }

                    callResult.Data.Span[..Math.Min(callResult.Data.Length, output.Length)].CopyTo(output.Span);
                    callFrame.Stack.Push(callResult.IsSuccess ? UInt256.One : UInt256.Zero);
                    break;
                }
                case EvmOpcode.Revert:
                {
                    return !callFrame.Stack.TryPop(out UInt256 offset, out UInt256 length)
                        ? ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow)
                        : callFrame.Memory.TryAccess(offset, length, out var data)
                            // Frame memory is pooled, so the result must not alias it.
                            ? ExecutionResult.Revert(data.Span.ToArray())
                            : ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.OutOfGas);
                }
                case EvmOpcode.Invalid:
                    return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidOpcode);
                case EvmOpcode.SelfDestruct:
                {
                    if(callFrame.Call.IsStatic)
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.WriteProtection);
                    }

                    if(!callFrame.Stack.TryPop(out Address beneficiary))
                    {
                        return ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.StackUnderflow);
                    }

                    var (balance, beneficiaryBalance) = await Data.GetOrFetchAsync(
                        StateRequest.Balance(callFrame.Call.Address),
                        StateRequest.Balance(beneficiary),
                        default
                    );

                    bool isSelfBeneficiary = beneficiary == callFrame.Call.Address;
                    bool shouldDelete = callFrame.AccountStorage.IsCreatedInTransaction;

                    if(!balance.IsZero)
                    {
                        if(!isSelfBeneficiary)
                        {
                            var beneficiaryStorage = _storage.GetAccountStorage(beneficiary);
                            beneficiaryStorage.SetBalance(beneficiaryBalance + balance);
                        }

                        if(!isSelfBeneficiary || shouldDelete)
                        {
                            callFrame.AccountStorage.SetBalance(UInt256.Zero);
                        }
                    }

                    if(shouldDelete)
                    {
                        callFrame.AccountStorage.ScheduleDeletion();
                    }

                    if(_executionState!.Hooks is not null)
                    {
                        await _executionState.Hooks.OnSelfDestructAsync(callFrame, beneficiary, balance, Data);
                    }

                    return ExecutionResult.Success();
                }
                default:
                    return Enum.IsDefined(opcode)
                        ? throw new NotImplementedException($"Opcode {opcode} at program counter {programCounter} is not implemented.")
                        : ExecutionResult.ExceptionalHalt(ExceptionalHaltReason.InvalidOpcode);
            }

            programCounter++;
        }
    }
}
