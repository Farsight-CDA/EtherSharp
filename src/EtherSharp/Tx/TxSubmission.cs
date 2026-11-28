using EtherSharp.Client.Services.ResiliencyLayer;
using EtherSharp.Tx.Types;
using EtherSharp.Types;

namespace EtherSharp.Tx;

/// <summary>
/// Captures one signed submission attempt for a specific nonce.
/// </summary>
/// <typeparam name="TTxParams">Transaction parameter type.</typeparam>
/// <typeparam name="TTxGasParams">Gas parameter type.</typeparam>
/// <param name="ChainId">Chain id used when signing this submission.</param>
/// <param name="Nonce">Account nonce used when signing this submission.</param>
/// <param name="Sequence">Submission revision for the same logical transaction on this nonce; starts at <c>0</c> and increments for replacements.</param>
/// <param name="TxHash">Transaction hash of this signed payload.</param>
/// <param name="SignedTx">Raw signed transaction bytes used for publish.</param>
/// <param name="Call">Original call input this submission was built from.</param>
/// <param name="Params">Transaction parameters used for encoding/signing.</param>
/// <param name="GasParams">Gas parameters used for encoding/signing.</param>
public sealed record TxSubmission<TTxParams, TTxGasParams>(
    ulong ChainId,
    ulong Nonce,
    uint Sequence,
    Bytes32 TxHash,
    ReadOnlyMemory<byte> SignedTx,
    ITxInput Call,
    TTxParams Params,
    TTxGasParams GasParams
)
    where TTxParams : class, ITxParams<TTxParams>
    where TTxGasParams : class, ITxGasParams<TTxGasParams>
{
    /// <summary>
    /// Converts this submission to its persisted resiliency representation.
    /// </summary>
    /// <param name="id">Logical transaction ID shared by all attempts.</param>
    /// <param name="sender">Address of the signer.</param>
    /// <returns>The storage model used by the resiliency layer.</returns>
    public TxSubmissionStorage ToStorageType(Guid id, Address sender)
        => new TxSubmissionStorage(
            id,
            ChainId,
            sender,
            Sequence,
            Nonce,
            TxHash,
            SignedTx.ToArray(),
            Call.To?.ToString(),
            Call.Value,
            Call.Data.ToArray(),
            Params.Encode(),
            GasParams.Encode()
        );
}
