using EtherSharp.Common;
using EtherSharp.Common.Converters.Json;
using EtherSharp.Crypto;
using EtherSharp.RLP;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace EtherSharp.Types;

/// <summary>
/// Represents an Ethereum compatible address.
/// </summary>
[JsonConverter(typeof(AddressConverter))]
public readonly struct Address : IEquatable<Address>, IComparable<Address>, IStackValue<Address>
{
    /// <summary>
    /// Character length of an address including 0x prefix.
    /// </summary>
    public const int STRING_LENGTH = 42;
    /// <summary>
    /// Byte length of an address.
    /// </summary>
    public const int BYTES_LENGTH = 20;

    /// <summary>
    /// Returns the Zero address.
    /// </summary>
    public static Address Zero => default;

    internal readonly Bytes20 _bytes;

    static Address IStackValue<Address>.FromStackWord(in Bytes32 value)
        => FromRightAligned(value);

    static Bytes32 IStackValue<Address>.ToStackWord(in Address value)
        => value.ToRightAligned();

    private Address(in Bytes20 bytes)
    {
        _bytes = bytes;
    }

    /// <summary>
    /// Creates an <see cref="Address"/> instance given its string representation.
    /// </summary>
    /// <param name="s"></param>
    /// <returns></returns>
    public static Address FromString(string s)
        => new(Bytes20.Parse(s));

    /// <summary>
    /// Creates an <see cref="Address"/> instance given its string representation.
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    public static Address Parse(string value)
        => FromString(value);

    /// <summary>
    /// Determines whether a string contains a valid address.
    /// </summary>
    /// <param name="value">The address string to validate.</param>
    /// <returns>True when <paramref name="value"/> contains a valid address.</returns>
    public static bool IsValid(string? value)
        => TryParse(value, out _);

    /// <summary>
    /// Attempts to parse an address string.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="parsed"></param>
    /// <returns></returns>
    public static bool TryParse(string? value, out Address parsed)
    {
        if(Bytes20.TryParse(value, out var bytes))
        {
            parsed = new Address(bytes);
            return true;
        }

        parsed = default;
        return false;
    }

    /// <summary>
    /// Attempts to parse an address string.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="parsed"></param>
    /// <returns></returns>
    public static bool TryParse(ReadOnlySpan<char> value, out Address parsed)
    {
        if(Bytes20.TryParse(value, out var bytes))
        {
            parsed = new Address(bytes);
            return true;
        }

        parsed = default;
        return false;
    }

    /// <summary>
    /// Calculates the EIP55 formatted string representation of this address.
    /// </summary>
    /// <returns></returns>
    public readonly string ToEIP55String()
        => EIP55.FormatAddress(this);

    /// <summary>
    /// Returns the address as uppercase hexadecimal without the 0x prefix.
    /// </summary>
    public readonly string ToHex()
        => _bytes.ToHexUpper();

    /// <inheritdoc/>
    public readonly override string ToString()
        => HexUtils.ToPrefixedHexString(_bytes.DangerousGetReadOnlySpan());

    internal readonly ReadOnlySpan<byte> DangerousGetReadOnlySpan()
        => _bytes.DangerousGetReadOnlySpan();

    /// <summary>
    /// Copies the address bytes into the destination span.
    /// </summary>
    public readonly void CopyTo(Span<byte> destination)
        => _bytes.CopyTo(destination);

    /// <summary>
    /// Tries to copy the address bytes into the destination span.
    /// </summary>
    public readonly bool TryWriteTo(Span<byte> destination)
        => _bytes.TryWriteTo(destination);

    /// <summary>
    /// Copies the address bytes into a new array.
    /// </summary>
    public readonly byte[] ToArray()
        => _bytes.ToArray();

    /// <summary>
    /// Creates an <see cref="Address"/> instance given its binary representation.
    /// </summary>
    /// <param name="b"></param>
    /// <returns></returns>
    public static Address FromBytes(ReadOnlySpan<byte> b)
        => new(Bytes20.FromBytes(b));

    /// <summary>
    /// Creates an <see cref="Address"/> instance from a <see cref="Bytes20"/> value.
    /// </summary>
    /// <param name="value">The fixed-size byte value that represents the address.</param>
    /// <returns>The address represented by <paramref name="value"/>.</returns>
    public static Address FromBytes(in Bytes20 value)
        => new(value);

    /// <summary>
    /// Creates an <see cref="Address"/> from the last 20 bytes of a 32-byte value.
    /// </summary>
    /// <param name="value">The value to read the address from.</param>
    /// <returns>The address in the last 20 bytes of <paramref name="value"/>.</returns>
    public static Address FromRightAligned(in Bytes32 value)
        => FromBytes(value.DangerousGetReadOnlySpan()[^BYTES_LENGTH..]);

    /// <summary>
    /// Creates an <see cref="Address"/> from the first 20 bytes of a 32-byte value.
    /// </summary>
    /// <param name="value">The value to read the address from.</param>
    /// <returns>The address in the first 20 bytes of <paramref name="value"/>.</returns>
    public static Address FromLeftAligned(in Bytes32 value)
        => FromBytes(value.DangerousGetReadOnlySpan()[..BYTES_LENGTH]);

    /// <summary>
    /// Creates a 32-byte value holding this address in its last 20 bytes, with the first 12 bytes zeroed.
    /// </summary>
    /// <returns>The right-aligned address.</returns>
    public readonly Bytes32 ToRightAligned()
    {
        Span<byte> bytes = stackalloc byte[Bytes32.BYTE_LENGTH];
        bytes[..^BYTES_LENGTH].Clear();
        CopyTo(bytes[^BYTES_LENGTH..]);
        return Bytes32.FromBytes(bytes);
    }

    /// <summary>
    /// Creates a 32-byte value holding this address in its first 20 bytes, with the last 12 bytes zeroed.
    /// </summary>
    /// <returns>The left-aligned address.</returns>
    public readonly Bytes32 ToLeftAligned()
    {
        Span<byte> bytes = stackalloc byte[Bytes32.BYTE_LENGTH];
        CopyTo(bytes[..BYTES_LENGTH]);
        bytes[BYTES_LENGTH..].Clear();
        return Bytes32.FromBytes(bytes);
    }

    /// <summary>
    /// Derives the address created by the CREATE opcode.
    /// </summary>
    /// <param name="creator">The account creating the contract.</param>
    /// <param name="oldNonce">The creator nonce before the CREATE operation.</param>
    /// <returns>The address of the created contract.</returns>
    public static Address DeriveCreate(in Address creator, ulong oldNonce)
    {
        int contentLength = RLPEncoder.ADDRESS_STRING_SIZE + RLPEncoder.GetIntSize(oldNonce);
        int payloadLength = RLPEncoder.GetListSize(contentLength);

        Span<byte> payload = stackalloc byte[payloadLength];
        Span<byte> hash = stackalloc byte[Bytes32.BYTE_LENGTH];
        new RLPEncoder(payload)
            .EncodeList(contentLength)
            .EncodeAddress(creator)
            .EncodeInt(oldNonce);
        _ = Keccak256.TryHashData(payload, hash);
        return FromBytes(hash[^BYTES_LENGTH..]);
    }

    /// <summary>
    /// Searches for the creator nonce whose CREATE operation produces <paramref name="createdAddress"/>.
    /// </summary>
    /// <param name="creator">The account that created the contract.</param>
    /// <param name="createdAddress">The created contract address.</param>
    /// <param name="startNonce">The first nonce to test.</param>
    /// <param name="searchCount">The number of consecutive nonces to test.</param>
    /// <param name="nonce">The matching nonce, if found.</param>
    /// <returns><see langword="true"/> if a nonce in the range produces <paramref name="createdAddress"/>.</returns>
    public static bool TryFindCreateNonce(in Address creator, in Address createdAddress, ulong startNonce, int searchCount, out ulong nonce)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(searchCount);

        for(int i = 0; i < searchCount; i++)
        {
            ulong candidate = startNonce + (ulong) i;
            if(DeriveCreate(in creator, candidate) == createdAddress)
            {
                nonce = candidate;
                return true;
            }
        }

        nonce = 0;
        return false;
    }

    /// <summary>
    /// Derives the address created by the CREATE2 opcode.
    /// </summary>
    /// <param name="creator">The account creating the contract.</param>
    /// <param name="salt">The 32-byte CREATE2 salt.</param>
    /// <param name="initCodeHash">The Keccak-256 hash of the contract initialization code.</param>
    /// <returns>The address of the created contract.</returns>
    public static Address DeriveCreate2(in Address creator, in Bytes32 salt, in Bytes32 initCodeHash)
    {
        Span<byte> payload = stackalloc byte[1 + BYTES_LENGTH + Bytes32.BYTE_LENGTH + Bytes32.BYTE_LENGTH];
        payload[0] = 0xff;
        creator.CopyTo(payload[1..]);
        salt.CopyTo(payload[(1 + BYTES_LENGTH)..]);
        initCodeHash.CopyTo(payload[^Bytes32.BYTE_LENGTH..]);

        Span<byte> hash = stackalloc byte[Bytes32.BYTE_LENGTH];
        _ = Keccak256.TryHashData(payload, hash);
        return FromBytes(hash[^BYTES_LENGTH..]);
    }

    /// <inheritdoc/>
    [OverloadResolutionPriority(1)]
    public readonly bool Equals(in Address other)
        => _bytes.Equals(other._bytes);

    /// <inheritdoc/>
    public readonly bool Equals(Address other)
        => Equals(in other);

    /// <inheritdoc/>
    public readonly override bool Equals(object? obj)
        => obj is Address other && Equals(other);

    /// <inheritdoc/>
    public readonly override int GetHashCode()
        => _bytes.GetHashCode();

    /// <inheritdoc/>
    [OverloadResolutionPriority(1)]
    public readonly int CompareTo(in Address other)
        => _bytes.CompareTo(other._bytes);

    /// <inheritdoc/>
    public readonly int CompareTo(Address other)
        => CompareTo(in other);

    /// <inheritdoc/>
    public static bool operator ==(in Address a, in Address b)
        => a.Equals(in b);

    /// <inheritdoc/>
    public static bool operator ==(in Address a, string? b)
        => b is not null && TryParse(b, out var parsed) && a == parsed;

    /// <inheritdoc/>
    public static bool operator ==(string? a, in Address b)
        => b == a;

    /// <inheritdoc/>
    public static bool operator !=(in Address a, in Address b)
        => !a.Equals(in b);

    /// <inheritdoc/>
    public static bool operator !=(in Address a, string? b)
        => !(a == b);

    /// <inheritdoc/>
    public static bool operator !=(string? a, in Address b)
        => !(a == b);

    /// <inheritdoc/>
    public static bool operator <(in Address a, in Address b)
        => a.CompareTo(in b) < 0;

    /// <inheritdoc/>
    public static bool operator <=(in Address a, in Address b)
        => a.CompareTo(in b) <= 0;

    /// <inheritdoc/>
    public static bool operator >(in Address a, in Address b)
        => a.CompareTo(in b) > 0;

    /// <inheritdoc/>
    public static bool operator >=(in Address a, in Address b)
        => a.CompareTo(in b) >= 0;

    /// <inheritdoc/>
    public static implicit operator Address(string a)
        => FromString(a);
}
