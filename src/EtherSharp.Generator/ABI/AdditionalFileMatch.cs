namespace EtherSharp.Generator.ABI;

internal readonly struct AdditionalFileMatch(int count, string? content) : IEquatable<AdditionalFileMatch>
{
    public int Count { get; } = count;
    public string? Content { get; } = content;

    public bool Equals(AdditionalFileMatch other)
        => Count == other.Count && Content == other.Content;

    public override bool Equals(object? obj)
        => obj is AdditionalFileMatch other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Count, Content);
}
