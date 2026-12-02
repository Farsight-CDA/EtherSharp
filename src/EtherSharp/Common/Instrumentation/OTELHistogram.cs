using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace EtherSharp.Common.Instrumentation;

internal sealed record OTELHistogram<T>(Histogram<T> Histogram, TagList Tags)
    where T : struct
{
    public void Record(T value, TagList tags)
    {
        if(Tags.Count == 0)
        {
            Histogram.Record(value, tags);
        }
        else
        {
            var merged = Tags;
            foreach(var tag in tags)
            {
                merged.Add(tag);
            }

            Histogram.Record(value, merged);
        }
    }
}
