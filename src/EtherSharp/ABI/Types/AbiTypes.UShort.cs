using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI unsigned 16-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class UShort : FixedType<ushort>, IFixedCodec<ushort>
    {
        /// <inheritdoc />
        public int PackedSize => 2;

        internal UShort(ushort value) : base(value)
        {
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes an unsigned short as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in ushort value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes an unsigned short without padding.
        /// </summary>
        public static void EncodeIntoPacked(in ushort value, Span<byte> buffer)
            => BinaryPrimitives.WriteUInt16BigEndian(buffer, value);

        /// <summary>
        /// Decodes an unsigned short from an ABI word.
        /// </summary>
        public static ushort Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadUInt16BigEndian(bytes[(32 - 2)..]);
    }
}
