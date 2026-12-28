using EtherSharp.Types;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace EtherSharp.ABI;

/// <summary>
/// Encodes ABI values in order. Write static tuple fields inline.
/// </summary>
public partial interface IAbiEncoder
{
    /// <summary>
    /// Gets the size of the metadata in bytes.
    /// </summary>
    public int MetadataSize { get; }

    /// <summary>
    /// Gets the size of the payload in bytes.
    /// </summary>
    public int PayloadSize { get; }

    /// <summary>
    /// Attempts to write the encoded data to the output buffer.
    /// </summary>
    /// <param name="outputBuffer">The buffer to write to.</param>
    /// <returns>True if the write was successful; otherwise, false.</returns>
    internal bool TryWriteTo(Span<byte> outputBuffer);

    /// <summary>
    /// Encodes a boolean value.
    /// </summary>
    /// <param name="value">The boolean value to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder Bool(bool value);

    /// <summary>
    /// Encodes an Ethereum address.
    /// </summary>
    /// <param name="value">The address to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder Address(in Address value);

    /// <summary>
    /// Encodes a string value.
    /// </summary>
    /// <param name="value">The string to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder String(string value);

    /// <summary>
    /// Encodes a dynamic bytes value.
    /// </summary>
    /// <param name="value">The bytes to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder Bytes(ReadOnlyMemory<byte> value);

    /// <inheritdoc cref="AbiEncoder.Bytes(ImmutableArray{Byte})" />
    [OverloadResolutionPriority(1)]
    public IAbiEncoder Bytes(ImmutableArray<byte> value);

    /// <summary>
    /// Encodes a boolean array.
    /// </summary>
    /// <param name="values">The boolean values to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder BoolArray(params ReadOnlySpan<bool> values);

    /// <inheritdoc cref="AbiEncoder.BoolArray(ImmutableArray{Boolean})" />
    [OverloadResolutionPriority(1)]
    public IAbiEncoder BoolArray(ImmutableArray<bool> values);

    /// <summary>
    /// Encodes an address array.
    /// </summary>
    /// <param name="addresses">The addresses to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder AddressArray(params ReadOnlySpan<Address> addresses);

    /// <inheritdoc cref="AbiEncoder.AddressArray(ImmutableArray{Address})" />
    [OverloadResolutionPriority(1)]
    public IAbiEncoder AddressArray(ImmutableArray<Address> addresses);

    /// <summary>
    /// Encodes a string array.
    /// </summary>
    /// <param name="values">The strings to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder StringArray(params ReadOnlySpan<string> values);

    /// <summary>
    /// Encodes a dynamic bytes array.
    /// </summary>
    /// <param name="values">The bytes values to encode.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder BytesArray(params ReadOnlySpan<ReadOnlyMemory<byte>> values);

    /// <summary>
    /// Encodes an array of complex elements.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="values">The elements to encode.</param>
    /// <param name="func">An action that encodes each element.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder Array<T>(IEnumerable<T> values, Action<IAbiEncoder, T> func);

    /// <summary>
    /// Encodes a tuple containing at least one dynamic field.
    /// </summary>
    /// <param name="func">An action that encodes the tuple elements.</param>
    /// <returns>This encoder instance for method chaining.</returns>
    public IAbiEncoder DynamicTuple(Action<IAbiEncoder> func);
}
