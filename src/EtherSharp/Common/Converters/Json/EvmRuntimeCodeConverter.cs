using EtherSharp.Contract;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EtherSharp.Common.Converters.Json;

/// <summary>
/// Converts <see cref="EvmRuntimeCode"/> to or from a hex-encoded JSON string.
/// </summary>
public sealed class EvmRuntimeCodeConverter : JsonConverter<EvmRuntimeCode>
{
    /// <summary>
    /// Shared converter instance.
    /// </summary>
    public static EvmRuntimeCodeConverter Instance { get; } = new();

    /// <inheritdoc/>
    public override EvmRuntimeCode? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => HexStringByteArrayConverter.Instance.Read(ref reader, typeof(byte[]), options) is { } bytes
            ? new EvmRuntimeCode(bytes)
            : null;

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, EvmRuntimeCode value, JsonSerializerOptions options)
        => HexStringByteArrayConverter.WriteHexStringValue(writer, value.ByteCode.Span);
}
