using EtherSharp.Contract;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EtherSharp.Common.Converters.Json;

/// <summary>
/// Converts <see cref="EvmInitCode"/> to or from a hex-encoded JSON string.
/// </summary>
public sealed class EvmInitCodeConverter : JsonConverter<EvmInitCode>
{
    /// <summary>
    /// Shared converter instance.
    /// </summary>
    public static EvmInitCodeConverter Instance { get; } = new();

    /// <inheritdoc/>
    public override EvmInitCode? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => HexStringByteArrayConverter.Instance.Read(ref reader, typeof(byte[]), options) is { } bytes
            ? new EvmInitCode(bytes)
            : null;

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, EvmInitCode value, JsonSerializerOptions options)
        => HexStringByteArrayConverter.WriteHexStringValue(writer, value.ByteCode.Span);
}
