using EtherSharp.ABI.Types;
using EtherSharp.ABI.Types.Base;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EtherSharp.ABI;

/// <summary>
/// Builds standard (non-packed) Ethereum ABI-encoded payloads.
/// </summary>
/// <remarks>
/// Mutable array and byte-sequence inputs are copied when added to the encoder.
/// Subsequent changes to the input buffers do not affect the encoded payload.
/// Immutable-array overloads reuse their input storage without copying.
/// </remarks>
public partial class AbiEncoder : IAbiEncoder
{
    private readonly union AbiEncodingEntry(IFixedType, IDynamicType);

    private readonly List<AbiEncodingEntry> _entries = [];

    private int _payloadSize;
    private int _metadataSize;

    /// <summary>
    /// Gets the total encoded size in bytes.
    /// </summary>
    public int Size => _payloadSize + _metadataSize;
    int IAbiEncoder.MetadataSize => _metadataSize;
    int IAbiEncoder.PayloadSize => _payloadSize;

    private AbiEncoder AddElement(AbiEncodingEntry item)
    {
        if(item is IDynamicType dyn)
        {
            _payloadSize += dyn.PayloadSize;
            _metadataSize += 32;
        }
        else if(item is IFixedType fix)
        {
            _metadataSize += fix.Size;
        }

        _entries.Add(item);
        return this;
    }

    /// <summary>
    /// Encodes a boolean value.
    /// </summary>
    /// <param name="value">Boolean to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder Bool(bool value)
        => AddElement(value
            ? AbiTypes.Bool.True
            : AbiTypes.Bool.False
        );

    /// <summary>
    /// Encodes an Ethereum address.
    /// </summary>
    /// <param name="value">Address to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder Address(in Address value)
        => AddElement(new AbiTypes.Address(in value));

    /// <summary>
    /// Encodes a UTF-8 string as a dynamic ABI value.
    /// </summary>
    /// <param name="value">String to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder String(string value)
        => AddElement(new AbiTypes.String(value));

    /// <summary>
    /// Encodes a dynamic byte sequence.
    /// </summary>
    /// <param name="arr">Bytes to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder Bytes(ReadOnlyMemory<byte> arr)
        => AddElement(new AbiTypes.Bytes(ImmutableArray.Create(arr.Span)));

    /// <summary>
    /// Encodes immutable bytes without copying their content. A default array is treated as empty.
    /// </summary>
    /// <param name="arr">Bytes to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    [OverloadResolutionPriority(1)]
    public AbiEncoder Bytes(ImmutableArray<byte> arr)
        => AddElement(new AbiTypes.Bytes(arr));

    /// <summary>
    /// Encodes a dynamic array of booleans.
    /// </summary>
    /// <param name="values">Values to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder BoolArray(params ReadOnlySpan<bool> values)
        => AddElement(new AbiTypes.BoolArray(ImmutableArray.Create(values)));

    /// <summary>
    /// Encodes immutable booleans without copying. A default array is treated as empty.
    /// </summary>
    /// <param name="values">Values to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    [OverloadResolutionPriority(1)]
    public AbiEncoder BoolArray(ImmutableArray<bool> values)
        => AddElement(new AbiTypes.BoolArray(values));

    /// <summary>
    /// Encodes a dynamic array of addresses.
    /// </summary>
    /// <param name="addresses">Addresses to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder AddressArray(params ReadOnlySpan<Address> addresses)
        => AddElement(new AbiTypes.AddressArray(ImmutableArray.Create(addresses)));

    /// <summary>
    /// Encodes immutable addresses without copying. A default array is treated as empty.
    /// </summary>
    /// <param name="addresses">Addresses to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    [OverloadResolutionPriority(1)]
    public AbiEncoder AddressArray(ImmutableArray<Address> addresses)
        => AddElement(new AbiTypes.AddressArray(addresses));

    /// <summary>
    /// Encodes a dynamic array of strings.
    /// </summary>
    /// <param name="value">Strings to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder StringArray(params ReadOnlySpan<string> value)
    {
        var encoded = new AbiTypes.String[value.Length];
        for(int i = 0; i < value.Length; i++)
        {
            encoded[i] = new AbiTypes.String(value[i]);
        }

        return AddElement(new AbiTypes.DynamicTypeArray<AbiTypes.String>(ImmutableCollectionsMarshal.AsImmutableArray(encoded)));
    }

