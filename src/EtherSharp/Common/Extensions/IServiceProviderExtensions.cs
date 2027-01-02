using EtherSharp.Common.Instrumentation;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace EtherSharp.Common.Extensions;

internal static class IServiceProviderExtensions
{
    private const string INSTRUMENT_NAME_PREFIX = "ethersharp.";

    private static TagList MergeTags(TagList list1, TagList list2)
    {
        if(list1.Count == 0)
        {
            return list2;
        }

        if(list2.Count == 0)
        {
            return list1;
        }

        //
        var merged = list1;
        foreach(var tag in list2)
        {
            merged.Add(tag);
        }

        return merged;
    }

    internal static OTELCounter<T>? CreateOTELCounter<T>(this IServiceProvider provider,
        string name, string? unit = null, string? description = null, TagList tags = default)
        where T : struct
    {
        var options = provider.GetService<InstrumentationOptions>();
        var meterFactory = provider.GetService<IMeterFactory>();

        if(options is null || meterFactory is null)
        {
            return null;
        }

        //
        var mergedTags = MergeTags(options.Tags, tags);
        var counter = meterFactory.Create(Diagnostics.METER_NAME)
            .CreateCounter<T>($"{INSTRUMENT_NAME_PREFIX}{name}", unit, description);
        return new OTELCounter<T>(counter, mergedTags);
    }

    internal static OTELUpDownCounter<T>? CreateOTELUpDownCounter<T>(this IServiceProvider provider,
        string name, string? unit = null, string? description = null, TagList tags = default)
        where T : struct
    {
        var options = provider.GetService<InstrumentationOptions>();
        var meterFactory = provider.GetService<IMeterFactory>();

        if(options is null || meterFactory is null)
        {
            return null;
        }

        //
        var mergedTags = MergeTags(options.Tags, tags);
        var counter = meterFactory.Create(Diagnostics.METER_NAME)
            .CreateUpDownCounter<T>($"{INSTRUMENT_NAME_PREFIX}{name}", unit, description);
        return new OTELUpDownCounter<T>(counter, mergedTags);
    }

    internal static OTELHistogram<T>? CreateOTELHistogram<T>(this IServiceProvider provider,
        string name, IReadOnlyList<T> bucketBoundaries, string? unit = null, string? description = null, TagList tags = default)
        where T : struct
    {
        var options = provider.GetService<InstrumentationOptions>();
        var meterFactory = provider.GetService<IMeterFactory>();

        if(options is null || meterFactory is null)
        {
            return null;
        }

        var mergedTags = MergeTags(options.Tags, tags);
        var histogram = meterFactory.Create(Diagnostics.METER_NAME).CreateHistogram(
            $"{INSTRUMENT_NAME_PREFIX}{name}",
            unit,
            description,
            tags: null,
            advice: new InstrumentAdvice<T> { HistogramBucketBoundaries = bucketBoundaries }
        );
        return new OTELHistogram<T>(histogram, mergedTags);
    }

    internal static IDisposable? ObserveSubscriptions(this IServiceProvider provider, Func<IEnumerable<Measurement<int>>> observe)
    {
        var options = provider.GetService<InstrumentationOptions>();
        return options is null
            ? null
            : WebSocketMetrics.Subscriptions.Register(() =>
                observe().Select(x => new Measurement<int>(x.Value, MergeTags(options.Tags, new TagList(x.Tags))))
            );
    }

    internal static IDisposable? ObserveWebSocketConnection(this IServiceProvider provider, Func<int> observe, TagList tags)
    {
        var options = provider.GetService<InstrumentationOptions>();
        if(options is null)
        {
            return null;
        }

        var mergedTags = MergeTags(options.Tags, tags);
        return WebSocketMetrics.Connections.Register(() => new Measurement<int>(observe(), mergedTags));
    }
}
