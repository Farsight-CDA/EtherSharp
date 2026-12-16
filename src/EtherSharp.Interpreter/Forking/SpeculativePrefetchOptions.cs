namespace EtherSharp.Interpreter.Forking;

/// <summary>Bounds synchronous lookahead at each interpreter suspension.</summary>
public sealed record SpeculativePrefetchOptions
{
    /// <summary>Looks ahead up to 1,536 instructions and requests up to 32 additional reads.</summary>
    public static SpeculativePrefetchOptions Default { get; } = new();

    /// <summary>Disables interpreter lookahead without changing provider-side prefetching.</summary>
    public static SpeculativePrefetchOptions Disabled { get; } = new() { MaxInstructions = 0 };

    /// <summary>Maximum instructions to execute after a miss. Zero disables lookahead.</summary>
    public int MaxInstructions { get; init; } = 1536;

    /// <summary>Maximum distinct optional reads per miss, before cross-lane batching. Zero disables lookahead.</summary>
    public int MaxRequests { get; init; } = 32;

    internal bool IsEnabled => MaxInstructions > 0 && MaxRequests > 0;

    internal SpeculativePrefetchOptions Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxInstructions);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxRequests);
        return this;
    }
}
