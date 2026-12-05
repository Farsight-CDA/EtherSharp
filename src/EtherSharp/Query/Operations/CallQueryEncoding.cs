using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Query.Operations;

internal static class CallQueryEncoding
{
    private const int ENTRY_HEADER_LENGTH = 3 + Address.BYTES_LENGTH + Bytes32.BYTE_LENGTH;

    // A call operation is [opcode:1][entry header][gasLimit:8, if limited][calldata].
    // Bit 0 of the call operation ID measures gas used, bit 1 adds the gas limit.
    public static int GetCallLength(int inputLength, ulong? gasLimit = null)
        => 1 + GetCallEntryLength(inputLength) + (gasLimit is null ? 0 : sizeof(ulong));

    public static Span<byte> EncodeCall(
        in Address target,
        UInt256 ethValue,
        int inputLength,
        Span<byte> buffer,
        ulong? gasLimit = null,
        bool measureGas = false
    )
    {
        buffer[0] = (byte) GetCallOperationId(gasLimit, measureGas);
        var data = EncodeCallEntry(in target, ethValue, inputLength, buffer[1..]);

        if(gasLimit is not ulong limit)
        {
            return data;
        }

        BinaryPrimitives.WriteUInt64BigEndian(data, limit);
        return data[sizeof(ulong)..];
    }

    // A call entry is [length:3][to:20][value:32][calldata], as used for each call of a partial range.
    public static int GetCallEntryLength(int inputLength)
        => ENTRY_HEADER_LENGTH + inputLength;

    public static Span<byte> EncodeCallEntry(
        in Address target,
        UInt256 ethValue,
        int inputLength,
        Span<byte> buffer
    )
    {
        if((uint) inputLength > 0xFFFFFF)
        {
            throw new InvalidOperationException("Calldata too large");
        }

        BinaryPrimitives.WriteUInt32BigEndian(buffer[..4], (uint) inputLength << 8);
        target.CopyTo(buffer[3..23]);
        BinaryPrimitives.WriteUInt256BigEndian(buffer[23..ENTRY_HEADER_LENGTH], ethValue);
        return buffer[ENTRY_HEADER_LENGTH..];
    }

    public static QueryOperationId GetCallOperationId(ulong? gasLimit, bool measureGas)
        => (gasLimit, measureGas) switch
        {
            (null, false) => QueryOperationId.Call,
            (null, true) => QueryOperationId.CallAndMeasureGas,
            (not null, false) => QueryOperationId.CallWithGasLimit,
            (not null, true) => QueryOperationId.CallWithGasLimitAndMeasureGas
        };

    public static int ParseResultLength(ReadOnlySpan<byte> resultData)
    {
        int dataLength = (int) (BinaryPrimitives.ReadUInt32BigEndian(resultData[0..4]) & 0x00FFFFFF);
        return dataLength + 4;
    }

    public static (bool Success, ReadOnlyMemory<byte> Data) ParseResult(ReadOnlyMemory<byte> result)
        => (result.Span[0] == 0x01, result[4..]);
}
