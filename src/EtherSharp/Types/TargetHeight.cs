using EtherSharp.Common.Converters.Json;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization;

namespace EtherSharp.Types;

/// <summary>
/// A struct used to specify the block number to use for certain client calls.
/// </summary>
/// <remarks>
/// Not all available TargetHeights are supported on every blockchain network.
/// </remarks>
[JsonConverter(typeof(TargetHeightConverter))]
public readonly struct TargetHeight : IEquatable<TargetHeight>
{
    /// <summary>
    /// The block height, or <see langword="null"/> if this is a named block selector.
    /// </summary>
    public ulong? Value { get; }

    /// <summary>
    /// Whether this target specifies a numeric block height.
    /// </summary>
    public bool IsNumeric
        => Value.HasValue;

    /// <summary>
    /// The JSON-RPC block parameter: a hex quantity or a block tag. The default value targets the latest block.
    /// </summary>
    internal string RpcValue
        => field ?? "latest";

    private TargetHeight(ulong? value, string rpcValue)
    {
        Value = value;
        RpcValue = rpcValue;
    }

    /// <summary>
    /// Targets the latest block.
    /// </summary>
    public static TargetHeight Latest { get; } = new(null, "latest");
    /// <summary>
    /// Targets the earliest available block on the node.
    /// </summary>
    public static TargetHeight Earliest { get; } = new(null, "earliest");
    /// <summary>
    /// Targets the latest safe block.
    /// </summary>
    public static TargetHeight Safe { get; } = new(null, "safe");
    /// <summary>
    /// Targets the latest finalized block.
    /// </summary>
    public static TargetHeight Finalized { get; } = new(null, "finalized");
    /// <summary>
    /// Targets the pending block.
    /// </summary>
    public static TargetHeight Pending { get; } = new(null, "pending");

    /// <summary>
    /// Targets the block at a given height.
    /// </summary>
    public static TargetHeight Height(ulong value)
    {
        if(value == 0)
        {
            return new TargetHeight(value, "0x0");
        }

        Span<byte> byteBuffer = stackalloc byte[sizeof(ulong)];

        BinaryPrimitives.WriteUInt64BigEndian(byteBuffer, value);

        byteBuffer = byteBuffer.TrimStart((byte) 0);

        int dataIndex = byteBuffer[0] < 16 ? 1 : 2;
        Span<char> hexBuffer = stackalloc char[(byteBuffer.Length * 2) + dataIndex];

        if(!Convert.TryToHexString(byteBuffer, hexBuffer[dataIndex..], out _))
        {
            throw new InvalidOperationException("Failed to convert to hex");
        }

        hexBuffer[0] = '0';
        hexBuffer[1] = 'x';

        return new TargetHeight(value, hexBuffer.ToString());
    }

    /// <summary>
    /// Returns the block height in decimal, or the block tag name such as <c>latest</c>.
    /// </summary>
    public readonly override string ToString()
        => Value?.ToString(CultureInfo.InvariantCulture) ?? RpcValue;

    /// <inheritdoc/>
    public readonly bool Equals(TargetHeight other)
        => StringComparer.Ordinal.Equals(RpcValue, other.RpcValue);

    /// <inheritdoc/>
    public readonly override bool Equals([NotNullWhen(true)] object? obj)
        => obj is TargetHeight targetHeight && Equals(targetHeight);

    /// <inheritdoc/>
    public readonly override int GetHashCode()
        => StringComparer.Ordinal.GetHashCode(RpcValue);

    /// <inheritdoc/>
    public static bool operator ==(TargetHeight left, TargetHeight right)
        => left.Equals(right);

    /// <inheritdoc/>
    public static bool operator !=(TargetHeight left, TargetHeight right)
        => !left.Equals(right);
}