    /// <summary>
    /// Encodes a dynamic array of dynamic byte sequences.
    /// </summary>
    /// <param name="value">Byte sequences to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder BytesArray(params ReadOnlySpan<ReadOnlyMemory<byte>> value)
    {
        var encoded = new AbiTypes.Bytes[value.Length];
        for(int i = 0; i < value.Length; i++)
        {
            encoded[i] = new AbiTypes.Bytes(ImmutableArray.Create(value[i].Span));
        }

        return AddElement(new AbiTypes.DynamicTypeArray<AbiTypes.Bytes>(ImmutableCollectionsMarshal.AsImmutableArray(encoded)));
    }

    /// <summary>
    /// Encodes a dynamic array by encoding each element with the provided callback.
    /// </summary>
    /// <typeparam name="T">Input element type.</typeparam>
    /// <param name="values">Elements to encode.</param>
    /// <param name="func">Callback that writes one element into an element encoder.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder Array<T>(IEnumerable<T> values, Action<IAbiEncoder, T> func)
    {
        var encoder = new AbiEncoder();
        uint elementCount = 0;

        foreach(var value in values)
        {
            func(encoder, value);
            elementCount++;
        }

        return AddElement(new AbiTypes.Array(encoder, elementCount));
    }

    /// <summary>
    /// Encodes a tuple containing at least one dynamic field. Write static tuple fields directly on this encoder.
    /// </summary>
    /// <param name="func">Callback that writes tuple fields.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder DynamicTuple(Action<IAbiEncoder> func)
    {
        var encoder = new AbiEncoder();
        func(encoder);
        return AddElement(new AbiTypes.DynamicTuple(encoder));
    }

    IAbiEncoder IAbiEncoder.DynamicTuple(Action<IAbiEncoder> func)
        => DynamicTuple(func);

    IAbiEncoder IAbiEncoder.Bool(bool value)
        => Bool(value);

    IAbiEncoder IAbiEncoder.Address(in Address value)
        => Address(in value);

    IAbiEncoder IAbiEncoder.String(string value)
        => String(value);

    IAbiEncoder IAbiEncoder.Bytes(ReadOnlyMemory<byte> arr)
        => Bytes(arr);

    IAbiEncoder IAbiEncoder.Bytes(ImmutableArray<byte> value)
        => Bytes(value);

    IAbiEncoder IAbiEncoder.BoolArray(params ReadOnlySpan<bool> values)
        => BoolArray(values);

    IAbiEncoder IAbiEncoder.BoolArray(ImmutableArray<bool> values)
        => BoolArray(values);

    IAbiEncoder IAbiEncoder.AddressArray(params ReadOnlySpan<Address> addresses)
        => AddressArray(addresses);

    IAbiEncoder IAbiEncoder.AddressArray(ImmutableArray<Address> addresses)
        => AddressArray(addresses);

    IAbiEncoder IAbiEncoder.StringArray(params ReadOnlySpan<string> values)
        => StringArray(values);

    IAbiEncoder IAbiEncoder.BytesArray(params ReadOnlySpan<ReadOnlyMemory<byte>> values)
        => BytesArray(values);

    IAbiEncoder IAbiEncoder.Array<T>(IEnumerable<T> values, Action<IAbiEncoder, T> func)
        => Array(values, func);

    /// <summary>
    /// Encodes an array of numeric values with the given signedness and bit width.
    /// </summary>
    /// <typeparam name="TNumber">CLR number type matching the requested ABI width.</typeparam>
    /// <param name="isUnsigned"><see langword="true"/> for uintN[], <see langword="false"/> for intN[].</param>
    /// <param name="bitLength">ABI bit width (8..256 in steps of 8).</param>
    /// <param name="numbers">Values to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    public AbiEncoder NumberArray<TNumber>(bool isUnsigned, int bitLength, params TNumber[] numbers)
        => NumberArray(isUnsigned, bitLength, ImmutableArray.CreateRange(numbers));

