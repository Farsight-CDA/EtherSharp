namespace EtherSharp.Tx.Watcher;

/// <summary>
/// Observed nonce of a sender at a block.
/// </summary>
/// <param name="Nonce">The observed nonce.</param>
/// <param name="BlockNumber">The block the nonce was observed at.</param>
/// <param name="IsIntermediate">
/// Whether <paramref name="Nonce"/> was observed right after a transaction within the block instead of at its end.
/// Later transactions of the sender in the same block may still use higher nonces.
/// </param>
public readonly record struct NonceObservation(
    ulong Nonce,
    ulong BlockNumber,
    bool IsIntermediate
);
