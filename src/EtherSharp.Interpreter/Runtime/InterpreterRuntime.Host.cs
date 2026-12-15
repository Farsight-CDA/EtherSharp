using EtherSharp.Interpreter.Forking;

namespace EtherSharp.Interpreter.Runtime;

internal sealed partial class InterpreterRuntime : IInterpreterHost
{
    private long _interruptionCount;

    public long InterruptionCount => Interlocked.Read(ref _interruptionCount);

    internal InterpreterStateFork Fork { get; }
    internal InterpreterStateFork.RunParticipant.Lane? Participant { get; set; }

    public ValueTask<T1> GetAsync<T1>(HostRequest<T1> request)
        => GetAsync(request, []);

    private ValueTask<T1> GetAsync<T1>(
        HostRequest<T1> request,
        ReadOnlySpan<HostRequest> optionalRequests
    ) => AwaitCachedAsync(request, EnsureCachedAsync([request], optionalRequests));

    private async ValueTask<T1> AwaitCachedAsync<T1>(HostRequest<T1> request, ValueTask pending)
    {
        await pending;
        return Fork.GetCached(request);
    }

    public ValueTask<(T1 First, T2 Second)> GetAsync<T1, T2>(
        HostRequest<T1> first,
        HostRequest<T2> second
    ) => GetAsync(first, second, default);

    internal async ValueTask<(T1 First, T2 Second)> GetAsync<T1, T2>(
        HostRequest<T1>? first,
        HostRequest<T2>? second,
        (T1 First, T2 Second) resolved
    )
    {
        await EnsureCachedAsync([first, second]);
        return (Fork.GetCached(first, resolved.First), Fork.GetCached(second, resolved.Second));
    }

    public ValueTask<(T1 First, T2 Second, T3 Third)> GetAsync<T1, T2, T3>(
        HostRequest<T1> first,
        HostRequest<T2> second,
        HostRequest<T3> third
    ) => GetAsync(first, second, third, default);

    internal async ValueTask<(T1 First, T2 Second, T3 Third)> GetAsync<T1, T2, T3>(
        HostRequest<T1>? first,
        HostRequest<T2>? second,
        HostRequest<T3>? third,
        (T1 First, T2 Second, T3 Third) resolved
    )
    {
        await EnsureCachedAsync([first, second, third]);
        return (
            Fork.GetCached(first, resolved.First),
            Fork.GetCached(second, resolved.Second),
            Fork.GetCached(third, resolved.Third)
        );
    }

    public ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> GetAsync<T1, T2, T3, T4>(
        HostRequest<T1> first,
        HostRequest<T2> second,
        HostRequest<T3> third,
        HostRequest<T4> fourth
    ) => GetAsync(first, second, third, fourth, default);

    internal async ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> GetAsync<T1, T2, T3, T4>(
        HostRequest<T1>? first,
        HostRequest<T2>? second,
        HostRequest<T3>? third,
        HostRequest<T4>? fourth,
        (T1 First, T2 Second, T3 Third, T4 Fourth) resolved
    )
    {
        await EnsureCachedAsync([first, second, third, fourth]);
        return (
            Fork.GetCached(first, resolved.First),
            Fork.GetCached(second, resolved.Second),
            Fork.GetCached(third, resolved.Third),
            Fork.GetCached(fourth, resolved.Fourth)
        );
    }

    private ValueTask EnsureCachedAsync(
        ReadOnlySpan<HostRequest?> requests,
        ReadOnlySpan<HostRequest> optionalRequests = default
    )
    {
        var pending = Fork.EnsureCachedAsync(this, requests, optionalRequests);
        return pending.IsCompleted ? pending : AwaitInterruptionAsync(pending);
    }

    private async ValueTask AwaitInterruptionAsync(ValueTask pending)
    {
        try
        {
            await pending;
        }
        finally
        {
            Interlocked.Increment(ref _interruptionCount);
        }
    }
}
