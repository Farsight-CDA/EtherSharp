using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI signed 32-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Int : FixedType<int>, IFixedCodec<int>
    {
        /// <inheritdoc />
        public int PackedSize { get; }

        internal Int(int value, int byteLength) : base(value)
        {
            if(byteLength < 3 || byteLength > 4)
            {
                throw new ArgumentException("Invalid bit size for fixed type", nameof(byteLength));
            }

            int bitLength = byteLength * 8;
            if(byteLength < 4 && ((value > 0 && value >> (bitLength - 1) != 0) || (value < 0 && value >> (bitLength - 1) != -1)))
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
        /// Encodes a signed integer as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in int value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes the low <paramref name="buffer"/>.Length bytes in big-endian order.
        /// </summary>
        public static void EncodeIntoPacked(in int value, Span<byte> buffer)
        {
            Span<byte> tempBuffer = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(tempBuffer, value);
            tempBuffer[^buffer.Length..].CopyTo(buffer);
        }

        /// <summary>
        /// Decodes a signed integer from an ABI word.
        /// </summary>
        public static int Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadInt32BigEndian(bytes[(32 - 4)..]);
    }
}
