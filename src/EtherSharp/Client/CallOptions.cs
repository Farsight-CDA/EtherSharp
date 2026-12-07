using EtherSharp.Numerics;
using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Client;

/// <summary>
/// Configures the execution context for an EVM call.
/// </summary>
public readonly record struct CallOptions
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
    /// Gets the optional gas limit for the outer transaction simulation.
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
    /// Gets the optional transaction access list.
    /// </summary>
    public StateAccess[]? AccessList { get; init; }

    /// <summary>
    /// Gets the optional account state overrides.
    /// </summary>
    public IReadOnlyDictionary<Address, AccountOverride>? StateOverrides { get; init; }

    /// <summary>
    /// Gets the optional block context overrides.
    /// </summary>
    public BlockOverride? BlockOverrides { get; init; }

    /// <summary>
    /// Creates call options targeting a specific block context.
    /// </summary>
    /// <param name="targetHeight">Target block context.</param>
    public static implicit operator CallOptions(TargetHeight targetHeight)
        => new() { TargetHeight = targetHeight };
}
