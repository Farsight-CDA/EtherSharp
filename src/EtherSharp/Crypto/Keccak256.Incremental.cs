namespace EtherSharp.Crypto;

public readonly ref partial struct Keccak256
{
    /// <summary>
    /// Computes Keccak-256 over successive chunks of data.
    /// </summary>
    public sealed class Incremental
    {
        private readonly byte[] _tail = new byte[RATE_BYTES];
        private State _state;
        private int _tailLength;

        /// <summary>
        /// Appends data to the current hash input.
        /// </summary>
        public void AppendData(ReadOnlySpan<byte> data)
        {
            if(_tailLength != 0)
            {
                int take = Math.Min(RATE_BYTES - _tailLength, data.Length);
                data[..take].CopyTo(_tail.AsSpan(_tailLength));
                _tailLength += take;
                if(_tailLength < RATE_BYTES)
                {
                    return;
                }

                _ = AbsorbBlocks(ref _state, _tail);
                data = data[take..];
            }

            var tail = AbsorbBlocks(ref _state, data);
            tail.CopyTo(_tail);
            _tailLength = tail.Length;
        }

        /// <summary>
        /// Writes the hash of all data appended so far. Further appends continue from the same input.
        /// </summary>
        /// <param name="destination">The 32-byte destination for the digest.</param>
        /// <exception cref="ArgumentOutOfRangeException">The destination is not exactly 32 bytes long.</exception>
        public void GetCurrentHash(Span<byte> destination)
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(destination.Length, OUTPUT_LENGTH_BYTES, nameof(destination));
            WriteFinalHash(_state, _tail.AsSpan(0, _tailLength), destination);
        }
    }
}
