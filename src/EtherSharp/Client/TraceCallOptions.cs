using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.Client;

/// <summary>
/// Configures the execution context and tracing behavior for a simulated call.
/// </summary>
public readonly record struct TraceCallOptions
{
    /// <summary>
    /// Gets the block context against which the call executes.
    /// </summary>
    public TargetHeight TargetHeight { get; init; }

    /// <summary>
    /// Gets the optional sender address.
    /// </summary>
    public Address? From { get; init; }

    /// <summary>
    /// Gets the optional gas limit for the simulated call.
    /// </summary>
    public ulong? GasLimit { get; init; }

    /// <summary>
    /// Gets the optional legacy gas price. Cannot be combined with the EIP-1559 fees.
    /// </summary>
    public UInt256? GasPrice { get; init; }

    /// <summary>
    /// Gets the optional EIP-1559 maximum fee per gas.
    /// </summary>
    public UInt256? MaxFeePerGas { get; init; }

    /// <summary>
    /// Gets the optional EIP-1559 maximum priority fee per gas.
    /// </summary>
    public UInt256? MaxPriorityFeePerGas { get; init; }

    /// <summary>
    /// Gets the optional account state overrides.
    /// </summary>
    public IReadOnlyDictionary<Address, AccountOverride>? StateOverrides { get; init; }

    /// <summary>
    /// Gets the optional block context overrides.
    /// </summary>
    public BlockOverride? BlockOverrides { get; init; }

    /// <summary>
    /// Gets the maximum number of milliseconds the node may spend tracing the call.
    /// </summary>
    public uint? TimeoutMilliseconds { get; init; }

    /// <summary>
    /// Gets the transaction index whose resulting intra-block state is used.
    /// </summary>
    public uint? TransactionIndex { get; init; }

    /// <summary>
    /// Creates trace-call options from normal call options.
    /// </summary>
    public static implicit operator TraceCallOptions(CallOptions options)
        => new()
        {
            TargetHeight = options.TargetHeight,
            From = options.From,
            GasLimit = options.GasLimit,
            GasPrice = options.GasPrice,
            MaxFeePerGas = options.MaxFeePerGas,
            MaxPriorityFeePerGas = options.MaxPriorityFeePerGas,
            StateOverrides = options.StateOverrides,
            BlockOverrides = options.BlockOverrides
        };

    /// <summary>
    /// Creates trace-call options targeting a specific block context.
    /// </summary>
    public static implicit operator TraceCallOptions(TargetHeight targetHeight)
        => new() { TargetHeight = targetHeight };
}
