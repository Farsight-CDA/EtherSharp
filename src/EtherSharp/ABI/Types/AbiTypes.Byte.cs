using EtherSharp.ABI.Types.Base;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI <c>uint8</c> value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Byte : FixedType<byte>, IFixedCodec<byte>
    {
        /// <inheritdoc />
        public int PackedSize => 1;

        internal Byte(byte value) : base(value) { }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes a byte as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in byte value, Span<byte> buffer)
            => WriteWord(buffer, value);

        /// <summary>
        /// Writes a single byte without padding.
        /// </summary>
        public static void EncodeIntoPacked(in byte value, Span<byte> buffer)
            => buffer[0] = value;

        /// <summary>
        /// Decodes a byte from an ABI word.
        /// </summary>
        public static byte Decode(ReadOnlySpan<byte> bytes)
            => bytes[^1];
    }
}
