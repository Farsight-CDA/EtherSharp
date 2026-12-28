using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    internal static (ReadOnlyMemory<byte> Data, int Length) DecodeArrayPayload(ReadOnlyMemory<byte> bytes, int metadataOffset)
    {
        if(metadataOffset < 0 || metadataOffset > bytes.Length - 32)
        {
            throw new ArgumentException("ABI array metadata is outside the payload.", nameof(bytes));
        }

        uint encodedPayloadOffset = BinaryPrimitives.ReadUInt32BigEndian(bytes.Span[(metadataOffset + 28)..(metadataOffset + 32)]);
        if(encodedPayloadOffset > Int32.MaxValue || (int) encodedPayloadOffset > bytes.Length - 32)
        {
            throw new ArgumentException("ABI array payload is outside the encoded data.", nameof(bytes));
        }

        int payloadOffset = (int) encodedPayloadOffset;
        uint encodedLength = BinaryPrimitives.ReadUInt32BigEndian(bytes.Span[(payloadOffset + 28)..(payloadOffset + 32)]);
        var data = bytes[(payloadOffset + 32)..];

        return encodedLength <= data.Length / 32
            ? (data, (int) encodedLength)
            : throw new ArgumentException("ABI array length exceeds the available payload.", nameof(bytes));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EncodeValues<T, TCodec>(ReadOnlySpan<T> values, Span<byte> payload)
        where TCodec : IFixedCodec<T>
    {
        for(int i = 0; i < values.Length; i++)
        {
            var slot = payload.Slice(32 + (i * 32), 32);
            TCodec.EncodeInto(in values[i], slot);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static T[] DecodeValues<T, TCodec>(ReadOnlySpan<byte> words, int length)
        where TCodec : IFixedCodec<T>
    {
        var result = new T[length];
        for(int i = 0; i < length; i++)
        {
            result[i] = TCodec.Decode(words.Slice(i * 32, 32));
        }

        return result;
    }

    /// <summary>
    /// Represents a dynamic ABI array.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Array : DynamicType<IAbiEncoder>
    {
        /// <inheritdoc />
        public override int PayloadSize => Value.MetadataSize + Value.PayloadSize + 32;

        private readonly uint _length;

        internal Array(IAbiEncoder value, uint length) : base(value)
        {
            _length = length;
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> metadata, Span<byte> payload, int payloadOffset)
        {
            WriteWord(metadata, (uint) payloadOffset);
            WriteWord(payload, _length);

            Value.WriteTo(payload[32..]);
        }

        /// <summary>
        /// Decodes an ABI array using the supplied element decoder.
        /// </summary>
        public static T[] Decode<T>(ReadOnlyMemory<byte> bytes, int metaDataOffset, Func<IAbiDecoder, T> decoder)
        {
            var (payload, arrayLength) = DecodeArrayPayload(bytes, metaDataOffset);
            var output = new T[arrayLength];

            var innerDecoder = new AbiDecoder(payload);

            for(int i = 0; i < arrayLength; i++)
            {
                output[i] = decoder.Invoke(innerDecoder);
            }

            return output;
        }
    }
}
