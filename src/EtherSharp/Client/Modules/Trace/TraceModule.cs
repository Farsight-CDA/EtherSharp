using EtherSharp.RPC.Modules.Trace;
using EtherSharp.RPC.Modules.Trace.Types;
using EtherSharp.RPC.Transport;
using EtherSharp.Types;

namespace EtherSharp.Client.Modules.Trace;

internal sealed class TraceModule(ITraceRpcModule traceRpcModule) : ITraceModule
{
    private const TraceTypes TRACE_TYPES = TraceTypes.Trace;

    private readonly ITraceRpcModule _traceRpcModule = traceRpcModule;

    public async Task<CallTrace?> TraceTransactionCallsAsync(
        Bytes32 transactionHash, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var result = await _traceRpcModule.ReplayTransactionAsync(
            transactionHash, TRACE_TYPES, requestOptions, cancellationToken);
        return BuildCallTrace(result);
    }

    private static CallTrace? BuildCallTrace(TransactionTraceResult? result)
    {
        if(result is null)
        {
            return null;
        }

        if(result.Trace is null || result.Trace.Length == 0)
        {
            throw new InvalidOperationException("No traces returned for transaction");
        }

        var root = result.Trace.FirstOrDefault(x => x.TraceAddress.Length == 0) ?? result.Trace[0];
        return ConvertToCallTrace(root, result.Trace);
    }

    private static CallTrace ConvertToCallTrace(TransactionTrace trace, TransactionTrace[] allTraces)
    {
        var children = allTraces
            .Where(x => x.TraceAddress.Length == trace.TraceAddress.Length + 1 &&
                x.TraceAddress.AsSpan(0, trace.TraceAddress.Length).SequenceEqual(trace.TraceAddress))
            .OrderBy(x => x.TraceAddress[^1])
            .Select(x => ConvertToCallTrace(x, allTraces))
            .ToArray();

        var (type, isCreate) = trace.Type switch
        {
            TraceActionType.Create => (trace.Action.CreationMethod ?? CallType.Create, true),
            TraceActionType.Suicide => (CallType.SelfDestruct, false),
            _ => (trace.Action.CallType, false)
        };

        return new CallTrace(
            From: trace.Action.From,
            To: isCreate
                ? trace.Result?.Address ?? Address.Zero
                : trace.Action.To,
            Gas: trace.Action.Gas,
            GasUsed: trace.Result?.GasUsed ?? 0,
            Value: trace.Action.Value,
            Input: isCreate
                ? trace.Action.Init ?? []
                : trace.Action.Input,
            Output: isCreate
                ? trace.Result?.Code
                : trace.Result?.Output,
            Type: type,
            Calls: children.Length > 0
                ? children
                : null,
            Error: trace.Error
        );
    }

    public Task<TransactionTraceResult?> ReplayTransactionAsync(
        Bytes32 transactionHash, TraceTypes traceTypes, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken
    ) => _traceRpcModule.ReplayTransactionAsync(transactionHash, traceTypes, requestOptions, cancellationToken);
}
