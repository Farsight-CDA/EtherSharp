using EtherSharp.Common;
using EtherSharp.Contract;
using System.Text.Json;

namespace EtherSharp.Tests.Common.Converters.Json;

public sealed class EvmByteCodeConverterTests
{
    [Theory]
    [InlineData("\"0x\"")]
    [InlineData("\"0x6000\"")]
    public void RuntimeCode_ShouldRoundTripAsHex(string json)
        => AssertRoundTrip<EvmRuntimeCode>(json);

    [Theory]
    [InlineData("\"0x\"")]
    [InlineData("\"0x6000\"")]
    public void InitCode_ShouldRoundTripAsHex(string json)
        => AssertRoundTrip<EvmInitCode>(json);

    private static void AssertRoundTrip<TCode>(string json)
        where TCode : EvmByteCode
    {
        var code = JsonSerializer.Deserialize<TCode>(json, ParsingUtils.EvmSerializerOptions);

        Assert.NotNull(code);
        Assert.Equal((json.Length - 4) / 2, code.Length);
        Assert.Equal(json, JsonSerializer.Serialize(code, ParsingUtils.EvmSerializerOptions));
    }
}
