using EtherSharp.Numerics;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Query.Operations;

internal sealed class CallAndMeasureGasQueryOperation<T>(IContractCall<T> txInput, ulong? gasLimit) : IQueryOperation, IQuery<(CallResult<T>, ulong)>
{
    private readonly IContractCall<T> _txInput = txInput;
    private readonly ulong? _gasLimit = gasLimit;
    private readonly Func<ReadOnlyMemory<byte>, T> _readResultFrom = txInput.ReadResultFrom;

    public QueryOperationId OperationId => CallQueryEncoding.GetCallOperationId(_gasLimit, measureGas: true);
    public UInt256 EthValue => _txInput.Value;

    public int GetCallDataLength(QueryEncodingContext context)
        => CallQueryEncoding.GetCallLength(_txInput.Data.Length, _gasLimit);

    public void Encode(Span<byte> buffer, QueryEncodingContext context)
        => _txInput.Data.Span.CopyTo(CallQueryEncoding.EncodeCall(
            _txInput.To,
            EthValue,
            _txInput.Data.Length,
            buffer,
            _gasLimit,
            measureGas: true
        ));

    public int ParseResultLength(ReadOnlySpan<byte> resultData)
        => CallQueryEncoding.ParseResultLength(resultData) + sizeof(ulong);

    (CallResult<T>, ulong) IQuery<(CallResult<T>, ulong)>.ReadResultFrom(params ReadOnlySpan<ReadOnlyMemory<byte>> queryResults)
    {
        var queryResult = queryResults[0];
        bool success = queryResult.Span[0] == 0x01;
        ulong gasUsed = BinaryPrimitives.ReadUInt64BigEndian(queryResult.Span[4..12]);

        var result = success switch
        {
            true => CallResult<T>.ParseSuccessFrom(queryResult[12..], _txInput.To, _readResultFrom),
            false => new CallResult<T>.Reverted(_txInput.To, queryResult[12..])
        };

        return (result, gasUsed);
    }
}
