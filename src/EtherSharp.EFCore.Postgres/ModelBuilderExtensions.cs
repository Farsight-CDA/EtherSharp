using EtherSharp.Client.Services.ResiliencyLayer;
using EtherSharp.EFCore.Postgres.Converters;
using EtherSharp.EFCore.Postgres.ResiliencyLayer;
using EtherSharp.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EtherSharp.EFCore.Postgres;

/// <summary>
/// Adds the EtherSharp entities to a model.
/// </summary>
public static class ModelBuilderExtensions
{
    extension(ModelBuilder modelBuilder)
    {
        /// <summary>
        /// Maps <see cref="TxSubmissionStorage"/> to the <c>EtherSharpTxSubmissions</c> table used by <see cref="PostgresResiliencyLayer{TContext}"/>.
        /// </summary>
        /// <remarks>
        /// Call this from <see cref="DbContext.OnModelCreating(ModelBuilder)"/>.
        /// The mapping does not depend on <see cref="ModelConfigurationBuilderExtensions.AddEtherSharpConversions"/>.
        /// </remarks>
        /// <returns>The builder of the entity, for renaming the table or its columns.</returns>
        public EntityTypeBuilder<TxSubmissionStorage> AddEtherSharpTxSubmissions()
        {
            var builder = modelBuilder.Entity<TxSubmissionStorage>();

            builder.ToTable("EtherSharpTxSubmissions");
            builder.HasKey(x => new { x.ChainId, x.Sender, x.Id, x.Sequence });
            builder.HasIndex(x => new { x.ChainId, x.Sender, x.Nonce });

            builder.Property(x => x.Sender)
                .HasConversion<AddressValueConverter>()
                .HasColumnType("bytea");
            builder.Property(x => x.TxHash)
                .HasConversion<FixedBytesValueConverter<Bytes32>>()
                .HasColumnType("bytea");
            builder.Property(x => x.To)
                .HasConversion<AddressValueConverter>()
                .HasColumnType("bytea");
            builder.Property(x => x.Value)
                .HasConversion<UInt256ValueConverter>()
                .HasColumnType("numeric(78,0)");

            return builder;
        }
    }
}
