using EtherSharp.Client.Services.TxPublisher;
using EtherSharp.Numerics;
using EtherSharp.RPC.Transport;
using EtherSharp.Tx.Types;
using EtherSharp.Tx.Watcher;
using System.Collections.Immutable;

namespace EtherSharp.Tx;

/// <summary>
/// Represents a prepared or in-flight logical transaction independent of its transaction parameter types.
/// </summary>
/// <remarks>
/// Disposing cancels in-flight operations and stops local tracking, but never rolls back:
/// the nonce stays allocated, persisted submissions are kept and broadcast transactions may still be included.
/// </remarks>
public interface IPendingTx : IAsyncDisposable
{
    /// <summary>
    /// Stable ID identifying this logical transaction in the resiliency layer.
    /// </summary>
    public Guid Id { get; }

    /// <summary>
    /// Original call payload for this transaction.
    /// </summary>
    public ITxInput Call { get; }

    /// <summary>
    /// Persists the latest submission if it has not yet been persisted, broadcasts the latest signed payload
    /// through the configured publisher, and returns immediately without waiting for inclusion.
    /// Safe to call repeatedly to rebroadcast the latest submission.
    /// </summary>
    /// <param name="requestOptions">Transport-specific request options.</param>
    /// <param name="cancellationToken">Token used to cancel the publish request.</param>
    /// <returns>The immediate broadcast outcome.</returns>
    public Task<TxSubmissionResult> PublishAsync(
        RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Waits for an inclusion check on this transaction's nonce slot.
    /// </summary>
    /// <param name="minBlockNumber">Minimum block number for a pending result.</param>
    /// <param name="cancellationToken">Token used to cancel waiting.</param>
    /// <returns>The inclusion outcome or the latest block at which the nonce was unused.</returns>
    public Task<TxInclusionCheckResult> WaitForInclusionCheckAsync(
        ulong minBlockNumber = 0,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Waits for this transaction's nonce slot to resolve on-chain as confirmed or replaced.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel waiting.</param>
    /// <returns>The inclusion outcome for this transaction's nonce slot.</returns>
    public Task<TxWatchResult> WaitForInclusionAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for this transaction's nonce slot to resolve on-chain as confirmed or replaced.
    /// </summary>
    /// <param name="timeout">Maximum duration to wait before returning <see langword="null"/>.</param>
    /// <param name="cancellationToken">Token used to cancel waiting.</param>
    /// <returns>
    /// The inclusion outcome for this transaction's nonce slot, or <see langword="null"/> if <paramref name="timeout"/> elapsed.
    /// </returns>
    public Task<TxWatchResult?> WaitForInclusionAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Waits for inclusion and, if one of this transaction's submissions was included, fetches its receipt.
    /// </summary>
    /// <param name="requestOptions">Transport-specific request options used when fetching the receipt.</param>
    /// <param name="cancellationToken">Token used to cancel waiting or receipt retrieval.</param>
    /// <returns>The receipt outcome for this transaction.</returns>
    public Task<TxReceiptResult> WaitForReceiptAsync(
        RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for inclusion and, if one of this transaction's submissions was included, fetches its receipt.
    /// </summary>
    /// <param name="timeout">Maximum duration to wait before returning <see langword="null"/>.</param>
    /// <param name="requestOptions">Transport-specific request options used when fetching the receipt.</param>
    /// <param name="cancellationToken">Token used to cancel waiting or receipt retrieval.</param>
    /// <returns>
    /// The receipt outcome for this transaction, or <see langword="null"/> if <paramref name="timeout"/> elapsed.
    /// </returns>
    public Task<TxReceiptResult?> WaitForReceiptAsync(
        TimeSpan timeout,
        RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Releases the nonce back to the allocator, deletes persisted submissions, and disposes this handle
    /// if the nonce can still be released. Does not cancel anything on-chain.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel waiting to abandon.</param>
    /// <returns><see langword="true"/> if abandoned; <see langword="false"/> if the handle remains active.</returns>
    public Task<bool> TryAbandonAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents a prepared or in-flight logical transaction with single-step publish, reprice, and confirmation operations.
/// </summary>
/// <typeparam name="TTxParams">Transaction parameter type.</typeparam>
/// <typeparam name="TTxGasParams">Gas parameter type.</typeparam>
public interface IPendingTx<TTxParams, TTxGasParams> : IPendingTx
    where TTxParams : class, ITxParams<TTxParams>
    where TTxGasParams : class, ITxGasParams<TTxGasParams>
{
    /// <summary>
    /// Most recent signed submission attempt for this transaction on its active nonce.
    /// </summary>
    public TxSubmission<TTxParams, TTxGasParams> LatestSubmission { get; }

    /// <summary>
    /// Signed submission attempts for this transaction on its active nonce, ordered newest first.
    /// </summary>
    public ImmutableArray<TxSubmission<TTxParams, TTxGasParams>> TxSubmissions { get; }

    /// <summary>
    /// Signs a new submission at the same nonce with updated gas parameters and registers its hash with
    /// the active watcher. Does not persist or broadcast.
    /// Does not check whether the nonce is still open: if it was already consumed, <see cref="IPendingTx.PublishAsync"/>
    /// reports <see cref="TxSubmissionResult.NonceTooLow"/> and the wait methods report the outcome.
    /// </summary>
    /// <param name="gasParams">Updated gas parameters for the replacement submission.</param>
    /// <param name="cancellationToken">Token used to cancel signing.</param>
    /// <returns>The newly created submission, which is now <see cref="LatestSubmission"/>.</returns>
    public Task<TxSubmission<TTxParams, TTxGasParams>> RepriceAsync(
        TTxGasParams gasParams,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Estimates current fees and signs a replacement only if the estimate exceeds the latest fees.
    /// Keeps the gas limit and applies at least the default replacement bump. Does not persist or broadcast.
    /// </summary>
    /// <param name="maxFeePerGasCap">Inclusive upper bound on the replacement fee per gas.</param>
    /// <param name="cancellationToken">Token used to cancel estimation or signing.</param>
    /// <returns>False if the current fees suffice or the replacement would exceed the cap; otherwise true.</returns>
    public Task<bool> TryRepriceFromEstimateAsync(
        UInt256 maxFeePerGasCap,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Signs a replacement at the same nonce using the latest fees scaled by 1105/1000 (a 10.5% bump),
    /// with a minimum increase of 1 wei per gas. Does not persist or broadcast.
    /// Does not check whether the nonce is still open: if it was already consumed, <see cref="IPendingTx.PublishAsync"/>
    /// reports <see cref="TxSubmissionResult.NonceTooLow"/> and the wait methods report the outcome.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel signing.</param>
    /// <returns>The signed replacement, which is now <see cref="LatestSubmission"/>.</returns>
    public Task<TxSubmission<TTxParams, TTxGasParams>> BumpFeesAsync(CancellationToken cancellationToken = default)
        => BumpFeesAsync(1105, 1000, 1, cancellationToken);

    /// <summary>
    /// Signs a replacement at the same nonce by scaling the latest submission's fees.
    /// Registers the replacement hash with the active watcher without persisting or broadcasting.
    /// Does not check whether the nonce is still open: if it was already consumed, <see cref="IPendingTx.PublishAsync"/>
    /// reports <see cref="TxSubmissionResult.NonceTooLow"/> and the wait methods report the outcome.
    /// </summary>
    /// <param name="multiplier">Numerator of the fee scaling factor, at least <paramref name="divider"/>.</param>
    /// <param name="divider">Nonzero denominator of the fee scaling factor.</param>
    /// <param name="minimumIncrement">Minimum absolute increase in each fee per gas.</param>
    /// <param name="cancellationToken">Token used to cancel signing.</param>
    /// <returns>The signed replacement, which is now <see cref="LatestSubmission"/>.</returns>
    public Task<TxSubmission<TTxParams, TTxGasParams>> BumpFeesAsync(
        UInt256 multiplier, UInt256 divider, UInt256 minimumIncrement,
        CancellationToken cancellationToken = default
    );
}
