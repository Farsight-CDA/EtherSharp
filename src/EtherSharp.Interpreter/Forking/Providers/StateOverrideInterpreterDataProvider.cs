using EtherSharp.Client;
using EtherSharp.Client.Modules.Query;
using EtherSharp.Interpreter.Runtime;
using EtherSharp.Query;
using EtherSharp.RPC.Transport;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Runtime.InteropServices;

namespace EtherSharp.Interpreter.Forking.Providers;

/// <summary>
/// Resolves interpreter state through state-override queries, with exact RPC fallback for nonce-search misses.
/// </summary>
/// <remarks>
/// One instance per fork, pinned to a numeric RPC height; fetches must be sequential.
/// Code/hash reads cannot share a batch with code overrides at the same address.
/// Nonce probes and precompile calls are isolated to prevent simulated state leaking between operations.
/// The client is borrowed; numeric pinning is not reorg-safe.
/// </remarks>
internal sealed class StateOverrideInterpreterDataProvider : IInterpreterDataProvider
{
    private enum CodeAccess
    {
        Any,
        Original,
        Override
    }

    private readonly IEtherClient _client;
    private readonly TargetHeight _targetHeight;
    private readonly RpcRequestOptions _requestOptions;
    private readonly byte _forwardPrefetchDistance;
    private readonly StorageCodePrefetchMode _storageCodePrefetchMode;
    private readonly HashSet<Address> _nonceProbeMisses = [];

