using EtherSharp.Types;

namespace EtherSharp.Tx;

/// <summary>
/// Contains an encoded signed transaction and its hash.
/// </summary>
/// <param name="EncodedTx">The raw encoded signed transaction bytes.</param>
/// <param name="Hash">The transaction hash.</param>
public readonly record struct SignedTransaction(ReadOnlyMemory<byte> EncodedTx, Bytes32 Hash);
