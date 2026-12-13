namespace EtherSharp.Tx.Watcher;

/// <summary>
/// Outcome of checking a <c>(sender, nonce)</c> slot via <see cref="ITxWatch"/>.
/// </summary>
public closed record TxInclusionCheckResult
{
    /// <summary>
    /// The nonce was unused at the end of the observed block.
    /// </summary>
    public sealed record Pending(ulong BlockNumber) : TxInclusionCheckResult;

    /// <summary>
    /// The nonce was consumed on-chain and the watch resolved.
    /// </summary>
    public sealed record Resolved(TxWatchResult Result) : TxInclusionCheckResult;
}
