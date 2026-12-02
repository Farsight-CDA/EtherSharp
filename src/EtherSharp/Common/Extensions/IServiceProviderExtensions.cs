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

    internal static ObservableUpDownCounter<T>? CreateOTELObservableUpDownCounter<T>(this IServiceProvider provider,
        string name, Func<T> observeValue,
        string? unit = null, string? description = null, TagList tags = default)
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
        return meterFactory.Create(Diagnostics.METER_NAME)
            .CreateObservableUpDownCounter(
                $"{INSTRUMENT_NAME_PREFIX}{name}",
                () => new Measurement<T>(observeValue(), mergedTags),
                unit,
                description
            );
    }

    extension(IServiceProvider provider)
    {
        internal ObservableUpDownCounter<T>? CreateOTELObservableUpDownCounter<T>(
            string name, Func<IEnumerable<Measurement<T>>> observeValues,
            string? unit = null, string? description = null, TagList tags = default
        )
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
            return meterFactory.Create(Diagnostics.METER_NAME)
                .CreateObservableUpDownCounter(
                    $"{INSTRUMENT_NAME_PREFIX}{name}",
                    () => observeValues().Select(x => new Measurement<T>(x.Value, MergeTags(mergedTags, new TagList(x.Tags)))),
                    unit,
                    description
                );
        }
    }

    internal static ObservableGauge<T>? CreateOTELObservableGauge<T>(this IServiceProvider provider,
        string name, Func<T> observeValue, string? unit = null, string? description = null, TagList tags = default)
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
        return meterFactory.Create(Diagnostics.METER_NAME)
            .CreateObservableGauge(
                $"{INSTRUMENT_NAME_PREFIX}{name}",
                () => new Measurement<T>(observeValue(), mergedTags),
                unit,
                description
            );
    }
}
