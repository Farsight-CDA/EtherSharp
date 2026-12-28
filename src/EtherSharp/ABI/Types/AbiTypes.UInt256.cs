using EtherSharp.ABI.Types.Base;
using EtherSharp.Numerics;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI unsigned 256-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class UInt256 : FixedType<Numerics.UInt256>, IFixedCodec<Numerics.UInt256>
    {
        /// <inheritdoc />
        public int PackedSize { get; }

        internal UInt256(Numerics.UInt256 value, int byteLength) : base(value)
        {
            if(byteLength < 9 || byteLength > 32)
            {
                throw new ArgumentException("Invalid bit size for fixed type", nameof(byteLength));
            }

            int bitLength = byteLength * 8;
            if(byteLength < 32 && value.GetShortestBitLength() > bitLength)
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
        /// Encodes an unsigned 256-bit value as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in Numerics.UInt256 value, Span<byte> buffer)
            => WriteWord(buffer, in value);

        /// <summary>
        /// Writes the low <paramref name="buffer"/>.Length bytes in big-endian order.
        /// </summary>
        public static void EncodeIntoPacked(in Numerics.UInt256 value, Span<byte> buffer)
        {
            Span<byte> tempBuffer = stackalloc byte[32];
            WriteWord(tempBuffer, in value);
            tempBuffer[^buffer.Length..].CopyTo(buffer);
        }

        /// <summary>
        /// Decodes an unsigned 256-bit value from an ABI word.
        /// </summary>
        public static Numerics.UInt256 Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadUInt256BigEndian(bytes);
    }
}
