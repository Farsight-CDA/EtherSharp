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

        byte[] payloadBytes = IQuerier.Functions.Query.Encode(
            plan.Queries,
            plan.FlashCodes,
            encodingContext,
            out int payloadSize,
            out var ethValue
        );

        try
        {
            var runtime = plan.CreateRuntime(usesStateOverrides);

            var callResult = await _flashCallExecutor.ExecuteAsync(
                runtime,
                IFlashCall.ForRawFlashCall(ethValue, payloadBytes.AsMemory(0, payloadSize)),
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
