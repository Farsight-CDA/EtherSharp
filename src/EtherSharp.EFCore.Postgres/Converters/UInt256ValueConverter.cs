using EtherSharp.Numerics;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Numerics;

namespace EtherSharp.EFCore.Postgres.Converters;

/// <summary>
/// Stores a <see cref="UInt256"/> as a <c>numeric(78,0)</c> column.
/// </summary>
/// <remarks>Reading a value outside the <see cref="UInt256"/> range throws an <see cref="OverflowException"/>.</remarks>
public sealed class UInt256ValueConverter() : ValueConverter<UInt256, BigInteger>(
    value => (BigInteger) value,
    value => (UInt256) value
);
