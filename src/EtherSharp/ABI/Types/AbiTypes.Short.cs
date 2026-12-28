using EtherSharp.ABI.Types.Base;
using System.Buffers.Binary;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI signed 16-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Short : FixedType<short>, IPackedEncodeType
    {
        /// <inheritdoc />
        public int PackedSize => 2;

        internal Short(short value) : base(value) { }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        /// <summary>
        /// Encodes a signed short value.
        /// </summary>
        public static void EncodeInto(short value, Span<byte> buffer)
        {
            if(buffer.Length == 32)
            {
                WriteWord(buffer, value);
            }
            else
            {
                BinaryPrimitives.WriteInt16BigEndian(buffer[^2..], value);
            }
        }

        /// <summary>
        /// Decodes a signed short from an ABI word.
        /// </summary>
        public static short Decode(ReadOnlySpan<byte> bytes)
            => BinaryPrimitives.ReadInt16BigEndian(bytes[(32 - 2)..]);
    }
}
