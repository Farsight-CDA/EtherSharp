using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI unsigned 16-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class UShort : FixedType<ushort>, IPackedEncodeType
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
            => EncodeInto(Value, buffer);

        /// <summary>
        /// Encodes an unsigned short value.
        /// </summary>
        public static void EncodeInto(ushort value, Span<byte> buffer)
        {
            if(buffer.Length == 32)
            {
                WriteWord(buffer, value);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(buffer[^2..], value);
            }
        }

        /// <summary>
        /// Decodes an unsigned short from an ABI word.
        /// </summary>
        public static ushort Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadUInt16BigEndian(bytes[(32 - 2)..]);
    }
}
