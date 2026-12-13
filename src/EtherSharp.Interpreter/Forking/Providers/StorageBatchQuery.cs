using EtherSharp.Common.Exceptions;
using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Query;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Interpreter.Forking.Providers;

internal sealed class StorageBatchQuery : IQuery<List<InterpreterDataResult>>
{
    public readonly record struct Read(HostRequest.Storage Slot, bool Prefetch);

    private const int READ_LENGTH = Address.BYTES_LENGTH + 1 + Bytes32.BYTE_LENGTH;
    private static readonly AccountOverride _delegate = new AccountOverride(code: IQuerierDelegate.Code.Runtime.ByteCode);

    private readonly List<Read> _reads;
    private readonly byte _distance;
    private readonly IQuery<List<InterpreterDataResult>> _query;

    int IQuery.OperationCount => _query.OperationCount;

    public StorageBatchQuery(List<Read> reads, byte distance)
    {
        _reads = reads;
        _distance = distance;
        _query = IQuery.FlashCall(
            IInterpreterDataProviderContract.Code.Runtime,
            IFlashCall.ForRawFlashCall(0, Encode(), Decode)
        );
    }

    void IQuery.AddTo(IQueryPlan plan)
    {
        // The delegate calls inside the flash call aren't visible to the Querier trimmer.
        plan.AddRequirements(null, null, true, [QueryOperationId.ReadStorage]);
        foreach(var read in _reads)
        {
            plan.AddStateOverride(read.Slot.Address, _delegate);
        }
        plan.Add(_query);
    }

    List<InterpreterDataResult> IQuery<List<InterpreterDataResult>>.ReadResultFrom(
        params scoped ReadOnlySpan<ReadOnlyMemory<byte>> queryResults
    ) => _query.ReadResultFrom(queryResults);

    // See InterpreterDataProvider.yul for the packed request and response layouts.
    private byte[] Encode()
    {
        byte[] data = new byte[checked(1 + (_reads.Count * READ_LENGTH))];
        data[0] = _distance;
        var buffer = data.AsSpan(1);
        foreach(var (slot, prefetch) in _reads)
        {
            slot.Address.CopyTo(buffer);
            buffer[Address.BYTES_LENGTH] = prefetch ? (byte) 1 : (byte) 0;
            slot.Key.CopyTo(buffer[(Address.BYTES_LENGTH + 1)..]);
            buffer = buffer[READ_LENGTH..];
        }
        return data;
    }

    private List<InterpreterDataResult> Decode(ReadOnlyMemory<byte> data)
    {
        List<InterpreterDataResult> results = [];
        List<EVMRuntimeCode> runtimes = [];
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

    private static EVMRuntimeCode? ReadCode(ref ReadOnlyMemory<byte> buffer, List<EVMRuntimeCode> runtimes)
    {
        int length = BinaryPrimitives.ReadInt32BigEndian(buffer.Span);
        buffer = buffer[sizeof(int)..];
        switch(length)
        {
            case 0:
                return EVMRuntimeCode.Empty;
            case -1:
                return null;
            case < -1:
                return runtimes[-2 - length];
        }

        var code = new EVMRuntimeCode(buffer[..length]);
        buffer = buffer[length..];
        runtimes.Add(code);
        return code;
    }
}
