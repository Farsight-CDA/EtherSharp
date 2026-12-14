using EtherSharp.Common.Exceptions;
using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Query;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Interpreter.Forking.Providers;

// One operation per eth_call: transient code references are local to this result.
internal sealed class StorageBatchQuery(List<StorageBatchQuery.Read> reads, byte distance)
    : IQueryOperation, IQuery<List<InterpreterDataResult>>
{
    public readonly record struct Read(HostRequest.Storage Slot, bool Prefetch);

    private const QueryOperationId READ_STORAGE_BATCH = (QueryOperationId) 33;
    private const int HEADER_LENGTH = 2 + sizeof(int);
    private const int READ_LENGTH = Address.BYTES_LENGTH + 1 + Bytes32.BYTE_LENGTH;
    private static readonly AccountOverride _delegate = new AccountOverride(code: IQuerierDelegate.Code.Runtime.ByteCode);

    private readonly List<Read> _reads = reads;
    private readonly byte _distance = distance;

    public QueryOperationId OperationId => READ_STORAGE_BATCH;
    public UInt256 EthValue => UInt256.Zero;

    void IQuery.AddTo(IQueryPlan plan)
    {
        // The delegate calls inside ReadStorageBatch aren't visible to the Querier trimmer.
        plan.AddRequirements(null, null, true, [QueryOperationId.ReadStorage]);
        foreach(var read in _reads)
        {
            plan.AddStateOverride(read.Slot.Address, _delegate);
        }
        plan.AddOperation(this);
    }

    public int GetCallDataLength(QueryEncodingContext context)
        => checked(HEADER_LENGTH + (_reads.Count * READ_LENGTH));

    // See ReadStorageBatch in Querier.yul for the packed request and response layouts.
    public void Encode(Span<byte> buffer, QueryEncodingContext context)
    {
        buffer[0] = (byte) OperationId;
        buffer[1] = _distance;
        BinaryPrimitives.WriteInt32BigEndian(buffer[2..], _reads.Count);
        buffer = buffer[HEADER_LENGTH..];
        foreach(var (slot, prefetch) in _reads)
        {
            slot.Address.CopyTo(buffer);
            buffer[Address.BYTES_LENGTH] = prefetch ? (byte) 1 : (byte) 0;
            slot.Key.CopyTo(buffer[(Address.BYTES_LENGTH + 1)..]);
            buffer = buffer[READ_LENGTH..];
        }
    }

    public int ParseResultLength(ReadOnlySpan<byte> resultData)
        => checked(sizeof(int) + BinaryPrimitives.ReadInt32BigEndian(resultData));

    List<InterpreterDataResult> IQuery<List<InterpreterDataResult>>.ReadResultFrom(
        params scoped ReadOnlySpan<ReadOnlyMemory<byte>> queryResults
    )
    {
        var data = queryResults[0][sizeof(int)..];
        List<InterpreterDataResult> results = [];
        List<EvmRuntimeCode> runtimes = [];
        var buffer = data;
        foreach(var (slot, prefetch) in _reads)
        {
            var first = ReadWord(ref buffer);
            results.Add(new InterpreterDataResult.Storage(slot.Address, slot.Key, first));
            for(int offset = 1; offset <= _distance; offset++)
            {
                var key = (Bytes32) unchecked((UInt256) slot.Key + (uint) offset);
                results.Add(new InterpreterDataResult.Storage(slot.Address, key, ReadWord(ref buffer)));
            }

            if(prefetch && ReadCode(ref buffer, runtimes) is { } code)
            {
                results.Add(new InterpreterDataResult.Code(Address.FromRightAligned(first), code));
            }
        }

        return !buffer.IsEmpty
            ? throw new CallParsingException.RemainingReturnDataException(data, data.Length - buffer.Length)
            : results;
    }

    private static Bytes32 ReadWord(ref ReadOnlyMemory<byte> buffer)
    {
        var value = Bytes32.FromBytes(buffer.Span[..Bytes32.BYTE_LENGTH]);
        buffer = buffer[Bytes32.BYTE_LENGTH..];
        return value;
    }

    private static EvmRuntimeCode? ReadCode(ref ReadOnlyMemory<byte> buffer, List<EvmRuntimeCode> runtimes)
    {
        int length = BinaryPrimitives.ReadInt32BigEndian(buffer.Span);
        buffer = buffer[sizeof(int)..];
        switch(length)
        {
            case 0:
                return EvmRuntimeCode.Empty;
            case -1:
                return null;
            case < -1:
                return runtimes[-2 - length];
        }

        var code = new EvmRuntimeCode(buffer[..length]);
        buffer = buffer[length..];
        runtimes.Add(code);
        return code;
    }
}
