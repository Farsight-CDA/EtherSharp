using EtherSharp.EFCore.Postgres.Converters;
using EtherSharp.Numerics;
using EtherSharp.Types;
using Microsoft.EntityFrameworkCore;

namespace EtherSharp.EFCore.Postgres;

/// <summary>
/// Registers the EtherSharp type mappings on a model.
/// </summary>
public static class ModelConfigurationBuilderExtensions
{
    extension(ModelConfigurationBuilder configurationBuilder)
    {
        /// <summary>
        /// Maps all <see cref="Address"/>, <see cref="UInt256"/>, <see cref="Int256"/> and <c>Bytes1</c> to <c>Bytes32</c> properties,
        /// including their nullable variants.
        /// </summary>
        /// <remarks>
        /// Call this from <see cref="DbContext.ConfigureConventions(ModelConfigurationBuilder)"/>.
        /// <list type="bullet">
        /// <item><see cref="Address"/> and <c>Bytes1</c> to <c>Bytes32</c> are stored as <c>bytea</c>.</item>
        /// <item><see cref="UInt256"/> and <see cref="Int256"/> are stored as <c>numeric(78,0)</c>.</item>
        /// </list>
        /// </remarks>
        /// <returns>The same builder.</returns>
        public ModelConfigurationBuilder AddEtherSharpConversions()
        {
            configurationBuilder
                .Properties<Address>()
                .HaveConversion<AddressValueConverter>()
                .HaveColumnType("bytea");
            configurationBuilder
                .Properties<UInt256>()
                .HaveConversion<UInt256ValueConverter>()
                .HaveColumnType("numeric(78,0)");
            configurationBuilder
                .Properties<Int256>()
                .HaveConversion<Int256ValueConverter>()
                .HaveColumnType("numeric(78,0)");

            AddFixedBytesConversion<Bytes1>(configurationBuilder);
            AddFixedBytesConversion<Bytes2>(configurationBuilder);
            AddFixedBytesConversion<Bytes3>(configurationBuilder);
            AddFixedBytesConversion<Bytes4>(configurationBuilder);
            AddFixedBytesConversion<Bytes5>(configurationBuilder);
            AddFixedBytesConversion<Bytes6>(configurationBuilder);
            AddFixedBytesConversion<Bytes7>(configurationBuilder);
            AddFixedBytesConversion<Bytes8>(configurationBuilder);
            AddFixedBytesConversion<Bytes9>(configurationBuilder);
            AddFixedBytesConversion<Bytes10>(configurationBuilder);
            AddFixedBytesConversion<Bytes11>(configurationBuilder);
            AddFixedBytesConversion<Bytes12>(configurationBuilder);
            AddFixedBytesConversion<Bytes13>(configurationBuilder);
            AddFixedBytesConversion<Bytes14>(configurationBuilder);
            AddFixedBytesConversion<Bytes15>(configurationBuilder);
            AddFixedBytesConversion<Bytes16>(configurationBuilder);
            AddFixedBytesConversion<Bytes17>(configurationBuilder);
            AddFixedBytesConversion<Bytes18>(configurationBuilder);
            AddFixedBytesConversion<Bytes19>(configurationBuilder);
            AddFixedBytesConversion<Bytes20>(configurationBuilder);
            AddFixedBytesConversion<Bytes21>(configurationBuilder);
            AddFixedBytesConversion<Bytes22>(configurationBuilder);
            AddFixedBytesConversion<Bytes23>(configurationBuilder);
            AddFixedBytesConversion<Bytes24>(configurationBuilder);
            AddFixedBytesConversion<Bytes25>(configurationBuilder);
            AddFixedBytesConversion<Bytes26>(configurationBuilder);
            AddFixedBytesConversion<Bytes27>(configurationBuilder);
            AddFixedBytesConversion<Bytes28>(configurationBuilder);
            AddFixedBytesConversion<Bytes29>(configurationBuilder);
            AddFixedBytesConversion<Bytes30>(configurationBuilder);
            AddFixedBytesConversion<Bytes31>(configurationBuilder);
            AddFixedBytesConversion<Bytes32>(configurationBuilder);

            return configurationBuilder;
        }
    }

    private static void AddFixedBytesConversion<TBytes>(ModelConfigurationBuilder configurationBuilder)
        where TBytes : struct, IFixedBytes<TBytes>
        => configurationBuilder
            .Properties<TBytes>()
            .HaveConversion<FixedBytesValueConverter<TBytes>>()
            .HaveColumnType("bytea");
}
