using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Text.Json.Serialization;

namespace EtherSharp.Realtime.Blocks;

/// <summary>
/// Represents core metadata for a block.
/// </summary>
/// <param name="Number">The block height.</param>
/// <param name="Timestamp">The timestamp of when the block was produced.</param>
/// <param name="Hash">The unique hash of the block.</param>
/// <param name="ParentHash">The hash of the parent block.</param>
/// <param name="Nonce">The nonce used in block production.</param>
/// <param name="Miner">The address of the block producer.</param>
/// <param name="GasLimit">The maximum amount of gas allowed in the block.</param>
/// <param name="GasUsed">The amount of gas consumed by transactions in the block.</param>
/// <param name="LogsBloom">Bloom filter aggregating all logs in the block.</param>
/// <param name="StateRoot">State trie root after executing this block.</param>
/// <param name="ReceiptsRoot">Merkle root of the transaction receipts trie.</param>
/// <param name="TransactionsRoot">Merkle root of the transactions trie.</param>
/// <param name="BaseFeePerGas">EIP-1559 base fee for this block, when provided by the node.</param>
public sealed record BlockHeader(
    [property: JsonRequired] ulong Number,
    [property: JsonRequired] DateTimeOffset Timestamp,
    [property: JsonRequired] Bytes32 Hash,
    [property: JsonRequired] Bytes32 ParentHash,
    [property: JsonRequired] ulong Nonce,
    [property: JsonRequired] Address Miner,
    [property: JsonRequired] ulong GasLimit,
    [property: JsonRequired] ulong GasUsed,
    [property: JsonRequired] string LogsBloom,
    [property: JsonRequired] Bytes32 StateRoot,
    [property: JsonRequired] Bytes32 ReceiptsRoot,
    [property: JsonRequired] Bytes32 TransactionsRoot,
    UInt256? BaseFeePerGas = null
);
