using EtherSharp.Numerics;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Numerics;

namespace EtherSharp.EFCore.Postgres.Converters;

/// <summary>
/// Stores an <see cref="Int256"/> as a <c>numeric(78,0)</c> column.
/// </summary>
/// <remarks>Reading a value outside the <see cref="Int256"/> range throws an <see cref="OverflowException"/>.</remarks>
public sealed class Int256ValueConverter() : ValueConverter<Int256, BigInteger>(
    value => (BigInteger) value,
    value => (Int256) value
);
