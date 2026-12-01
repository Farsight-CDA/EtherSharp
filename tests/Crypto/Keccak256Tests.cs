using EtherSharp.Crypto;
using EtherSharp.Types;
using System.Text;

namespace EtherSharp.Tests.Crypto;

public sealed class Keccak256Tests
{
    [Theory]
    [InlineData("", "c5d2460186f7233c927e7db2dcc703c0e500b653ca82273b7bfad8045d85a470")]
    [InlineData("123", "64e604787cbf194841e7b68d7cd28786f6c9a0a3ab9f8b0a0e87cb4387ab0107")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz", "e24c801be1f60170f6130e4cd29d2a51a1898724c5612e382d1e9be08f7cd6b7")]
    public void Should_Match_Keccak256_Output(string input, string expected)
    {
        string actual = Convert.ToHexString(
            Keccak256.HashData(Encoding.UTF8.GetBytes(input)).ToArray()
        );

        Assert.Equal(expected, actual, ignoreCase: true);
    }

    [Theory]
    [InlineData(135, "cbdfd9dee5faad3818d6b06f95a219fd290b0e1706f6a82e5a595b9ce9faca62")]
    [InlineData(136, "7ce759f1ab7f9ce437719970c26b0a66ff11fe3e38e17df89cf5d29c7d7f807e")]
    [InlineData(137, "ac73d4fae68b8453f764007c1a20ce95994187861f0c3227a3a8e99a73a3b1db")]
    [InlineData(271, "7c974895b2a88303ff2dc6b58f438ceb0b298cac91099ac0539cc0f477506191")]
    [InlineData(272, "fdf2ec49e749960d3c8521a0219af8d03e30e2b3bf19bd16150ee0eaf133d66e")]
    [InlineData(273, "4f707289a9c3ccd0c4a51f2f17339f5dd171d371c04ff7783b735b5b22682eaf")]
    public void Should_Match_Keccak256_At_Block_Boundaries(int length, string expected)
    {
        byte[] input = new byte[length];
        for(int i = 0; i < length; i++)
        {
            input[i] = (byte) i;
        }

        Span<byte> digest = stackalloc byte[32];
        Assert.True(Keccak256.TryHashData(input, digest));
        Assert.Equal(expected, Convert.ToHexStringLower(digest));
    }

    [Fact]
    public void Should_Snapshot_And_Continue_Across_Block_Boundaries()
    {
        byte[] input = new byte[685];
        for(int i = 0; i < input.Length; i++)
        {
            input[i] = (byte) i;
        }

        var hash = new Keccak256.Incremental();
        Span<byte> digest = stackalloc byte[32];
        int offset = 0;
        int[] prefixLengths = [0, 1, 135, 135, 136, 137, 273, 682, input.Length];
        foreach(int length in prefixLengths)
        {
            hash.AppendData(input.AsSpan(offset, length - offset));
            var expected = Keccak256.HashData(input.AsSpan(0, length));
            hash.GetCurrentHash(digest);
            Assert.Equal(expected, Bytes32.FromBytes(digest));

            hash.GetCurrentHash(digest);
            Assert.Equal(expected, Bytes32.FromBytes(digest));
            offset = length;
        }
    }

    [Fact]
    public void Should_Match_One_Shot_For_Every_Prefix_Through_1024_Bytes()
    {
        Span<byte> input = stackalloc byte[1024];
        input.Fill(0xFF);
        Span<byte> digest = stackalloc byte[32];
        var hash = new Keccak256.Incremental();

        for(int length = 0; length <= input.Length; length++)
        {
            if(length > 0)
            {
                hash.AppendData(input.Slice(length - 1, 1));
            }

            hash.GetCurrentHash(digest);
            Assert.Equal(Keccak256.HashData(input[..length]), Bytes32.FromBytes(digest));
        }
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void Should_Reject_Invalid_Snapshot_Destination(int length)
    {
        var hash = new Keccak256.Incremental();
        hash.AppendData("ab"u8);
        Assert.Throws<ArgumentOutOfRangeException>("destination", () => hash.GetCurrentHash(new byte[length]));

        hash.AppendData("c"u8);
        Span<byte> digest = stackalloc byte[32];
        hash.GetCurrentHash(digest);
        Assert.Equal(Keccak256.HashData("abc"u8), Bytes32.FromBytes(digest));
    }

    [Fact]
    public void Should_Match_Keccak256_Output_For_Long_Zeroed_Inputs()
    {
        string[] expected =
        [
            "54a8c0ab653c15bfb48b47fd011ba2b9617af01cb45cab344acd57c924d56798",
            "e8e77626586f73b955364c7b4bbf0bb7f7685ebd40e852b164633a4acbd3244c",
            "011b4d03dd8c01f1049143cf9c4c817e4b167f1d1b83e5c6f0f10d89ba1e7bce",
            "f490de2920c8a35fabeb13208852aa28c76f9be9b03a4dd2b3c075f7a26923b4",
            "290decd9548b62a8d60345a988386fc84ba6bc95484008f6362f93160ef3e563",
            "ad3228b676f7d3cd4284a5443f17f1962b36e491b30a40b2405849e597ba5fb5",
            "012893657d8eb2efad4de0a91bcd0e39ad9837745dec3ea923737ea803fc8e3d",
            "d397b3b043d87fcd6fad1291ff0bfd16401c274896d8c63a923727f077b8e0b5",
            "d5c44f659751a819616c58c9efe38e80f2b84cf621036da99c019bbe4f1fb647",
            "b5d4d1df10388bbc208778ff02310db98fdaa68efed0b2068a9bef78bd3bfd74",
            "aeffb38c06e111d84216396baefeb7fed397f303d5cb84a33f1e8b485c4a22da",
            "a8bae11751799de4dbe638406c5c9642c0e791f2a65e852a05ba4fdf0d88e3e6",
            "18c0afa1b8c5fd0b8963bfa3bf15b4e2c18ded2e129bca2783ddd2d9921832b3",
            "291ec7ae1d17299b418e889d0e5c003ebad587ecbedf6f3c7f8b898b52318f06",
            "8cd8aa91369996e33a91695c8fcec3c5597c2fd76edc9f9d4d604fe2624cf914",
            "66114d98de5a9683f3dc3c5859edfc4b35c1ea16d6afef00b74ae6ec812c2594"
        ];

        for(int i = 1; i <= 16; i++)
        {
            byte[] input = new byte[1 << i];

            string actual = Convert.ToHexString(
                Keccak256.HashData(input).ToArray()
            );

            Assert.Equal(expected[i - 1], actual, ignoreCase: true);
        }
    }
}
