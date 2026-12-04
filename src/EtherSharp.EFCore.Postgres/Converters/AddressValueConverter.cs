using EtherSharp.Types;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EtherSharp.EFCore.Postgres.Converters;

/// <summary>
/// Stores an <see cref="Address"/> as its 20 raw bytes in a <c>bytea</c> column.
/// </summary>
public sealed class AddressValueConverter() : ValueConverter<Address, byte[]>(
    address => address.ToArray(),
    bytes => Address.FromBytes(bytes)
);
