using EtherSharp.Interpreter.Runtime;
using EtherSharp.Interpreter.Runtime.ExecutionSpecs;
using EtherSharp.Interpreter.Runtime.Precompiles;
using EtherSharp.Types;
using Microsoft.Extensions.Logging;
using System.Collections.Frozen;

namespace EtherSharp.Interpreter.Forking;

/// <summary>
/// Creates independent interpreters over one cached upstream state and block context.
/// </summary>
/// <param name="dataProvider">The provider used to fetch missing upstream state.</param>
/// <param name="context">The block context shared by every interpreter created from this fork.</param>
/// <param name="options">Fork configuration.</param>
public sealed partial class InterpreterStateFork(
    IInterpreterDataProvider dataProvider,
    InterpreterContext context,
    InterpreterForkOptions options = default
)
{
    private readonly IInterpreterDataProvider _dataProvider = dataProvider ?? throw new ArgumentNullException(nameof(dataProvider));
    private readonly ulong? _callGasLimit = options.CallGasLimit;
    private readonly Lock _lock = new();

    internal InterpreterStateCache Cache { get; } = new(options.InitialState);
    internal ILogger? SpeculationLogger { get; init; }
    internal SpeculativePrefetchOptions SpeculativePrefetch { get; } = options.SpeculativePrefetch?.Validate()
        ?? SpeculativePrefetchOptions.Default;
    internal FrozenDictionary<Address, IPrecompile> Precompiles { get; } = (options.ExecutionSpec ?? InterpreterExecutionSpec.Latest)
        .ValidateAndCreatePrecompileLookup();

    /// <summary>The block context shared by this fork's interpreters.</summary>
    public InterpreterContext Context { get; } = context ?? throw new ArgumentNullException(nameof(context));

    /// <summary>The consensus rules shared by this fork's interpreters.</summary>
    public InterpreterExecutionSpec ExecutionSpec { get; } = options.ExecutionSpec ?? InterpreterExecutionSpec.Latest;

    internal ulong GetCallGasLimit()
    {
        ulong gasLimit = _callGasLimit ?? (ulong) Context.GasLimit;
        return gasLimit == 0
            ? throw new InvalidOperationException("The interpreter call gas limit is zero. Set InterpreterForkOptions.CallGasLimit to a positive value.")
            : gasLimit;
    }

    /// <summary>
    /// Creates an independent interpreter over this state fork.
    /// </summary>
    /// <param name="resourceLimits">The interpreter resource limits.</param>
    /// <returns>An interpreter whose retained state can be used in structured runs and cloned.</returns>
    public IInterpreter CreateInterpreter(
        InterpreterResourceLimits? resourceLimits = null
    ) => new InterpreterRuntime(
        this,
        resourceLimits?.Validate() ?? InterpreterResourceLimits.Default
    );

    /// <summary>Creates an independent interpreter from another interpreter's retained state.</summary>
    /// <param name="source">An idle interpreter belonging to this fork.</param>
    /// <returns>An interpreter with independent local state and the source's execution configuration and interruption count.</returns>
    public IInterpreter CloneInterpreter(IInterpreter source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(source is not InterpreterRuntime runtime
            || runtime.Fork != this)
        {
            throw new ArgumentException("The source interpreter must belong to this fork.", nameof(source));
        }

        lock(_lock)
        {
            return runtime.Participant is not null
                ? throw new InvalidOperationException("An interpreter cannot be cloned while its structured lane is active.")
                : runtime.Clone();
        }
    }
}