    /// <summary>
    /// Encodes immutable numeric values without copying. A default array is treated as empty.
    /// </summary>
    /// <typeparam name="TNumber">CLR number type matching the requested ABI width.</typeparam>
    /// <param name="isUnsigned">Whether to encode uintN[] rather than intN[].</param>
    /// <param name="bitLength">ABI bit width (8..256 in steps of 8).</param>
    /// <param name="numbers">Values to encode.</param>
    /// <returns>This encoder instance for fluent chaining.</returns>
    // Prefer this overload over treating an immutable array as one expanded params element.
    [OverloadResolutionPriority(1)]
    public AbiEncoder NumberArray<TNumber>(bool isUnsigned, int bitLength, ImmutableArray<TNumber> numbers)
        => bitLength % 8 != 0 || bitLength < 8 || bitLength > 256
            ? throw new ArgumentException("Invalid bitLength", nameof(bitLength))
            : AddElement(bitLength switch
            {
                8 => isUnsigned
                    ? new AbiTypes.SizedNumberArray<byte>(CastImmutableNumbers<TNumber, byte>(numbers, bitLength), bitLength)
                    : new AbiTypes.SizedNumberArray<sbyte>(CastImmutableNumbers<TNumber, sbyte>(numbers, bitLength), bitLength),
                16 => isUnsigned
                    ? new AbiTypes.SizedNumberArray<ushort>(CastImmutableNumbers<TNumber, ushort>(numbers, bitLength), bitLength)
                    : new AbiTypes.SizedNumberArray<short>(CastImmutableNumbers<TNumber, short>(numbers, bitLength), bitLength),
                > 16 and <= 32 => isUnsigned
                    ? new AbiTypes.SizedNumberArray<uint>(CastImmutableNumbers<TNumber, uint>(numbers, bitLength), bitLength)
                    : new AbiTypes.SizedNumberArray<int>(CastImmutableNumbers<TNumber, int>(numbers, bitLength), bitLength),
                > 32 and <= 64 => isUnsigned
                    ? new AbiTypes.SizedNumberArray<ulong>(CastImmutableNumbers<TNumber, ulong>(numbers, bitLength), bitLength)
                    : new AbiTypes.SizedNumberArray<long>(CastImmutableNumbers<TNumber, long>(numbers, bitLength), bitLength),
                > 64 and <= 256 => isUnsigned
                    ? new AbiTypes.UInt256Array(CastImmutableNumbers<TNumber, UInt256>(numbers, bitLength), bitLength)
                    : new AbiTypes.Int256Array(CastImmutableNumbers<TNumber, Int256>(numbers, bitLength), bitLength),
                _ => throw new NotSupportedException()
            });

    private static ImmutableArray<TExpected> CastImmutableNumbers<TNumber, TExpected>(
        ImmutableArray<TNumber> numbers, int bitLength
    ) => typeof(TNumber) == typeof(TExpected)
        ? Unsafe.As<ImmutableArray<TNumber>, ImmutableArray<TExpected>>(ref numbers)
        : throw new ArgumentException($"Unexpected number type for length {bitLength}, expected {typeof(TExpected)}");

    /// <summary>
    /// Writes the entire ABI payload, including padding, into the first <see cref="Size"/> bytes of the buffer.
    /// </summary>
    /// <param name="outputBuffer">Destination buffer. Its initial contents do not affect the encoding.</param>
    /// <returns><see langword="false"/> if the buffer is too small, leaving it unchanged; otherwise, <see langword="true"/>.</returns>
    public bool TryWriteTo(Span<byte> outputBuffer)
    {
        if(outputBuffer.Length < Size)
        {
            return false;
        }

        int metaDataOffset = 0;
        int payloadOffset = _metadataSize;

        foreach(var entry in _entries)
        {
            switch(entry)
            {
                case IDynamicType dynEncType:
                    dynEncType.Encode(
                        outputBuffer.Slice(
                            metaDataOffset,
                            32),
                        outputBuffer.Slice(
                            payloadOffset,
                            dynEncType.PayloadSize),
                        payloadOffset
                    );
                    metaDataOffset += 32;
                    payloadOffset += dynEncType.PayloadSize;
                    break;
                case IFixedType fixEncType:
                    fixEncType.Encode(
                        outputBuffer.Slice(
                            metaDataOffset,
                            fixEncType.Size
                        ));
                    metaDataOffset += fixEncType.Size;
                    break;
            }
        }

        return true;
    }

    /// <summary>
    /// Writes the entire ABI payload, including padding, into the first <see cref="Size"/> bytes of the buffer.
    /// </summary>
    /// <param name="outputBuffer">Destination buffer. Its initial contents do not affect the encoding.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="outputBuffer"/> is too small.</exception>
    public void WriteTo(Span<byte> outputBuffer)
    {
        if(!TryWriteTo(outputBuffer))
        {
            throw new ArgumentException("Output buffer too small", nameof(outputBuffer));
        }
    }

    /// <summary>
    /// Materializes the current encoded payload as a new byte array.
    /// </summary>
    /// <returns>The encoded ABI payload.</returns>
    public byte[] Build()
        => Build(default);

    /// <summary>
    /// Prepends the supplied bytes to the encoded payload.
    /// </summary>
    /// <param name="prefix">Bytes to copy before the payload, such as a function selector.</param>
    /// <returns>A new array containing the prefix followed by the ABI payload.</returns>
    public byte[] Build(ReadOnlySpan<byte> prefix)
    {
        byte[] buffer = new byte[checked(prefix.Length + Size)];
        prefix.CopyTo(buffer);
        WriteTo(buffer.AsSpan(prefix.Length));
        return buffer;
    }
}
