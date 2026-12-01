using EtherSharp.Types;
using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace EtherSharp.Crypto;

/// <summary>
/// Efficient implementation of the Keccak-256 hash algorithm.
/// </summary>
public readonly ref partial struct Keccak256
{
    private const int OUTPUT_LENGTH_BYTES = 32;
    private const int RATE_BYTES = 136;
    private const int MAX_STACKALLOC_BYTES = 1024;

    private static ReadOnlySpan<byte> EmptyDigest =>
    [
        0xC5, 0xD2, 0x46, 0x01, 0x86, 0xF7, 0x23, 0x3C,
        0x92, 0x7E, 0x7D, 0xB2, 0xDC, 0xC7, 0x03, 0xC0,
        0xE5, 0x00, 0xB6, 0x53, 0xCA, 0x82, 0x27, 0x3B,
        0x7B, 0xFA, 0xD8, 0x04, 0x5D, 0x85, 0xA4, 0x70
    ];

    private static ReadOnlySpan<ulong> KeccakRoundConstants =>
    [
        0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808aUL, 0x8000000080008000UL,
        0x000000000000808bUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
        0x000000000000008aUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000aUL,
        0x000000008000808bUL, 0x800000000000008bUL, 0x8000000000008089UL, 0x8000000000008003UL,
        0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800aUL, 0x800000008000000aUL,
        0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL
    ];

    private struct ColumnParity
    {
        public ulong C0, C1, C2, C3, C4;
    }

    private struct State
    {
        public ulong Lane00, Lane01, Lane02, Lane03, Lane04;
        public ulong Lane05, Lane06, Lane07, Lane08, Lane09;
        public ulong Lane10, Lane11, Lane12, Lane13, Lane14;
        public ulong Lane15, Lane16, Lane17, Lane18, Lane19;
        public ulong Lane20, Lane21, Lane22, Lane23, Lane24;
    }

    /// <summary>
    /// Hashes the input data and writes the resulting hash into the destination buffer.
    /// </summary>
    /// <param name="data"></param>
    /// <param name="destination"></param>
    /// <returns></returns>
    public static bool TryHashData(ReadOnlySpan<byte> data, Span<byte> destination)
    {
        if(destination.Length != OUTPUT_LENGTH_BYTES)
        {
            return false;
        }

        if(data.IsEmpty)
        {
            EmptyDigest.CopyTo(destination);
            return true;
        }

        State state = default;
        var tail = data.Length < RATE_BYTES
            ? data
            : AbsorbBlocks(ref state, data);
        WriteFinalHash(state, tail, destination);
        return true;
    }

    /// <summary>
    /// Hashes a 32-byte value and writes the resulting hash into the destination buffer.
    /// </summary>
    /// <param name="data">The 32-byte value to hash.</param>
    /// <param name="destination">The destination buffer for the hash.</param>
    /// <returns><see langword="true"/> when <paramref name="destination"/> is exactly 32 bytes long; otherwise, <see langword="false"/>.</returns>
    public static bool TryHashData(in Bytes32 data, Span<byte> destination)
        => TryHashData(data.DangerousGetReadOnlySpan(), destination);

    /// <summary>
    /// Hashes the input data and returns its Keccak-256 digest.
    /// </summary>
    /// <param name="data"></param>
    /// <returns></returns>
    /// <exception cref="NotSupportedException"></exception>
    public static Bytes32 HashData(ReadOnlySpan<byte> data)
    {
        Span<byte> outputBuffer = stackalloc byte[OUTPUT_LENGTH_BYTES];
        return !TryHashData(data, outputBuffer)
            ? throw new NotSupportedException()
            : Bytes32.FromBytes(outputBuffer);
    }

    /// <summary>
    /// Hashes a 32-byte value.
    /// </summary>
    /// <param name="data">The 32-byte value to hash.</param>
    /// <returns>The resulting Keccak-256 hash.</returns>
    public static Bytes32 HashData(in Bytes32 data)
        => HashData(data.DangerousGetReadOnlySpan());

    /// <summary>
    /// Hashes the UTF-8 representation of a string.
    /// </summary>
    /// <param name="data">String to hash as UTF-8.</param>
    /// <returns>The resulting Keccak-256 hash.</returns>
    public static Bytes32 HashData(string data)
    {
        ArgumentNullException.ThrowIfNull(data);

        int byteCount = Encoding.UTF8.GetByteCount(data);
        byte[]? rented = null;
        var utf8Bytes = byteCount <= MAX_STACKALLOC_BYTES
            ? stackalloc byte[byteCount]
            : (rented = ArrayPool<byte>.Shared.Rent(byteCount));

        try
        {
            int bytesWritten = Encoding.UTF8.GetBytes(data, utf8Bytes);
            return HashData(utf8Bytes[..bytesWritten]);
        }
        finally
        {
            if(rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static ReadOnlySpan<byte> AbsorbBlocks(ref State state, ReadOnlySpan<byte> data)
    {
        if(data.Length < RATE_BYTES)
        {
            return data;
        }

        // A local state lets the JIT keep lanes in registers across rounds.
        var current = state;
        do
        {
            AbsorbBlock(ref current, data[..RATE_BYTES]);
            data = data[RATE_BYTES..];
        }
        while(data.Length >= RATE_BYTES);

        state = current;
        return data;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AbsorbBlock(ref State state, ReadOnlySpan<byte> block)
    {
        state.Lane00 ^= BinaryPrimitives.ReadUInt64LittleEndian(block);
        state.Lane01 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[8..]);
        state.Lane02 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[16..]);
        state.Lane03 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[24..]);
        state.Lane04 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[32..]);
        state.Lane05 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[40..]);
        state.Lane06 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[48..]);
        state.Lane07 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[56..]);
        state.Lane08 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[64..]);
        state.Lane09 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[72..]);
        state.Lane10 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[80..]);
        state.Lane11 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[88..]);
        state.Lane12 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[96..]);
        state.Lane13 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[104..]);
        state.Lane14 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[112..]);
        state.Lane15 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[120..]);
        state.Lane16 ^= BinaryPrimitives.ReadUInt64LittleEndian(block[128..]);

        ColumnParity parity;
        parity.C0 = state.Lane00 ^ state.Lane05 ^ state.Lane10 ^ state.Lane15 ^ state.Lane20;
        parity.C1 = state.Lane01 ^ state.Lane06 ^ state.Lane11 ^ state.Lane16 ^ state.Lane21;
        parity.C2 = state.Lane02 ^ state.Lane07 ^ state.Lane12 ^ state.Lane17 ^ state.Lane22;
        parity.C3 = state.Lane03 ^ state.Lane08 ^ state.Lane13 ^ state.Lane18 ^ state.Lane23;
        parity.C4 = state.Lane04 ^ state.Lane09 ^ state.Lane14 ^ state.Lane19 ^ state.Lane24;

        ref ulong roundConstants = ref MemoryMarshal.GetReference(KeccakRoundConstants);
        for(nint round = 0; round < 22; round += 2)
        {
            Round(in state, out var scratch, ref parity, Unsafe.Add(ref roundConstants, round));
            Round(in scratch, out state, ref parity, Unsafe.Add(ref roundConstants, round + 1));
        }

        // Separate the last pair so finalization can drop unused output lanes.
        Round(in state, out var lastScratch, ref parity, KeccakRoundConstants[22]);
        Round(in lastScratch, out state, ref parity, KeccakRoundConstants[23]);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void WriteFinalHash(State state, ReadOnlySpan<byte> tail, Span<byte> output)
    {
        // Keccak pad10*1 always adds a block when the input ends on a rate boundary.
        Span<byte> finalBlock = stackalloc byte[RATE_BYTES];
        finalBlock.Clear();
        tail.CopyTo(finalBlock);
        finalBlock[tail.Length] = 0x01;
        finalBlock[^1] |= 0x80;
        AbsorbBlock(ref state, finalBlock);

        BinaryPrimitives.WriteUInt64LittleEndian(output, state.Lane00);
        BinaryPrimitives.WriteUInt64LittleEndian(output[8..], state.Lane01);
        BinaryPrimitives.WriteUInt64LittleEndian(output[16..], state.Lane02);
        BinaryPrimitives.WriteUInt64LittleEndian(output[24..], state.Lane03);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Round(in State input, out State output, ref ColumnParity parity, ulong roundConstant)
    {
        ulong d0 = parity.C4 ^ BitOperations.RotateLeft(parity.C1, 1);
        ulong d1 = parity.C0 ^ BitOperations.RotateLeft(parity.C2, 1);
        ulong d2 = parity.C1 ^ BitOperations.RotateLeft(parity.C3, 1);
        ulong d3 = parity.C2 ^ BitOperations.RotateLeft(parity.C4, 1);
        ulong d4 = parity.C3 ^ BitOperations.RotateLeft(parity.C0, 1);

        // Gather each rotated row, apply chi, and carry the column parities to the next round.
        ulong b0 = input.Lane00 ^ d0;
        ulong b1 = BitOperations.RotateLeft(input.Lane06 ^ d1, 44);
        ulong b2 = BitOperations.RotateLeft(input.Lane12 ^ d2, 43);
        ulong b3 = BitOperations.RotateLeft(input.Lane18 ^ d3, 21);
        ulong b4 = BitOperations.RotateLeft(input.Lane24 ^ d4, 14);
        output.Lane00 = b0 ^ (~b1 & b2) ^ roundConstant;
        parity.C0 = output.Lane00;
        output.Lane01 = b1 ^ (~b2 & b3);
        parity.C1 = output.Lane01;
        output.Lane02 = b2 ^ (~b3 & b4);
        parity.C2 = output.Lane02;
        output.Lane03 = b3 ^ (~b4 & b0);
        parity.C3 = output.Lane03;
        output.Lane04 = b4 ^ (~b0 & b1);
        parity.C4 = output.Lane04;

        b0 = BitOperations.RotateLeft(input.Lane03 ^ d3, 28);
        b1 = BitOperations.RotateLeft(input.Lane09 ^ d4, 20);
        b2 = BitOperations.RotateLeft(input.Lane10 ^ d0, 3);
        b3 = BitOperations.RotateLeft(input.Lane16 ^ d1, 45);
        b4 = BitOperations.RotateLeft(input.Lane22 ^ d2, 61);
        output.Lane05 = b0 ^ (~b1 & b2);
        parity.C0 ^= output.Lane05;
        output.Lane06 = b1 ^ (~b2 & b3);
        parity.C1 ^= output.Lane06;
        output.Lane07 = b2 ^ (~b3 & b4);
        parity.C2 ^= output.Lane07;
        output.Lane08 = b3 ^ (~b4 & b0);
        parity.C3 ^= output.Lane08;
        output.Lane09 = b4 ^ (~b0 & b1);
        parity.C4 ^= output.Lane09;

        b0 = BitOperations.RotateLeft(input.Lane01 ^ d1, 1);
        b1 = BitOperations.RotateLeft(input.Lane07 ^ d2, 6);
        b2 = BitOperations.RotateLeft(input.Lane13 ^ d3, 25);
        b3 = BitOperations.RotateLeft(input.Lane19 ^ d4, 8);
        b4 = BitOperations.RotateLeft(input.Lane20 ^ d0, 18);
        output.Lane10 = b0 ^ (~b1 & b2);
        parity.C0 ^= output.Lane10;
        output.Lane11 = b1 ^ (~b2 & b3);
        parity.C1 ^= output.Lane11;
        output.Lane12 = b2 ^ (~b3 & b4);
        parity.C2 ^= output.Lane12;
        output.Lane13 = b3 ^ (~b4 & b0);
        parity.C3 ^= output.Lane13;
        output.Lane14 = b4 ^ (~b0 & b1);
        parity.C4 ^= output.Lane14;

        b0 = BitOperations.RotateLeft(input.Lane04 ^ d4, 27);
        b1 = BitOperations.RotateLeft(input.Lane05 ^ d0, 36);
        b2 = BitOperations.RotateLeft(input.Lane11 ^ d1, 10);
        b3 = BitOperations.RotateLeft(input.Lane17 ^ d2, 15);
        b4 = BitOperations.RotateLeft(input.Lane23 ^ d3, 56);
        output.Lane15 = b0 ^ (~b1 & b2);
        parity.C0 ^= output.Lane15;
        output.Lane16 = b1 ^ (~b2 & b3);
        parity.C1 ^= output.Lane16;
        output.Lane17 = b2 ^ (~b3 & b4);
        parity.C2 ^= output.Lane17;
        output.Lane18 = b3 ^ (~b4 & b0);
        parity.C3 ^= output.Lane18;
        output.Lane19 = b4 ^ (~b0 & b1);
        parity.C4 ^= output.Lane19;

        b0 = BitOperations.RotateLeft(input.Lane02 ^ d2, 62);
        b1 = BitOperations.RotateLeft(input.Lane08 ^ d3, 55);
        b2 = BitOperations.RotateLeft(input.Lane14 ^ d4, 39);
        b3 = BitOperations.RotateLeft(input.Lane15 ^ d0, 41);
        b4 = BitOperations.RotateLeft(input.Lane21 ^ d1, 2);
        output.Lane20 = b0 ^ (~b1 & b2);
        parity.C0 ^= output.Lane20;
        output.Lane21 = b1 ^ (~b2 & b3);
        parity.C1 ^= output.Lane21;
        output.Lane22 = b2 ^ (~b3 & b4);
        parity.C2 ^= output.Lane22;
        output.Lane23 = b3 ^ (~b4 & b0);
        parity.C3 ^= output.Lane23;
        output.Lane24 = b4 ^ (~b0 & b1);
        parity.C4 ^= output.Lane24;
    }
}
