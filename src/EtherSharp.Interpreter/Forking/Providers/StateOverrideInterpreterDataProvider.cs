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
        var requests = batch.Required;
        if(requests.IsEmpty)
        {
            return [];
        }

        if(requests.Length == 1 && requests.Span[0] is HostRequest.Nonce onlyNonce)
        {
            return
            [
                new InterpreterDataResult.Nonce(
                    onlyNonce.Address,
                    await _client.GetTransactionCount(onlyNonce.Address, _targetHeight, _requestOptions)
                )
            ];
        }

        Dictionary<Address, List<HostRequest>> requestsByAddress = [];
        foreach(var request in requests.Span)
        {
            ref var group = ref CollectionsMarshal.GetValueRefOrAddDefault(requestsByAddress, request.GetAddress(), out _);
            (group ??= []).Add(request);
        }

        List<IQuery<List<InterpreterDataResult>>> queryBatch = [];
        List<StorageBatchQuery.Read> storageReads = [];
        List<Address> nonceFallbacks = [];

        foreach(var (address, group) in requestsByAddress)
        {
            // Native precompiles cannot execute the helper code installed by WithCaller either.
            bool requiresOriginalCode = group.Any(static request => request is
                HostRequest.Code or HostRequest.CodeHash or HostRequest.PrecompileCall
            );
            var queries = new QueryBuilder<InterpreterDataResult[]>();
            foreach(var request in group)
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
                        if(requiresOriginalCode)
                        {
                            continue;
                        }

                        bool prefetch = _storageCodePrefetchMode == StorageCodePrefetchMode.Full
                            || (_storageCodePrefetchMode == StorageCodePrefetchMode.Proxy && ProxyUtils.CodeStorageSlots.Contains(slot.Key));
                        storageReads.Add(new StorageBatchQuery.Read(slot, prefetch));
                        break;
                    case HostRequest.Nonce nonce:
                        if(_nonceProbeMisses.Contains(nonce.Address))
                        {
                            nonceFallbacks.Add(nonce.Address);
                            break;
                        }

                        if(requiresOriginalCode)
                        {
                            continue;
                        }

                        queries.AddQuery(
                            IQuery.Isolate(IQuery.GetNonce()),
                            result =>
                            {
                                switch(result)
                                {
                                    case NonceSearchResult.Found found:
                                        return [new InterpreterDataResult.Nonce(nonce.Address, found.Nonce)];
                                    case NonceSearchResult.NotFound:
                                        _nonceProbeMisses.Add(nonce.Address);
                                        nonceFallbacks.Add(nonce.Address);
                                        return [];
                                    default:
                                        throw new NotSupportedException();
                                }
                            }
                        );
                        break;
                    case HostRequest.PrecompileCall call:
                        queries.AddQuery(
                            IQuery.Isolate(
                                IQuery.SafeCall(IContractCall.ForRawContractCall(call.Target, call.Value, call.Input))
                            ),
                            result =>
                            [
                                new InterpreterDataResult.PrecompileCall(
                                    call.Caller, call.Target, call.Value, call.Input,
                                    result switch
                                    {
                                        CallResult<ReadOnlyMemory<byte>>.Success success => new TxCallResult(true, success.Value),
                                        CallResult<ReadOnlyMemory<byte>>.Reverted reverted => new TxCallResult(false, reverted.Data),
                                        CallResult<ReadOnlyMemory<byte>>.Malformed malformed => throw malformed.Exception,
                                    }
                                )
                            ]
                        );
                        break;
                    default:
                        throw new NotSupportedException();
                }
            }

            if(queries.Queries.Count != 0)
            {
                var query = requiresOriginalCode ? queries : IQuery.WithCaller(address, queries);
                queryBatch.Add(query.Map(static results => results.SelectMany(static result => result).ToList()));
            }
        }

        if(storageReads.Count != 0)
        {
            queryBatch.Add(new StorageBatchQuery(storageReads, _forwardPrefetchDistance));
        }

        List<InterpreterDataResult> resolved = [];
        if(queryBatch.Count != 0)
        {
            var queryResults = await _client.QueryAsync(
                IQuery.Range(queryBatch),
                options: new CallOptions { TargetHeight = _targetHeight },
                requestOptions: _requestOptions
            );
            resolved.AddRange(
                queryResults.SelectMany(static results => results)
            );
        }

        if(nonceFallbacks.Count != 0)
        {
            var results = await Task.WhenAll(nonceFallbacks.Select(async address => new InterpreterDataResult.Nonce(
                address,
                await _client.GetTransactionCount(address, _targetHeight, _requestOptions)
            )));
            resolved.AddRange(results);
        }

        return resolved;
    }
}
