using EtherSharp.ABI.Types.Base;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI <c>address</c> value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Address : FixedType<EtherSharp.Types.Address>, IFixedCodec<EtherSharp.Types.Address>
    {
        /// <inheritdoc />
        public int PackedSize => 20;

        internal Address(in EtherSharp.Types.Address value) : base(in value) { }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeIntoPacked(Value, buffer);

        /// <summary>
        /// Encodes an address as a 32-byte ABI word.
        /// </summary>
        public static void EncodeInto(in EtherSharp.Types.Address value, Span<byte> buffer)
            => WriteWord(buffer, in value);

        /// <summary>
        /// Writes the 20 address bytes without padding.
        /// </summary>
        public static void EncodeIntoPacked(in EtherSharp.Types.Address value, Span<byte> buffer)
            => value.CopyTo(buffer);

        /// <summary>
        /// Decodes an address from a 32-byte ABI word.
        /// </summary>
        public static EtherSharp.Types.Address Decode(ReadOnlySpan<byte> bytes)
            => EtherSharp.Types.Address.FromBytes(bytes[12..]);
    }
}
