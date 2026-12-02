using EtherSharp.Common.Extensions;
using EtherSharp.Common.Instrumentation;
using System.Diagnostics;

namespace EtherSharp.RPC.Transport;

internal sealed class RpcRequestMetrics
{
    private static readonly double[] _durationBuckets = [0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 20, 30, 60];

    private readonly OTELCounter<long>? _counter;
    private readonly OTELHistogram<double>? _duration;

    public RpcRequestMetrics(IServiceProvider provider, TagList additionalTags = default)
    {
        _counter = provider.CreateOTELCounter<long>("evm_rpc_requests", tags: additionalTags);
        _duration = provider.CreateOTELHistogram("evm_rpc_request_duration", _durationBuckets, unit: "s", tags: additionalTags);
        if(_counter is null)
        {
            return;
        }

        _counter.Add(0, CreateTags(RpcRequestStatus.Success));
        _counter.Add(0, CreateTags(RpcRequestStatus.Failure));
    }

    // The start is a Stopwatch timestamp taken when the transport began sending the request
    public void Add(string method, RpcRequestStatus status, long startTimestamp)
    {
        if(_counter is not { } counter || _duration is not { } duration)
        {
            return;
        }

        var tags = CreateTags(status, method);
        counter.Add(1, tags);
        duration.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, tags);
    }

    private static TagList CreateTags(RpcRequestStatus status, string? method = null)
    {
        TagList tags =
        [
            new KeyValuePair<string, object?>("status", status switch
            {
                RpcRequestStatus.Success => "success",
                RpcRequestStatus.Failure => "failure",
                _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
            })
        ];
        if(method is not null)
        {
            tags.Add("method", method);
        }

        return tags;
    }
}
