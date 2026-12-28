using EtherSharp.ABI.Types.Base;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI signed 8-bit value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class SByte : FixedType<sbyte>, IFixedCodec<sbyte>
    {
        /// <inheritdoc />
        public int PackedSize => 1;

        internal SByte(sbyte value) : base(value) { }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes a signed byte as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in sbyte value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes a signed byte without padding.
        /// </summary>
        public static void EncodeIntoPacked(in sbyte value, Span<byte> buffer)
            => buffer[0] = (byte) value;

        /// <summary>
        /// Decodes a signed byte from an ABI word.
        /// </summary>
        public static sbyte Decode(ReadOnlySpan<byte> bytes)
            => unchecked((sbyte) bytes[^1]);
    }
}
