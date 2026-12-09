using EtherSharp.Numerics;
using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Client;

/// <summary>
/// Configures a call within an <c>eth_simulateV1</c> request.
/// </summary>
public readonly record struct SimulateCallOptions
{
    /// <summary>
    /// Gets the optional sender address.
    /// </summary>
    public Address? From { get; init; }

    /// <summary>
    /// Gets the optional gas limit for the simulated call.
    /// </summary>
    public ulong? GasLimit { get; init; }

    /// <summary>
    /// Gets the optional legacy gas price. Cannot be combined with EIP-1559 fees.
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
    /// Gets the optional account state overrides applied before the call.
    /// </summary>
    public IReadOnlyDictionary<Address, AccountOverride>? StateOverrides { get; init; }
}
