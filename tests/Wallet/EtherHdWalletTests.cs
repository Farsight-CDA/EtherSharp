using EtherSharp.Types;
using EtherSharp.Wallet;

namespace EtherSharp.Tests.Wallet;

public sealed class EtherHdWalletTests
{
    private const string MNEMONIC = "test test test test test test test test test test test junk";
    private const string PRIVATE_KEY = "ac0974bec39a17e36ba4a6b4d238ff944bacb478cbed5efcae784d7bf4f2ff80";
    private const string HASH = "1c8aff950685c2ed4bc3174f3472287b56d9517b9c948127319a09a7a36deac8";

    // Big-endian r and s of the RFC 6979 signature of HASH using PRIVATE_KEY.
    private const string SIGNATURE_R = "73eebf81a611136662d65778960c853fdcaf6eca86793ed9cabc30f2195937af";
    private const string SIGNATURE_S = "78a07e601627da5b4cc80c0ab35f6894da19b4a01759d90c101d9c9dd1c6745d";
    private const byte SIGNATURE_RECOVERY_ID = 0;

    [Theory]
    [InlineData(0u, "0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266")]
    [InlineData(1u, "0x70997970C51812dc3A010C7d01b50e0d17dc79C8")]
    // The private key of this account has a leading zero byte.
    [InlineData(140u, "0xb24e6c5d01d14be3918ed712ace1b2f7f2bef53a")]
    public void Should_Derive_Address_From_Mnemonic(uint accountIndex, string expected)
    {
        using var wallet = new EtherHdWallet(MNEMONIC, accountIndex);

        Assert.Equal(Address.FromString(expected), wallet.Address);
    }

    [Theory]
    [InlineData("m/44'/60'/0'/0/1")]
    [InlineData("m/44h/60h/0h/0/1")]
    public void Should_Derive_Address_From_Custom_Path(string derivationPath)
    {
        using var wallet = new EtherHdWallet(MNEMONIC, derivationPath);

        Assert.Equal(Address.FromString("0x70997970C51812dc3A010C7d01b50e0d17dc79C8"), wallet.Address);
    }

    [Fact]
    public void Should_Derive_Address_From_Private_Key()
    {
        using var wallet = new EtherHdWallet(Convert.FromHexString(PRIVATE_KEY));

        Assert.Equal(Address.FromString("0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266"), wallet.Address);
    }

    [Fact]
    public void Should_Create_Distinct_Random_Wallets()
    {
        using var first = EtherHdWallet.Create();
        using var second = EtherHdWallet.Create();

        Assert.NotEqual(first.Address, second.Address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("00")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141")]
    public void Should_Reject_Invalid_Private_Key(string privateKey)
        => Assert.Throws<ArgumentException>(() => new EtherHdWallet(Convert.FromHexString(privateKey)));

    [Fact]
    public void Should_Reject_Invalid_Derivation_Path()
        => Assert.Throws<ArgumentException>(() => new EtherHdWallet(MNEMONIC, "44'/60'/0'/0/0"));

    [Fact]
    public void Should_Reject_Hardened_Account_Index()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new EtherHdWallet(MNEMONIC, 0x80000000));

    [Fact]
    public async Task Should_Sign_With_Big_Endian_Components()
    {
        using var wallet = new EtherHdWallet(Convert.FromHexString(PRIVATE_KEY));
        IEtherSigner signer = wallet;

        var signature = await signer.SignAsync(ParseBytes32(HASH));

        Assert.Equal(new EtherSignature(ParseBytes32(SIGNATURE_R), ParseBytes32(SIGNATURE_S)), signature);
    }

    [Fact]
    public async Task Should_Sign_Recoverable_With_Big_Endian_Components()
    {
        using var wallet = new EtherHdWallet(Convert.FromHexString(PRIVATE_KEY));
        IEtherSigner signer = wallet;

        var signature = await signer.SignRecoverableAsync(ParseBytes32(HASH));

        Assert.Equal(
            new RecoverableEtherSignature(ParseBytes32(SIGNATURE_R), ParseBytes32(SIGNATURE_S), SIGNATURE_RECOVERY_ID),
            signature
        );
    }

    [Fact]
    public async Task Should_Not_Sign_After_Dispose()
    {
        var wallet = new EtherHdWallet(Convert.FromHexString(PRIVATE_KEY));
        IEtherSigner signer = wallet;
        var address = wallet.Address;

        wallet.Dispose();

        Assert.Equal(address, wallet.Address);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await signer.SignAsync(ParseBytes32(HASH)));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await signer.SignRecoverableAsync(ParseBytes32(HASH)));
    }

    private static Bytes32 ParseBytes32(string hex)
        => Bytes32.FromBytes(Convert.FromHexString(hex));
}
