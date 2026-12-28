using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI unsigned 64-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class ULong : FixedType<ulong>, IFixedCodec<ulong>
    {
        /// <inheritdoc />
        public int PackedSize { get; }

        internal ULong(ulong value, int byteLength) : base(value)
        {
            if(byteLength < 5 || byteLength > 8)
            {
                throw new ArgumentException("Invalid bit size for fixed type", nameof(byteLength));
            }

            int bitLength = byteLength * 8;
            if(byteLength < 8 && value >> bitLength != 0)
            {
                throw new ArgumentException($"Value is too large to fit in a {bitLength}-bit unsigned integer", nameof(value));
            }

            PackedSize = byteLength;
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes an unsigned long as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in ulong value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes the low <paramref name="buffer"/>.Length bytes in big-endian order.
        /// </summary>
        public static void EncodeIntoPacked(in ulong value, Span<byte> buffer)
        {
            Span<byte> tempBuffer = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64BigEndian(tempBuffer, value);
            tempBuffer[^buffer.Length..].CopyTo(buffer);
        }

        /// <summary>
        /// Decodes an unsigned long from an ABI word.
        /// </summary>
        public static ulong Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadUInt64BigEndian(bytes[(32 - 8)..]);
    }
}
