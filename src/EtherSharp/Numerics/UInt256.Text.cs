using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CoreUInt256 = Nethermind.Int256.UInt256;

namespace EtherSharp.Numerics;

public readonly partial struct UInt256 : ISpanFormattable, IUtf8SpanFormattable, ISpanParsable<UInt256>
{
    /// <summary>
    /// Parses one to 64 hexadecimal digits with an optional <c>0x</c> or <c>0X</c> prefix.
    /// </summary>
    /// <param name="value">
    /// Case-insensitive hexadecimal digits. Odd digit counts and
    /// leading zeros are accepted; whitespace, signs, and empty input are rejected.
    /// </param>
    /// <param name="result">The parsed value, or zero if parsing fails.</param>
    /// <returns>Whether the input is a valid hexadecimal 256-bit value.</returns>
    public static bool TryParseFromHex(ReadOnlySpan<char> value, out UInt256 result)
        => HexParser.TryParse(value, out result);

    /// <summary>
    /// Formats the value as a decimal integer using the current culture.
    /// </summary>
    public override string ToString()
        => ToString(null, null);

    /// <summary>
    /// Formats the value using the specified numeric format and the current culture.
    /// </summary>
    public string ToString(string? format)
        => ToString(format, null);

    /// <summary>
    /// Formats the value as a decimal integer using the specified culture.
    /// </summary>
    public string ToString(IFormatProvider? provider)
        => ToString(null, provider);

    /// <summary>
    /// Formats the value using the specified numeric format and culture.
    /// </summary>
    /// <remarks>
    /// Supports standard and custom BigInteger numeric formats. Hexadecimal (X/x) and binary (B/b)
    /// formats represent the unsigned value without an extra sign digit or a prefix.
    /// Precision specifies a minimum digit count, padded with zeros.
    /// As with BigInteger, G with a precision also specifies a minimum digit count and never uses scientific notation.
    /// A null or empty format uses decimal notation; a null provider uses the current culture.
    /// </remarks>
    /// <exception cref="FormatException">The numeric format is invalid.</exception>
    public string ToString(string? format, IFormatProvider? provider)
        => IntegerFormatter.Format(in this, false, format, provider);

    /// <summary>
    /// Formats the value into a character span using the same formats as <see cref="ToString(String, IFormatProvider)"/>.
    /// </summary>
    /// <returns>False with zero characters written if the destination is too small; otherwise, true.</returns>
    /// <exception cref="FormatException">The numeric format is invalid.</exception>
    public bool TryFormat(
        Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null
    ) => IntegerFormatter.TryFormat(in this, false, destination, out charsWritten, format, provider);

    /// <summary>
    /// Formats the value into a UTF-8 byte span using the same formats as <see cref="ToString(String, IFormatProvider)"/>.
    /// </summary>
    /// <returns>False with zero bytes written if the destination is too small; otherwise, true.</returns>
    /// <exception cref="FormatException">The numeric format is invalid.</exception>
    public bool TryFormat(
        Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null
    ) => IntegerFormatter.TryFormat(in this, false, utf8Destination, out bytesWritten, format, provider);

    static UInt256 IParsable<UInt256>.Parse(string s, IFormatProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(s);
        return FromUpstream(CoreUInt256.ParseCore(s, NumberStyles.Integer, provider));
    }

    static bool IParsable<UInt256>.TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out UInt256 result)
    {
        if(s is null)
        {
            result = default;
            return false;
        }

        bool success = CoreUInt256.TryParseCore(s, NumberStyles.Integer, provider, out var parsed);
        result = FromUpstream(parsed);
        return success;
    }

    static UInt256 ISpanParsable<UInt256>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        => FromUpstream(CoreUInt256.ParseCore(s, NumberStyles.Integer, provider));

    static bool ISpanParsable<UInt256>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out UInt256 result)
    {
        bool success = CoreUInt256.TryParseCore(s, NumberStyles.Integer, provider, out var parsed);
        result = FromUpstream(parsed);
        return success;
    }
}
