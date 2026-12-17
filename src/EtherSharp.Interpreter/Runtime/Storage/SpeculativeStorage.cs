using EtherSharp.Types;
using System.Buffers;

namespace EtherSharp.Interpreter.Runtime.Storage;

// Only writes from the current speculative frame are visible here.
internal ref struct SpeculativeStorage
{
    private readonly record struct Write(Bytes32 Key, Bytes32? Value);
    public readonly record struct Checkpoint(int Count);

    private Write[]? _writes;
    private int _count;

    public readonly Checkpoint CreateCheckpoint()
        => new Checkpoint(_count);

    public void Restore(Checkpoint checkpoint)
        => _count = checkpoint.Count;

    public readonly bool TryLoad(in Bytes32 key, out Bytes32? value)
    {
        for(int i = _count - 1; i >= 0; i--)
        {
            ref readonly var write = ref _writes![i];
            if(write.Key == key)
            {
                value = write.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    public void Store(in Bytes32 key, in Bytes32? value)
    {
        _writes ??= ArrayPool<Write>.Shared.Rent(8);
        if(_count == _writes.Length)
        {
            var larger = ArrayPool<Write>.Shared.Rent(_count * 2);
            _writes.CopyTo(larger, 0);
            ArrayPool<Write>.Shared.Return(_writes);
            _writes = larger;
        }

        _writes[_count++] = new Write(key, value);
    }

    public readonly void Dispose()
    {
        if(_writes is not null)
        {
            ArrayPool<Write>.Shared.Return(_writes);
        }
    }
}
