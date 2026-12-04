using EtherSharp.Client.Services.ResiliencyLayer;
using Microsoft.EntityFrameworkCore;

namespace EtherSharp.EFCore.Postgres.ResiliencyLayer;

/// <summary>
/// Persists transaction submissions in the table mapped by <see cref="ModelBuilderExtensions.AddEtherSharpTxSubmissions"/>.
/// </summary>
/// <typeparam name="TContext">The context whose model contains the submissions table.</typeparam>
/// <param name="contextFactory">Creates a short-lived context for every operation.</param>
public sealed class PostgresResiliencyLayer<TContext>(IDbContextFactory<TContext> contextFactory) : IResiliencyLayer
    where TContext : DbContext
{
    private readonly IDbContextFactory<TContext> _contextFactory = contextFactory;

    /// <inheritdoc />
    public async Task StoreTxSubmissionAsync(TxSubmissionStorage txSubmission, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.Set<TxSubmissionStorage>().Add(txSubmission);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ReplaceTxSubmissionsAsync(TxSubmissionStorage txSubmission, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(
            async cancellationToken =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                await context.Set<TxSubmissionStorage>()
                    .Where(x => x.ChainId == txSubmission.ChainId && x.Sender == txSubmission.Sender && x.Id == txSubmission.Id)
                    .ExecuteDeleteAsync(cancellationToken);
                context.Set<TxSubmissionStorage>().Add(txSubmission);
                await context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            },
            cancellationToken
        );
    }

    /// <inheritdoc />
    public async Task DeleteTxSubmissionsAsync(TxSenderKey senderKey, Guid id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await context.Set<TxSubmissionStorage>()
            .Where(x => x.ChainId == senderKey.ChainId && x.Sender == senderKey.Sender && x.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ulong?> GetLastSubmittedNonceAsync(TxSenderKey senderKey, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Set<TxSubmissionStorage>()
            .Where(x => x.ChainId == senderKey.ChainId && x.Sender == senderKey.Sender)
            .MaxAsync(x => (ulong?) x.Nonce, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TxSubmissionStorage>> FetchTxSubmissionsAsync(
        TxSenderKey senderKey, Guid id, CancellationToken cancellationToken = default
    )
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Set<TxSubmissionStorage>()
            .AsNoTracking()
            .Where(x => x.ChainId == senderKey.ChainId && x.Sender == senderKey.Sender && x.Id == id)
            .ToListAsync(cancellationToken);
    }
}
