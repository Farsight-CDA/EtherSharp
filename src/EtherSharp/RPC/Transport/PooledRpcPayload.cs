using System.Buffers;

namespace EtherSharp.RPC.Transport;

/// <summary>
/// Serialized JSON-RPC request backed by a buffer rented from <see cref="ArrayPool{T}.Shared"/>.
/// Must be disposed exactly once, and only after the transport has finished reading it.
/// </summary>
internal readonly struct PooledRpcPayload(byte[] buffer, int length) : IDisposable
{
    private readonly byte[] _buffer = buffer;

    public int Length { get; } = length;

    public ReadOnlyMemory<byte> Memory
        => _buffer.AsMemory(0, Length);

    public byte[] ToArray()
        => _buffer.AsSpan(0, Length).ToArray();

    public void Dispose()
    {
        if(_buffer is not null)
        {
            ArrayPool<byte>.Shared.Return(_buffer);
        }
    }
}