    /// <summary>
    /// Creates a provider pinned to a numeric RPC block height.
    /// </summary>
    /// <param name="client">A client configured for state-override query execution.</param>
    /// <param name="targetHeight">The fixed RPC height used for all reads, including nonce fallback.</param>
    /// <param name="options">Data provider configuration.</param>
    /// <param name="requestOptions">Options applied to upstream requests.</param>
    internal StateOverrideInterpreterDataProvider(
        IEtherClient client,
        TargetHeight targetHeight,
        InterpreterDataProviderOptions options,
        RpcRequestOptions requestOptions
    )
    {
        _client = client;
        _targetHeight = targetHeight;
        _requestOptions = requestOptions;
        _forwardPrefetchDistance = options.ForwardPrefetchDistance;
        _storageCodePrefetchMode = Enum.IsDefined(options.PrefetchCodeFromStorage)
            ? options.PrefetchCodeFromStorage
            : throw new ArgumentOutOfRangeException(nameof(options), "Unsupported storage code prefetch mode.");
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<InterpreterDataResult>> FetchAsync(
        InterpreterContext context,
        HostRequestBatch batch
    )
    {
        if(batch.RequiredCount == 0)
        {
            return [];
        }

        if(batch.Required.Span is [HostRequest.Nonce onlyNonce])
        {
            return [await FetchNonceAsync(onlyNonce.Address)];
        }

        List<Address> nonceFallbacks = [];
        var requests = SelectRequests(batch, nonceFallbacks);
        List<InterpreterDataResult> resolved = [];
        if(requests.Count != 0)
        {
            var results = await _client.QueryAsync(
                BuildQuery(requests, nonceFallbacks),
                options: new CallOptions { TargetHeight = _targetHeight },
                requestOptions: _requestOptions
            );
            foreach(var values in results)
            {
                resolved.AddRange(values);
            }
        }

        if(nonceFallbacks.Count != 0)
        {
            resolved.AddRange(await Task.WhenAll(nonceFallbacks.Select(FetchNonceAsync)));
        }

        return resolved;
    }

    private async Task<InterpreterDataResult.Nonce> FetchNonceAsync(Address address)
        => new(address, await _client.GetTransactionCount(address, _targetHeight, _requestOptions));

    private List<HostRequest> SelectRequests(HostRequestBatch batch, List<Address> nonceFallbacks)
    {
        // Reserve original code first. The fork retries conflicting required overrides in a later batch.
        Dictionary<Address, CodeAccess> access = [];
        foreach(var request in batch.Required.Span)
        {
            if(request is HostRequest.Code or HostRequest.CodeHash or HostRequest.PrecompileCall)
            {
                access[request.GetAddress()] = CodeAccess.Original;
            }
        }

        List<HostRequest> selected = [with(batch.Length)];
        foreach(var request in batch.Required.Span)
        {
            if(request is HostRequest.Nonce nonce && _nonceProbeMisses.Contains(nonce.Address))
            {
                nonceFallbacks.Add(nonce.Address);
                continue;
            }

            AddRequest(request);
        }

        // If all required reads use nonce fallbacks, don't issue an eth_call just for prefetching.
        if(batch.Optional.IsEmpty || selected.Count == 0)
        {
            return selected;
        }

        foreach(var request in batch.Optional.Span)
        {
            if(request is HostRequest.Nonce or HostRequest.PrecompileCall || request.GetAddress() == IQuerier.StateOverride.Address)
            {
                continue;
            }

            AddRequest(request);
        }

        return selected;

        void AddRequest(HostRequest request)
        {
            var needed = request switch
            {
                HostRequest.Balance => CodeAccess.Any,
                HostRequest.Storage or HostRequest.Nonce => CodeAccess.Override,
                HostRequest.Code or HostRequest.CodeHash or HostRequest.PrecompileCall => CodeAccess.Original,
                _ => throw new NotSupportedException()
            };
            ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(access, request.GetAddress(), out _);
            if(current == CodeAccess.Any)
            {
                current = needed;
            }
            if(needed == CodeAccess.Any || current == needed)
            {
                selected.Add(request);
            }
        }
    }

    private QueryBuilder<IReadOnlyList<InterpreterDataResult>> BuildQuery(
        List<HostRequest> requests, List<Address> nonceFallbacks
    )
    {
        var queries = new QueryBuilder<IReadOnlyList<InterpreterDataResult>>();
        List<StorageBatchQuery.Read> storageReads = [];
        foreach(var request in requests)
        {
            switch(request)
            {
                case HostRequest.Balance balance:
                    queries.AddQuery(
                        IQuery.GetBalance(balance.Address),
                        value => [new InterpreterDataResult.Balance(balance.Address, value)]
                    );
                    break;
                case HostRequest.Code code:
                    queries.AddQuery(
                        IQuery.GetCode(code.Address),
                        value => [new InterpreterDataResult.Code(code.Address, value)]
                    );
                    break;
                case HostRequest.CodeHash codeHash:
                    queries.AddQuery(
                        IQuery.GetCodeHash(codeHash.Address),
                        value => [new InterpreterDataResult.CodeHash(codeHash.Address, Bytes32.FromBytes(value))]
                    );
                    break;
                case HostRequest.Storage slot:
                    bool prefetch = _storageCodePrefetchMode == StorageCodePrefetchMode.Full
                        || (_storageCodePrefetchMode == StorageCodePrefetchMode.Proxy && ProxyUtils.CodeStorageSlots.Contains(slot.Key));
                    storageReads.Add(new StorageBatchQuery.Read(slot, prefetch));
                    break;
                case HostRequest.Nonce nonce:
                    queries.AddQuery(
                        IQuery.WithCaller(nonce.Address, IQuery.Isolate(IQuery.GetNonce())),
                        result => ResolveNonce(nonce.Address, result, nonceFallbacks)
                    );
                    break;
                case HostRequest.PrecompileCall call:
                    queries.AddQuery(
                        IQuery.Isolate(IQuery.SafeCall(IContractCall.ForRawContractCall(call.Target, call.Value, call.Input))),
                        result => [ResolvePrecompileCall(call, result)]
                    );
                    break;
                default:
                    throw new NotSupportedException();
            }
        }

        if(storageReads.Count != 0)
        {
            queries.AddQuery(new StorageBatchQuery(storageReads, _forwardPrefetchDistance), static results => results);
        }

        return queries;
    }

    private IReadOnlyList<InterpreterDataResult> ResolveNonce(
        Address address, NonceSearchResult result, List<Address> nonceFallbacks
    )
    {
        switch(result)
        {
            case NonceSearchResult.Found found:
                return [new InterpreterDataResult.Nonce(address, found.Nonce)];
            case NonceSearchResult.NotFound:
                _nonceProbeMisses.Add(address);
                nonceFallbacks.Add(address);
                return [];
            default:
                throw new NotSupportedException();
        }
    }

    private static InterpreterDataResult.PrecompileCall ResolvePrecompileCall(
        HostRequest.PrecompileCall call, CallResult<ReadOnlyMemory<byte>> result
    ) => new(
        call.Caller, call.Target, call.Value, call.Input,
        result switch
        {
            CallResult<ReadOnlyMemory<byte>>.Success success => new TxCallResult(true, success.Value),
            CallResult<ReadOnlyMemory<byte>>.Reverted reverted => new TxCallResult(false, reverted.Data),
            CallResult<ReadOnlyMemory<byte>>.Malformed malformed => throw malformed.Exception,
        }
    );
}
