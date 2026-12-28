namespace EtherSharp.ABI.Types.Base;

internal interface IFixedCodec<T> : IPackedEncodeType
{
    /// <summary>
    /// Writes a complete ABI word.
    /// </summary>
    static abstract void EncodeInto(in T value, Span<byte> buffer);

    /// <summary>
    /// Writes the packed representation.
    /// </summary>
    static abstract void EncodeIntoPacked(in T value, Span<byte> buffer);

    /// <summary>
    /// Decodes a complete ABI word.
    /// </summary>
    static abstract T Decode(ReadOnlySpan<byte> bytes);
}
