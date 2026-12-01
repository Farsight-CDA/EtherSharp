using EtherSharp.Numerics;
using System.Buffers.Binary;

namespace EtherSharp.Query.Operations;

internal static class ParameterlessQueryOperations
{
    public static IQuery<ulong> BlockNumber { get; } = ReadUInt64(QueryOperationId.GetBlockNumber);
    public static IQuery<ulong> BlockHeight { get; } = ReadUInt64(QueryOperationId.GetBlockHeight);
    public static IQuery<ulong> BlockGasLimit { get; } = ReadUInt64(QueryOperationId.GetBlockGasLimit);
    public static IQuery<ulong> ChainId { get; } = ReadUInt64(QueryOperationId.GetChainId);

    public static IQuery<UInt256> BlockGasPrice { get; } = ReadUInt256(QueryOperationId.GetBlockGasPrice);
    public static IQuery<UInt256> BlockBaseFee { get; } = ReadUInt256(QueryOperationId.GetBlockBaseFee);
    public static IQuery<UInt256> RemainingGas { get; } = ReadUInt256(QueryOperationId.GetRemainingGas);

    public static IQuery<DateTimeOffset> BlockTimestamp { get; } = new Operation<DateTimeOffset>(
        QueryOperationId.GetBlockTimestamp,
        sizeof(long),
        static data => DateTimeOffset.FromUnixTimeSeconds(BinaryPrimitives.ReadInt64BigEndian(data))
    );

    private static Operation<ulong> ReadUInt64(QueryOperationId operationId)
        => new Operation<ulong>(operationId, sizeof(ulong), BinaryPrimitives.ReadUInt64BigEndian);

    private static Operation<UInt256> ReadUInt256(QueryOperationId operationId)
        => new Operation<UInt256>(operationId, 32, BinaryPrimitives.ReadUInt256BigEndian);

    private sealed class Operation<T>(
        QueryOperationId operationId,
        int resultLength,
        Func<ReadOnlySpan<byte>, T> decode
    ) : IQueryOperation, IQuery<T>
    {
        public QueryOperationId OperationId { get; } = operationId;
        public UInt256 EthValue => 0;

        public int GetCallDataLength(QueryEncodingContext context)
            => 1;

        public void Encode(Span<byte> buffer, QueryEncodingContext context)
            => buffer[0] = (byte) OperationId;

        public int ParseResultLength(ReadOnlySpan<byte> resultData)
            => resultLength;

        T IQuery<T>.ReadResultFrom(params ReadOnlySpan<ReadOnlyMemory<byte>> queryResults)
            => decode(queryResults[0].Span);
    }
}
