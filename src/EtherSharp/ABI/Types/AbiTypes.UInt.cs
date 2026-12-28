using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI unsigned 32-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class UInt : FixedType<uint>, IFixedCodec<uint>
    {
        /// <inheritdoc />
        public int PackedSize { get; }

        internal UInt(uint value, int byteLength) : base(value)
        {
            if(byteLength < 3 || byteLength > 4)
            {
                throw new ArgumentException("Invalid bit size for fixed type", nameof(byteLength));
            }

            int bitLength = byteLength * 8;
            if(byteLength < 4 && value >> bitLength != 0)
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
        /// Encodes an unsigned integer as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in uint value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes the low <paramref name="buffer"/>.Length bytes in big-endian order.
        /// </summary>
        public static void EncodeIntoPacked(in uint value, Span<byte> buffer)
        {
            Span<byte> tempBuffer = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(tempBuffer, value);
            tempBuffer[^buffer.Length..].CopyTo(buffer);
        }

        /// <summary>
        /// Decodes an unsigned integer from an ABI word.
        /// </summary>
        public static uint Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadUInt32BigEndian(bytes[(32 - 4)..]);
    }
}
