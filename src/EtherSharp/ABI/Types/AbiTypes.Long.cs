using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI signed 64-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Long : FixedType<long>, IFixedCodec<long>
    {
        /// <inheritdoc />
        public int PackedSize { get; }

        internal Long(long value, int byteLength) : base(value)
        {
            if(byteLength < 5 || byteLength > 8)
            {
                throw new ArgumentException("Invalid bit size for fixed type", nameof(byteLength));
            }

            int bitLength = byteLength * 8;
            if(byteLength < 8 && ((value > 0 && value >> (bitLength - 1) != 0) || (value < 0 && value >> (bitLength - 1) != -1)))
            {
                throw new ArgumentException($"Value is too large to fit in a {bitLength}-bit signed integer", nameof(value));
            }

            PackedSize = byteLength;
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes a signed long as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in long value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes the low <paramref name="buffer"/>.Length bytes in big-endian order.
        /// </summary>
        public static void EncodeIntoPacked(in long value, Span<byte> buffer)
        {
            Span<byte> tempBuffer = stackalloc byte[8];
            BinaryPrimitives.WriteInt64BigEndian(tempBuffer, value);
            tempBuffer[^buffer.Length..].CopyTo(buffer);
        }

        /// <summary>
        /// Decodes a signed long from an ABI word.
        /// </summary>
        public static long Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadInt64BigEndian(bytes[(32 - 8)..]);
    }
}
