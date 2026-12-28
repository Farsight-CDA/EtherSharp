using EtherSharp.ABI.Types.Base;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents an ABI <c>address</c> value.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class Address : FixedType<EtherSharp.Types.Address>, IPackedEncodeType
    {
        /// <inheritdoc />
        public int PackedSize => 20;

        internal Address(in EtherSharp.Types.Address value) : base(in value) { }

        /// <inheritdoc />
        public override void Encode(Span<byte> buffer)
            => EncodeInto(Value, buffer, false);

        void IPackedEncodeType.EncodePacked(Span<byte> buffer)
            => EncodeInto(Value, buffer, true);

        /// <summary>
        /// Encodes an address into ABI or packed form.
        /// </summary>
        public static void EncodeInto(in EtherSharp.Types.Address value, Span<byte> buffer, bool isPacked)
        {
            if(isPacked)
            {
                value.CopyTo(buffer);
            }
            else
            {
                WriteWord(buffer, in value);
            }
        }

        /// <summary>
        /// Decodes an address from a 32-byte ABI word.
        /// </summary>
        public static EtherSharp.Types.Address Decode(ReadOnlySpan<byte> bytes)
            => EtherSharp.Types.Address.FromBytes(bytes[12..]);
    }
}
