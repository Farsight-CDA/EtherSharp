using EtherSharp.ABI.Types.Base;
using System.Collections.Immutable;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents a dynamic array of addresses.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class AddressArray : DynamicType<ImmutableArray<EtherSharp.Types.Address>>
    {
        /// <inheritdoc />
        public override int PayloadSize => (32 * Value.Length) + 32;

        internal AddressArray(ImmutableArray<EtherSharp.Types.Address> values)
            : base(values.IsDefault ? [] : values)
        {
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> metadata, Span<byte> payload, int payloadOffset)
        {
            WriteWord(metadata, (uint) payloadOffset);
            WriteWord(payload, (uint) Value.Length);

            EncodeValues<EtherSharp.Types.Address, Address>(Value.AsSpan(), payload);
        }
    }
}
