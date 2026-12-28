using EtherSharp.ABI.Types.Base;
using EtherSharp.Types;
using System.Collections.Immutable;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents a dynamic array of fixed-size byte arrays.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class SizedBytesArray<TBytes> : DynamicType<ImmutableArray<TBytes>>
        where TBytes : struct, IFixedBytes<TBytes>
    {
        /// <inheritdoc />
        public override int PayloadSize => (32 * Value.Length) + 32;

        internal SizedBytesArray(ImmutableArray<TBytes> values)
            : base(values.IsDefault ? [] : values)
        {
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> metadata, Span<byte> payload, int payloadOffset)
        {
            WriteWord(metadata, (uint) payloadOffset);
            WriteWord(payload, (uint) Value.Length);

            EncodeValues<TBytes, SizedBytes<TBytes>>(Value.AsSpan(), payload);
        }

        /// <summary>
        /// Decodes an array of fixed-size byte arrays.
        /// </summary>
        public static TBytes[] Decode(ReadOnlyMemory<byte> bytes, int metaDataOffset)
        {
            var (data, length) = DecodeArrayPayload(bytes, metaDataOffset);
            return DecodeValues<TBytes, SizedBytes<TBytes>>(data.Span, length);
        }
    }
}
