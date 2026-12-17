using EtherSharp.Numerics;
using EtherSharp.Tx.Types;
using System.Buffers.Binary;

namespace EtherSharp.Tx.EIP1559;

/// <summary>
/// Holds EIP-1559 gas and fee fields used to price a transaction.
/// </summary>
/// <param name="GasLimit">Gas limit to use for execution.</param>
/// <param name="MaxFeePerGas">Maximum fee per gas unit.</param>
/// <param name="MaxPriorityFeePerGas">Maximum priority fee per gas unit.</param>
public sealed record EIP1559GasParams(
    ulong GasLimit,
    UInt256 MaxFeePerGas,
    UInt256 MaxPriorityFeePerGas
) : ITxGasParams<EIP1559GasParams>
{
    /// <inheritdoc/>
    public static EIP1559GasParams Decode(ReadOnlySpan<byte> data)
    {
        ulong gasLimit = BinaryPrimitives.ReadUInt64BigEndian(data[0..8]);
        var maxFeePerGas = BinaryPrimitives.ReadUInt256BigEndian(data[8..40]);
        var maxPriorityFeePerGas = BinaryPrimitives.ReadUInt256BigEndian(data[40..72]);

        return new EIP1559GasParams(gasLimit, maxFeePerGas, maxPriorityFeePerGas);
    }

    /// <inheritdoc/>
    public byte[] Encode()
    {
        int size = 8 + 32 + 32;

        byte[] arr = new byte[size];
        var buffer = arr.AsSpan();

        BinaryPrimitives.WriteUInt64BigEndian(buffer[0..8], GasLimit);
        BinaryPrimitives.WriteUInt256BigEndian(buffer[8..40], MaxFeePerGas);
        BinaryPrimitives.WriteUInt256BigEndian(buffer[40..72], MaxPriorityFeePerGas);

        return arr;
    }

    /// <inheritdoc/>
    public EIP1559GasParams? GetReplacementFromEstimate(EIP1559GasParams estimate, UInt256 maxFeePerGasCap)
    {
        if(MaxFeePerGas >= estimate.MaxFeePerGas && MaxPriorityFeePerGas >= estimate.MaxPriorityFeePerGas)
        {
            return null;
        }

        var minimum = IncrementByFactor(1105, 1000, 1);
        var fee = UInt256.Max(minimum.MaxFeePerGas, estimate.MaxFeePerGas);
        var tip = UInt256.Max(minimum.MaxPriorityFeePerGas, estimate.MaxPriorityFeePerGas);
        return fee <= maxFeePerGasCap ? new EIP1559GasParams(GasLimit, fee, tip) : null;
    }

    /// <inheritdoc/>
    public EIP1559GasParams IncrementByFactor(UInt256 multiplier, UInt256 divider, UInt256 minimumIncrement)
    {
        if(multiplier < divider)
        {
            throw new ArgumentException("Multiplier must be larger than divider");
        }

        //
        return new EIP1559GasParams(
            GasLimit,
            UInt256.Max(MaxFeePerGas + minimumIncrement, MaxFeePerGas * multiplier / divider),
            UInt256.Max(MaxPriorityFeePerGas + minimumIncrement, MaxPriorityFeePerGas * multiplier / divider)
        );
    }
}
