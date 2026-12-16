using EtherSharp.Contract;
using EtherSharp.Interpreter.Runtime.ExecutionSpecs;
using EtherSharp.Interpreter.Runtime.Memory;
using EtherSharp.Interpreter.Runtime.Stack;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Interpreter.Runtime.Tracing;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Interpreter.Runtime;

internal sealed class BytecodeFrame(
    CallFrame call,
    EvmByteCode code,
    InterpreterAccountStorage accountStorage,
    InterpreterResourceLimits resourceLimits,
    InterpreterExecutionSpec executionSpec
) : IInterpreterExecution, IDisposable
{
    public CallFrame Call { get; } = call;
    public EvmByteCode Code { get; } = code;
    public ZeroPaddedData CodeData { get; } = new(code.ByteCode);
    public ZeroPaddedData CallData { get; } = new(call.Type is EvmOpcode.Create or EvmOpcode.Create2
        ? ReadOnlyMemory<byte>.Empty
        : call.Input
    );

    public OperandStack Stack { get; } = new();
    public LinearMemory Memory { get; } = new(
        resourceLimits.MaxMemorySize,
        call.Gas,
        executionSpec.GasParameters.Memory.LinearCostPerWord,
        executionSpec.GasParameters.Memory.QuadraticDivisor
    );
    public ReturnDataBuffer ReturnData { get; set; }
    public InterpreterAccountStorage AccountStorage { get; } = accountStorage;

    IInterpreterFrame IInterpreterExecution.Frame => Call;
    IInterpreterStack IInterpreterExecution.Stack => Stack;
    IInterpreterMemory IInterpreterExecution.Memory => Memory;

    public SpeculationContext CaptureSpeculationContext(int programCounter)
        => new(this, programCounter, Stack.Count);

    public UInt256 ReadPushData(int programCounter, int pushLength)
    {
        if(pushLength == 0)
        {
            return UInt256.Zero;
        }

        var data = CodeData.Data.Span[(programCounter + 1)..];
        if(pushLength <= sizeof(uint) && data.Length >= sizeof(uint))
        {
            uint prefix = BinaryPrimitives.ReadUInt32BigEndian(data);
            return prefix >> ((sizeof(uint) - pushLength) * 8);
        }

        // Align by the declared width so truncated immediates are padded on the right.
        Span<byte> word = stackalloc byte[Bytes32.BYTE_LENGTH];
        word.Clear();
        data[..Math.Min(pushLength, data.Length)].CopyTo(word[^pushLength..]);
        return BinaryPrimitives.ReadUInt256BigEndian(word);
    }

    public void Dispose()
    {
        Stack.Dispose();
        Memory.Dispose();
    }
}
