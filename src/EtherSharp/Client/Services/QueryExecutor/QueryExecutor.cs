using EtherSharp.Client.Services.FlashCall;
using EtherSharp.Common.Exceptions;
using EtherSharp.Query;
using EtherSharp.RPC.Transport;
using EtherSharp.Tx;
using System.Buffers;

namespace EtherSharp.Client.Services.QueryExecutor;

internal sealed class QueryExecutor(FlashCallExecutor flashCallExecutor)
{
    private readonly FlashCallExecutor _flashCallExecutor = flashCallExecutor;

    public async Task<TQuery> ExecuteQueryAsync<TQuery>(
        IQuery<TQuery> query,
        ulong? gasLimit,
        CallOptions options,
        RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        if(query.OperationCount == 0)
        {
            return query.ReadResultFrom([]);
        }

        var plan = new QueryPlan(query.OperationCount, options.StateOverrides);
        plan.Add(query);

        bool usesStateOverrides = _flashCallExecutor is StateOverrideFlashCallExecutor;
        var encodingContext = new QueryEncodingContext(usesStateOverrides);

        int payloadLength = IQuerier.Functions.Query.GetPayloadLength(plan.Queries, plan.FlashCodes, encodingContext);
        byte[] payloadBytes = ArrayPool<byte>.Shared.Rent(payloadLength);

        try
        {
            var payload = payloadBytes.AsSpan(0, payloadLength);
            payload.Clear();
            IQuerier.Functions.Query.Encode(payload, plan.Queries, plan.FlashCodes, encodingContext);

            var runtime = plan.CreateRuntime(usesStateOverrides);

            var callResult = await _flashCallExecutor.ExecuteAsync(
                runtime,
                IFlashCall.ForRawFlashCall(plan.EthValue, payloadBytes.AsMemory(0, payloadLength)),
                gasLimit,
                options with { StateOverrides = plan.StateOverrides },
                requestOptions,
                cancellationToken
            );

            return callResult.Success
                ? plan.ReadResult(query, callResult.Data)
                : throw CallRevertedException.Parse(null, callResult.Data.Span);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(payloadBytes);
        }
    }
}
