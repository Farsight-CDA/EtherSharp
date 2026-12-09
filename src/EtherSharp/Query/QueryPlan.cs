using EtherSharp.Common.Exceptions;
using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Runtime.InteropServices;

namespace EtherSharp.Query;

internal sealed class QueryPlan(
    int capacity = 0,
    IReadOnlyDictionary<Address, AccountOverride>? callerStateOverrides = null
) : IQueryPlan
{
    private readonly List<IQueryOperation> _queries = [with(capacity)];
    private readonly List<QueryOperationId> _requiredOperationIds = [];
    private readonly IReadOnlyDictionary<Address, AccountOverride>? _callerStateOverrides = callerStateOverrides;

    private Dictionary<Address, AccountOverride>? _stateOverrides;
    private Dictionary<Address, EVMRuntimeCode>? _flashCodes;

    public IReadOnlyList<IQueryOperation> Queries
        => _queries;

    public int Count
        => _queries.Count;

    public IReadOnlyDictionary<Address, AccountOverride>? StateOverrides
        => _stateOverrides ?? _callerStateOverrides;

    public IReadOnlyDictionary<Address, EVMRuntimeCode>? FlashCodes
        => _flashCodes;

    public bool RequiresQuerierStateOverride { get; private set; }

    public UInt256 EthValue { get; private set; }

    public ReadOnlySpan<QueryOperationId> RequiredOperationIds
        => CollectionsMarshal.AsSpan(_requiredOperationIds);

    public void AddOperation(IQueryOperation query)
    {
        AddRequiredOperation(query.OperationId);
        _queries.Add(query);
        EthValue += query.EthValue;
    }

    public void Add(IQuery query)
        => query.AddTo(this);

    public void RequireQuerierStateOverride()
        => RequiresQuerierStateOverride = true;

    public int GetCallDataLength(QueryEncodingContext context)
    {
        int length = 0;
        foreach(var query in _queries)
        {
            length = checked(length + query.GetCallDataLength(context));
        }

        return length;
    }

    public void AddStateOverride(in Address address, AccountOverride accountOverride)
    {
        var stateOverrides = EnsureStateOverrides();

        ref var existingOverride = ref CollectionsMarshal.GetValueRefOrAddDefault(stateOverrides, address, out bool exists);
        if(exists)
        {
            if(existingOverride != accountOverride)
            {
                throw new InvalidOperationException($"Queries require conflicting state overrides for {address}.");
            }

            return;
        }

        existingOverride = accountOverride;
    }

    public EVMRuntimeCode CreateRuntime(bool usesStateOverrides)
    {
        var runtime = QuerierCodeBuilder.CreateRuntime(RequiredOperationIds, usesStateOverrides);

        // Without state overrides the Querier deploys flash code before running any operation instead.
        if(usesStateOverrides && _flashCodes is { } flashCodes)
        {
            foreach(var (address, flashCode) in flashCodes)
            {
                AddStateOverride(
                    address,
                    new AccountOverride(balance: UInt256.Zero, nonce: 1, code: flashCode.ByteCode)
                );
            }
        }

        // WithCaller delegates calls to the Querier at its fixed address.
        if(RequiresQuerierStateOverride)
        {
            AddStateOverride(
                IQuerier.StateOverride.Address,
                new AccountOverride(balance: UInt256.Zero, nonce: 1, code: runtime.ByteCode)
            );
        }

        return runtime;
    }

    public T ReadResult<T>(IQuery<T> query, ReadOnlyMemory<byte> output)
    {
        var outputs = new ReadOnlyMemory<byte>[_queries.Count];
        var buffer = output;

        for(int i = 0; i < _queries.Count; i++)
        {
            var operation = _queries[i];
            int sliceLength = operation.ParseResultLength(buffer.Span);
            outputs[i] = buffer[..sliceLength];
            buffer = buffer[sliceLength..];
        }

        return buffer.Length > 0
            ? throw new CallParsingException.RemainingReturnDataException(
                output,
                output.Length - buffer.Length
            )
            : query.ReadResultFrom(outputs);
    }

    public void AddFlashCode(in Address stateOverrideAddress, EVMRuntimeCode runtimeCode)
        => (_flashCodes ??= []).TryAdd(stateOverrideAddress, runtimeCode);

    public void AddRequirements(
        IReadOnlyDictionary<Address, AccountOverride>? stateOverrides,
        IReadOnlyDictionary<Address, EVMRuntimeCode>? flashCodes,
        bool requiresQuerierStateOverride,
        ReadOnlySpan<QueryOperationId> requiredOperationIds
    )
    {
        if(stateOverrides is not null)
        {
            foreach(var (address, accountOverride) in stateOverrides)
            {
                AddStateOverride(address, accountOverride);
            }
        }

        if(flashCodes is not null)
        {
            foreach(var (stateOverrideAddress, runtimeCode) in flashCodes)
            {
                AddFlashCode(stateOverrideAddress, runtimeCode);
            }
        }

        if(requiresQuerierStateOverride)
        {
            RequireQuerierStateOverride();
        }

        foreach(var operationId in requiredOperationIds)
        {
            AddRequiredOperation(operationId);
        }
    }

    private void AddRequiredOperation(QueryOperationId operationId)
    {
        if(!_requiredOperationIds.Contains(operationId))
        {
            _requiredOperationIds.Add(operationId);
        }
    }

    private Dictionary<Address, AccountOverride> EnsureStateOverrides()
        => _stateOverrides ??= _callerStateOverrides is null
            ? []
#pragma warning disable IDE0028 // Rider misreports [with(...)] here as a syntax error
            // ReSharper disable once UseCollectionExpression
            : new Dictionary<Address, AccountOverride>(_callerStateOverrides);
#pragma warning restore IDE0028
}
