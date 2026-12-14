using EtherSharp.Contract;
using EtherSharp.Interpreter.Runtime.ExecutionSpecs;
using EtherSharp.Interpreter.Runtime.Memory;
using EtherSharp.Interpreter.Runtime.Stack;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Interpreter.Runtime.Tracing;

namespace EtherSharp.Interpreter.Runtime;

internal sealed class BytecodeFrame(
    CallFrame call,
    EVMByteCode code,
    InterpreterAccountStorage accountStorage,
    InterpreterResourceLimits resourceLimits,
    InterpreterExecutionSpec executionSpec
) : IInterpreterExecution, IDisposable
{
    public CallFrame Call { get; } = call;
    public EVMByteCode Code { get; } = code;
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

    public void Dispose()
    {
        Stack.Dispose();
        Memory.Dispose();
    }
}
