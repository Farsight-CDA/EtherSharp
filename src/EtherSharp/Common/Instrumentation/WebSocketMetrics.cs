using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace EtherSharp.Common.Instrumentation;

// All clients share the same two instruments. Only live sources register callbacks.
internal static class WebSocketMetrics
{
    private static readonly Meter _meter = new Meter(Diagnostics.METER_NAME);

    public static Observers<Measurement<int>> Connections { get; } = new Observers<Measurement<int>>();
    public static Observers<IEnumerable<Measurement<int>>> Subscriptions { get; } = new Observers<IEnumerable<Measurement<int>>>();

    static WebSocketMetrics()
    {
        _ = _meter.CreateObservableGauge<int>("ethersharp.wss_connection_up", Connections.Observe);
        _ = _meter.CreateObservableUpDownCounter<int>("ethersharp.wss_subscriptions", static () => Subscriptions.Observe().SelectMany(static x => x));
    }

    internal sealed class Observers<T>
    {
        private readonly ConcurrentDictionary<Registration, Func<T>> _sources = [];

        public IDisposable Register(Func<T> observe)
        {
            var registration = new Registration(this);
            _sources[registration] = observe;
            return registration;
        }

        public IEnumerable<T> Observe()
            => _sources.Select(static entry => entry.Value());

        private sealed class Registration(Observers<T> owner) : IDisposable
        {
            public void Dispose()
                => _ = owner._sources.TryRemove(this, out _);
        }
    }
}
