using EtherSharp.Numerics;
using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Query.Operations;

internal sealed class CallQueryOperation<T>(IContractCall<T> txInput, ulong? gasLimit) : IQueryOperation, IQuery<CallResult<T>>
{
    private readonly IContractCall<T> _txInput = txInput;
    private readonly ulong? _gasLimit = gasLimit;
    private readonly Func<ReadOnlyMemory<byte>, T> _readResultFrom = txInput.ReadResultFrom;

    public QueryOperationId OperationId => CallQueryEncoding.GetCallOperationId(_gasLimit, measureGas: false);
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
            measureGas: false
        ));

    public int ParseResultLength(ReadOnlySpan<byte> resultData)
        => CallQueryEncoding.ParseResultLength(resultData);

    CallResult<T> IQuery<CallResult<T>>.ReadResultFrom(params ReadOnlySpan<ReadOnlyMemory<byte>> queryResults)
    {
        var (success, returnData) = CallQueryEncoding.ParseResult(queryResults[0]);

        return success switch
        {
            true => CallResult<T>.ParseSuccessFrom(returnData, _txInput.To, _readResultFrom),
            false => new CallResult<T>.Reverted(_txInput.To, returnData)
        };
    }
}
