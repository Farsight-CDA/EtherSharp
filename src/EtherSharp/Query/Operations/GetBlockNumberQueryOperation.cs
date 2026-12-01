using EtherSharp.Numerics;
using System.Buffers.Binary;

namespace EtherSharp.Query.Operations;

internal sealed class GetBlockNumberQueryOperation : IQueryOperation, IQuery<ulong>
{
    public static GetBlockNumberQueryOperation BlockNumber { get; } = new(QueryOperationId.GetBlockNumber);
    public static GetBlockNumberQueryOperation BlockHeight { get; } = new(QueryOperationId.GetBlockHeight);

    public QueryOperationId OperationId { get; }
    public UInt256 EthValue => 0;

    private GetBlockNumberQueryOperation(QueryOperationId operationId)
    {
        OperationId = operationId;
    }

    public int GetCallDataLength(QueryEncodingContext context)
        => 1;

    public void Encode(Span<byte> buffer, QueryEncodingContext context)
        => buffer[0] = (byte) OperationId;

    public int ParseResultLength(ReadOnlySpan<byte> resultData)
        => 8;

    ulong IQuery<ulong>.ReadResultFrom(params scoped ReadOnlySpan<ReadOnlyMemory<byte>> queryResults)
        => BinaryPrimitives.ReadUInt64BigEndian(queryResults[0].Span);
}
