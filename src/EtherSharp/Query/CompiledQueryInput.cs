using EtherSharp.Numerics;
using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Query;

internal sealed class CompiledQueryInput<T>(
    Address to,
    UInt256 value,
    ReadOnlyMemory<byte> data,
    IQuery<T> query,
    QueryPlan plan
) : TxInput(to, value, data), ITxInput<T>
{
    private readonly IQuery<T> _query = query;
    private readonly QueryPlan _plan = plan;

    public T ReadResultFrom(ReadOnlyMemory<byte> data)
        => _plan.ReadResult(_query, data);
}
