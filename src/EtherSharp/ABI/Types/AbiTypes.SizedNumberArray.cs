using EtherSharp.ABI.Types.Base;
using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace EtherSharp.ABI.Types;

public static partial class AbiTypes
{
    /// <summary>
    /// Represents a dynamic array of primitive numeric values.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public sealed class SizedNumberArray<TInner> : DynamicType<ImmutableArray<TInner>>
        where TInner : INumber<TInner>
    {
        /// <inheritdoc />
        public override int PayloadSize => (32 * Value.Length) + 32;

        internal SizedNumberArray(ImmutableArray<TInner> value, int length)
            : base(value.IsDefault ? [] : value)
        {
            switch(default(TInner))
            {
                case byte or sbyte or ushort or short:
                case uint or int when length == 32:
                case ulong or long when length == 64:
                    return;
            }

            for(int i = 0; i < Value.Length; i++)
            {
                if(Value[i] switch
                {
                    uint us32 => us32 >> length != 0,
                    int s32 => (s32 > 0 && s32 >> (length - 1) != 0) || (s32 < 0 && s32 >> (length - 1) != -1),
                    ulong us64 => us64 >> length != 0,
                    long s64 => (s64 > 0 && s64 >> (length - 1) != 0) || (s64 < 0 && s64 >> (length - 1) != -1),
                    _ => throw new ArgumentException($"Expected primitive number type, got {Value[i].GetType()}")
                })
                {
                    throw new ArgumentException($"Value is too large to fit in a {length}-bit unsigned integer", nameof(value));
                }
            }
        }

        /// <inheritdoc />
        public override void Encode(Span<byte> metadata, Span<byte> payload, int payloadOffset)
        {
            WriteWord(metadata, (uint) payloadOffset);
            WriteWord(payload, (uint) Value.Length);

            object values = ImmutableCollectionsMarshal.AsArray(Value)!;
            switch(default(TInner))
            {
                case byte:
                    EncodeValues<byte, Byte>((byte[]) values, payload);
                    break;
                case sbyte:
                    EncodeValues<sbyte, SByte>((sbyte[]) values, payload);
                    break;
                case ushort:
                    EncodeValues<ushort, UShort>((ushort[]) values, payload);
                    break;
                case short:
                    EncodeValues<short, Short>((short[]) values, payload);
                    break;
                case uint:
                    EncodeValues<uint, UInt>((uint[]) values, payload);
                    break;
                case int:
                    EncodeValues<int, Int>((int[]) values, payload);
                    break;
                case ulong:
                    EncodeValues<ulong, ULong>((ulong[]) values, payload);
                    break;
                case long:
                    EncodeValues<long, Long>((long[]) values, payload);
                    break;
                default:
                    throw new NotImplementedException();
            }
        }

        /// <summary>
        /// Decodes an array of primitive numeric values.
        /// </summary>
        public static TInner[] Decode(ReadOnlyMemory<byte> bytes, int metaDataOffset)
        {
            var (data, length) = DecodeArrayPayload(bytes, metaDataOffset);

            object result = default(TInner) switch
            {
                byte => DecodeValues<byte, Byte>(data.Span, length),
                sbyte => DecodeValues<sbyte, SByte>(data.Span, length),
                ushort => DecodeValues<ushort, UShort>(data.Span, length),
                short => DecodeValues<short, Short>(data.Span, length),
                uint => DecodeValues<uint, UInt>(data.Span, length),
                int => DecodeValues<int, Int>(data.Span, length),
                ulong => DecodeValues<ulong, ULong>(data.Span, length),
                long => DecodeValues<long, Long>(data.Span, length),
                _ => throw new ArgumentException($"Expected primitive number type, got {typeof(TInner)}")
            };

            return (TInner[]) result;
        }
    }
}
