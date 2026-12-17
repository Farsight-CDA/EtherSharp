using EtherSharp.Numerics;
using EtherSharp.Tx.Types;
using System.Buffers.Binary;

namespace EtherSharp.Tx.Legacy;

/// <summary>
/// Holds legacy gas pricing fields used to price a transaction.
/// </summary>
/// <param name="GasLimit">Gas limit to use for execution.</param>
/// <param name="GasPrice">Gas price to pay per gas unit.</param>
public sealed record LegacyGasParams(
    ulong GasLimit,
    UInt256 GasPrice
) : ITxGasParams<LegacyGasParams>
{
    /// <inheritdoc/>
    public byte[] Encode()
    {
        int size = 8 + 32;
        byte[] arr = new byte[size];
        var buffer = arr.AsSpan();

        BinaryPrimitives.WriteUInt64BigEndian(buffer[0..8], GasLimit);
        BinaryPrimitives.WriteUInt256BigEndian(buffer[8..40], GasPrice);

        return arr;
    }

    /// <inheritdoc/>
    public static LegacyGasParams Decode(ReadOnlySpan<byte> data)
        => new LegacyGasParams(
            BinaryPrimitives.ReadUInt64BigEndian(data[0..8]),
            BinaryPrimitives.ReadUInt256BigEndian(data[8..40])
        );

    /// <inheritdoc/>
    public LegacyGasParams? GetReplacementFromEstimate(LegacyGasParams estimate, UInt256 maxFeePerGasCap)
    {
        if(GasPrice >= estimate.GasPrice)
        {
            return null;
        }

        var price = UInt256.Max(IncrementByFactor(1105, 1000, 1).GasPrice, estimate.GasPrice);
        return price <= maxFeePerGasCap ? new LegacyGasParams(GasLimit, price) : null;
    }

    /// <inheritdoc/>
    public LegacyGasParams IncrementByFactor(UInt256 multiplier, UInt256 divider, UInt256 minimumIncrement)
    {
        if(multiplier < divider)
        {
            throw new ArgumentException("Multiplier must be larger than divider");
        }

        //
        return new LegacyGasParams(
            GasLimit,
            UInt256.Max(GasPrice + minimumIncrement, GasPrice * multiplier / divider)
        );
    }
}
