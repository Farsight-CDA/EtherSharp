using EtherSharp.Common.Converters.Json;
using EtherSharp.Numerics;
using EtherSharp.RPC.Modules.Trace.Converter;
using EtherSharp.Types;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EtherSharp.Common;

/// <summary>
/// Central JSON serializer configuration for Ethereum JSON-RPC payloads.
/// </summary>
public static class ParsingUtils
{
    /// <summary>
    /// Default serializer options used for RPC request/response and subscription payloads.
    /// </summary>
    /// <remarks>
    /// Includes EtherSharp converters for hex-encoded numeric, byte, and block-selector fields used by EVM nodes,
    /// writes camelCase request payloads, and keeps response parsing case-insensitive across providers.
    /// </remarks>
    public static readonly JsonSerializerOptions EvmSerializerOptions = CreateEvmSerializerOptions();

    /// <summary>
    /// Creates a copy of <see cref="EvmSerializerOptions"/> for per-client customization.
    /// </summary>
    /// <returns>A new serializer options instance initialized from the default EVM options.</returns>
    public static JsonSerializerOptions CreateDefaultEvmSerializerOptions()
        => new JsonSerializerOptions(EvmSerializerOptions);

    private static JsonSerializerOptions CreateEvmSerializerOptions()
    {
        var options = new JsonSerializerOptions()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // Call traces nest two levels per call frame, so deep transactions exceed the default of 64.
            MaxDepth = 2048
        };

        options.Converters.Add(DateTimeOffsetHexConverter.Instance);
        FixedBytesJsonConverters.Register(options.Converters);
        options.Converters.Add(HexStringByteArrayConverter.Instance);
        options.Converters.Add(HexStringReadOnlyMemoryByteConverter.Instance);
        options.Converters.Add(EvmRuntimeCodeConverter.Instance);
        options.Converters.Add(EvmInitCodeConverter.Instance);
        options.Converters.Add(IntHexConverter.Instance);
        options.Converters.Add(UIntHexConverter.Instance);
        options.Converters.Add(LongHexConverter.Instance);
        options.Converters.Add(ULongHexConverter.Instance);
        options.Converters.Add(TargetHeightConverter.Instance);
        options.Converters.Add(TransactionTypeHexConverter.Instance);
        options.Converters.Add(UInt256HexConverter.Instance);
        options.Converters.Add(Int256HexConverter.Instance);
        options.Converters.Add(new StateChangeJsonConverter<ulong>(ULongHexConverter.Instance));
        options.Converters.Add(new StateChangeJsonConverter<UInt256>(UInt256HexConverter.Instance));
        options.Converters.Add(new StateChangeJsonConverter<byte[]>(HexStringByteArrayConverter.Instance));
        options.Converters.Add(new StateChangeJsonConverter<Bytes32>(Bytes32Converter.Instance));
        return options;
    }
}
