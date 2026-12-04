using EtherSharp.Types;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EtherSharp.EFCore.Postgres.Converters;

/// <summary>
/// Stores a fixed-size byte value such as <see cref="Bytes32"/> as its raw bytes in a <c>bytea</c> column.
/// </summary>
/// <typeparam name="TBytes">One of the <c>Bytes1</c> to <c>Bytes32</c> types.</typeparam>
/// <remarks>Reading a value of the wrong length throws an <see cref="ArgumentException"/>.</remarks>
public sealed class FixedBytesValueConverter<TBytes>() : ValueConverter<TBytes, byte[]>(
    value => ToBytes(value),
    bytes => FromBytes(bytes)
)
    where TBytes : struct, IFixedBytes<TBytes>
{
    // Expression trees cannot call static abstract interface members directly.
    private static byte[] ToBytes(TBytes value)
        => value.ToArray();

    private static TBytes FromBytes(byte[] bytes)
        => TBytes.FromBytes(bytes);
}
