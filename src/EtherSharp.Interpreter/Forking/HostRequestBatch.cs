namespace EtherSharp.Interpreter.Forking;

/// <summary>Groups required host reads followed by optional prefetch requests in one buffer.</summary>
public readonly record struct HostRequestBatch
{
    /// <summary>All requests in dispatch order.</summary>
    public ReadOnlyMemory<HostRequest> Requests { get; }

    /// <summary>The number of requests at the start of the batch that block execution.</summary>
    public int RequiredCount { get; }

    /// <summary>The total number of required and optional requests.</summary>
    public int Length => Requests.Length;

    /// <summary>Reads that suspended interpreters are waiting for.</summary>
    public ReadOnlyMemory<HostRequest> Required => Requests[..RequiredCount];

    /// <summary>Prefetch requests that the provider may skip.</summary>
    public ReadOnlyMemory<HostRequest> Optional => Requests[RequiredCount..];

    /// <summary>Creates a batch without copying the request buffer.</summary>
    /// <param name="requests">Required requests followed by optional requests.</param>
    /// <param name="requiredCount">The number of required requests.</param>
    public HostRequestBatch(ReadOnlyMemory<HostRequest> requests, int requiredCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(requiredCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(requiredCount, requests.Length);

        Requests = requests;
        RequiredCount = requiredCount;
    }

    /// <summary>Returns a view of the batch that preserves each request's original priority.</summary>
    public HostRequestBatch Slice(int start, int length)
        => new(Requests.Slice(start, length), Math.Clamp(RequiredCount - start, 0, length));
}
