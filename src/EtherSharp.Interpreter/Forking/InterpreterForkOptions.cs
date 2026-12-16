using EtherSharp.Interpreter.Runtime.ExecutionSpecs;

namespace EtherSharp.Interpreter.Forking;

/// <summary>Configures an interpreter fork independently of its upstream data provider.</summary>
public readonly record struct InterpreterForkOptions
{
    /// <summary>
    /// The consensus rules used by this fork's interpreters.
    /// Defaults to <see cref="InterpreterExecutionSpec.Latest"/> when unspecified.
    /// </summary>
    public InterpreterExecutionSpec? ExecutionSpec { get; init; }

    /// <summary>
    /// The execution gas budget for calls executed or simulated by this fork's interpreters.
    /// Defaults to the block context's gas limit when unspecified. Calls throw
    /// <see cref="InvalidOperationException"/> if the resulting limit is zero.
    /// </summary>
    /// <remarks>
    /// Does not change the block gas limit exposed by <c>GASLIMIT</c> or the gas limit of explicit transactions.
    /// </remarks>
    public ulong? CallGasLimit { get; init; }

    /// <summary>
    /// Disables <c>BLOBBASEFEE</c> without probing it on the upstream RPC endpoint.
    /// </summary>
    /// <remarks>
    /// Use this for chains whose RPC handlers crash when opcode <c>0x4A</c> is executed.
    /// </remarks>
    public bool DisableBlobBaseFee { get; init; }

    /// <summary>
    /// Controls lookahead on opcode state misses. Defaults to <see cref="SpeculativePrefetchOptions.Default"/>
    /// when unspecified. Set to <see cref="SpeculativePrefetchOptions.Disabled"/> to opt out.
    /// </summary>
    public SpeculativePrefetchOptions? SpeculativePrefetch { get; init; }

    /// <summary>
    /// Application-known upstream values matching the fork's state snapshot.
    /// For pre-block forks, these must describe the parent block's post-state.
    /// </summary>
    public IReadOnlyList<InterpreterDataResult>? InitialState { get; init; }
}
