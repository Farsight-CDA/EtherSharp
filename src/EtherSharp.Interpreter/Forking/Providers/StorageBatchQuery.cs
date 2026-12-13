using EtherSharp.Common.Exceptions;
using EtherSharp.Contract;
using EtherSharp.Query;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Interpreter.Forking.Providers;

internal sealed class StorageBatchQuery : IQuery<List<InterpreterDataResult>>
{
    public readonly record struct Group(Address Account, Bytes32[] Keys, int PrefetchCount);

    private const int GROUP_HEADER_LENGTH = Address.BYTES_LENGTH + (2 * sizeof(int));
    private const int READ_STORAGE_LENGTH = 1 + Bytes32.BYTE_LENGTH;
    private static readonly AccountOverride _delegate = new AccountOverride(code: IQuerierDelegate.Code.Runtime.ByteCode);

    private readonly List<Group> _groups;
    private readonly IQuery<List<InterpreterDataResult>> _query;

    int IQuery.OperationCount => _query.OperationCount;

    public StorageBatchQuery(List<Group> groups)
    {
        _groups = groups;
        _query = IQuery.FlashCall(
            IInterpreterDataProviderContract.Code.Runtime,
            IFlashCall.ForRawFlashCall(0, Encode(), Decode)
        );
    }

    void IQuery.AddTo(IQueryPlan plan)
    {
        // The delegate calls inside the flash call aren't visible to the Querier trimmer.
        plan.AddRequirements(null, null, true, [QueryOperationId.ReadStorage]);
        foreach(var group in _groups)
        {
            plan.AddStateOverride(group.Account, _delegate);
        }
        plan.Add(_query);
    }

    List<InterpreterDataResult> IQuery<List<InterpreterDataResult>>.ReadResultFrom(
        params scoped ReadOnlySpan<ReadOnlyMemory<byte>> queryResults
    ) => _query.ReadResultFrom(queryResults);

    private byte[] Encode()
    {
        int length = 0;
        foreach(var group in _groups)
        {
            length = checked(length + GROUP_HEADER_LENGTH
                + IQuerierDelegate.Functions.Query.GetCallDataLength(group.Keys.Length * READ_STORAGE_LENGTH));
        }

        byte[] data = new byte[length];
        var buffer = data.AsSpan();
        foreach(var (account, keys, prefetchCount) in _groups)
        {
            account.CopyTo(buffer);
            BinaryPrimitives.WriteInt32BigEndian(buffer[Address.BYTES_LENGTH..], keys.Length);
            BinaryPrimitives.WriteInt32BigEndian(buffer[(Address.BYTES_LENGTH + sizeof(int))..], prefetchCount);
            buffer = buffer[GROUP_HEADER_LENGTH..];

            var operations = new IQueryOperation[keys.Length];
            for(int i = 0; i < keys.Length; i++)
            {
                operations[i] = (IQueryOperation) IQuery.ReadStorage(keys[i]);
            }
            int size = IQuerierDelegate.Functions.Query.GetCallDataLength(keys.Length * READ_STORAGE_LENGTH);
            IQuerierDelegate.Functions.Query.Encode(buffer[..size], operations, default);
            buffer = buffer[size..];
        }
        return data;
    }

    private List<InterpreterDataResult> Decode(ReadOnlyMemory<byte> data)
    {
        List<InterpreterDataResult> results = [];
        var buffer = data;
        foreach(var (account, keys, prefetchCount) in _groups)
        {
            var values = buffer.Span[..(keys.Length * Bytes32.BYTE_LENGTH)];
            buffer = buffer[values.Length..];
            for(int i = 0; i < keys.Length; i++)
            {
                var value = Bytes32.FromBytes(values.Slice(i * Bytes32.BYTE_LENGTH, Bytes32.BYTE_LENGTH));
                results.Add(new InterpreterDataResult.Storage(account, keys[i], value));
                if(i >= prefetchCount)
                {
                    continue;
                }

                int length = BinaryPrimitives.ReadInt32BigEndian(buffer.Span);
                buffer = buffer[sizeof(int)..];
                if(length == -1)
                {
                    continue;
                }
                results.Add(new InterpreterDataResult.Code(Address.FromRightAligned(value), new EVMRuntimeCode(buffer[..length])));
                buffer = buffer[length..];
            }
        }

        return !buffer.IsEmpty
            ? throw new CallParsingException.RemainingReturnDataException(data, data.Length - buffer.Length)
            : results;
    }
}
