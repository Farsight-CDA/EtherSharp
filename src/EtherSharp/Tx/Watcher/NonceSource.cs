using EtherSharp.Types;

namespace EtherSharp.Tx.Watcher;

internal closed class NonceSource
{
    public readonly record struct Request(Address Sender, ulong StartNonce);

    public readonly record struct Snapshot(ulong BlockNumber, ulong[] Nonces);

    public abstract Task<Snapshot> ReadAsync(ReadOnlyMemory<Request> requests, CancellationToken cancellationToken);
}
