using EtherSharp.Client;
using EtherSharp.Client.Services.TxPublisher;
using EtherSharp.Common.Exceptions;
using EtherSharp.Numerics;
using EtherSharp.RPC.Transport;
using EtherSharp.RPC.Transport.Json;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Text.Json.Serialization;

namespace EtherSharp.RPC.Modules.Eth;

internal sealed class EthRpcModule(RpcClient rpcClient, IRPCTransport rpcTransport, CallGasLimitSettings callGasLimitSettings) : IEthRpcModule
{
    private readonly RpcClient _rpcClient = rpcClient;
    private readonly IRPCTransport _rpcTransport = rpcTransport;
    private readonly CallGasLimitSettings _callGasLimitSettings = callGasLimitSettings;

    public async Task<ulong> ChainIdAsync(RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<ulong>("eth_chainId", TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<ulong>.Success result => result.Result,
            RpcResult<ulong>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<ulong>.Null => throw new RpcNullResultException("eth_chainId"),
        };

    public async Task<ulong> BlockNumberAsync(RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<ulong>("eth_blockNumber", TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<ulong>.Success result => result.Result,
            RpcResult<ulong>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<ulong>.Null => throw new RpcNullResultException("eth_blockNumber"),
        };

    public Task<UInt256> GetBalanceAsync(in Address address, TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var addressValue = address;
        return GetBalanceCoreAsync(addressValue, targetHeight, requestOptions, cancellationToken);
    }

    private async Task<UInt256> GetBalanceCoreAsync(Address address, TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<Address, TargetHeight, UInt256>("eth_getBalance", address, targetHeight, targetHeight, requestOptions, cancellationToken) switch
        {
            RpcResult<UInt256>.Success result => result.Result,
            RpcResult<UInt256>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<UInt256>.Null => throw new RpcNullResultException("eth_getBalance"),
        };

    public Task<ulong> GetTransactionCountAsync(in Address address, TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var addressValue = address;
        return GetTransactionCountCoreAsync(addressValue, targetHeight, requestOptions, cancellationToken);
    }

    private async Task<ulong> GetTransactionCountCoreAsync(Address address, TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<Address, TargetHeight, ulong>("eth_getTransactionCount", address, targetHeight, targetHeight, requestOptions, cancellationToken) switch
        {
            RpcResult<ulong>.Success result => result.Result,
            RpcResult<ulong>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<ulong>.Null => throw new RpcNullResultException("eth_getTransactionCount"),
        };

    public async Task<long> BlockTransactionCountByNumberAsync(TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<TargetHeight, long>("eth_getBlockTransactionCountByNumber", targetHeight, targetHeight, requestOptions, cancellationToken) switch
        {
            RpcResult<long>.Success result => result.Result,
            RpcResult<long>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<long>.Null => throw new RpcNullResultException("eth_getBlockTransactionCountByNumber"),
        };

    // Keep RPC DTOs as record classes: readonly record structs produced identical JSON but no allocation reduction and mixed serialization throughput.
    private sealed record TransactionCall(
        Address? From, Address? To, ulong? Gas, UInt256? GasPrice, UInt256? MaxFeePerGas, UInt256? MaxPriorityFeePerGas,
        UInt256 Value, ReadOnlyMemory<byte> Data, StateAccess[]? AccessList);

    public Task<TxCallResult> CallAsync(
        Address? to, UInt256 value, ReadOnlyMemory<byte> data,
        in CallOptions options, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        return SendAsync(
            _rpcClient,
            new TransactionCall(
                options.From, to, options.GasLimit ?? _callGasLimitSettings.GetEthCallGasLimit(),
                options.GasPrice, options.MaxFeePerGas, options.MaxPriorityFeePerGas,
                value, data, options.AccessList
            ),
            options.TargetHeight,
            options.StateOverrides,
            options.BlockOverrides,
            requestOptions,
            cancellationToken
        );

        // Avoid CallOptions in the async state machine.
        static async Task<TxCallResult> SendAsync(
            RpcClient rpcClient, TransactionCall transaction, TargetHeight targetHeight,
            IReadOnlyDictionary<Address, AccountOverride>? stateOverrides, BlockOverride? blockOverrides,
            RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        {
            var result = (stateOverrides, blockOverrides) switch
            {
                (_, not null) => await rpcClient.SendRpcRequestAsync<TransactionCall, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>?, BlockOverride, byte[]>(
                    "eth_call", transaction, targetHeight, stateOverrides, blockOverrides, targetHeight, requestOptions, cancellationToken),
                (not null, null) => await rpcClient.SendRpcRequestAsync<TransactionCall, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>, byte[]>(
                    "eth_call", transaction, targetHeight, stateOverrides, targetHeight, requestOptions, cancellationToken),
                _ => await rpcClient.SendRpcRequestAsync<TransactionCall, TargetHeight, byte[]>(
                    "eth_call", transaction, targetHeight, targetHeight, requestOptions, cancellationToken),
            };

            return TxCallResult.ParseFrom(result);
        }
    }

    private sealed record SimulationBlockPayload(
        TransactionCall[] Calls,
        IReadOnlyDictionary<Address, AccountOverride>? StateOverrides
    );

    private sealed record SimulationPayload(SimulationBlockPayload[] BlockStateCalls);

    private sealed record SimulatedBlock([property: JsonRequired] SimulatedCall[] Calls);

    private sealed record SimulatedCall(
        [property: JsonRequired] ulong Status,
        [property: JsonRequired] ReadOnlyMemory<byte> ReturnData,
        RpcError? Error
    );

    public async Task<TxCallResult[]> SimulateV1Async(
        IReadOnlyList<(ITxInput Input, SimulateCallOptions Options)> calls,
        TargetHeight parentBlock,
        RpcRequestOptions requestOptions,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(calls);
        ArgumentOutOfRangeException.ThrowIfZero(calls.Count, nameof(calls));

        var request = new SimulationPayload([.. calls.Select(static call => CreateSimulationBlock(call.Input, call.Options))]);
        var response = await _rpcClient.SendRpcRequestAsync<SimulationPayload, TargetHeight, SimulatedBlock[]>(
            "eth_simulateV1", request, parentBlock, parentBlock, requestOptions, cancellationToken
        );
        return response switch
        {
            RpcResult<SimulatedBlock[]>.Success result when result.Result.Length == request.BlockStateCalls.Length
                => [.. result.Result.Select(static block => block?.Calls is [{ } call]
                    ? ReadSimulationResult(call)
                    : throw new RpcTransportException("eth_simulateV1 did not return exactly one call per block."))],
            RpcResult<SimulatedBlock[]>.Success => throw new RpcTransportException("eth_simulateV1 returned an unexpected number of blocks."),
            RpcResult<SimulatedBlock[]>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<SimulatedBlock[]>.Null => throw new RpcNullResultException("eth_simulateV1")
        };
    }

    private static SimulationBlockPayload CreateSimulationBlock(ITxInput input, in SimulateCallOptions options)
    {
        ArgumentNullException.ThrowIfNull(input);
        var call = new TransactionCall(
            options.From, input.To, options.GasLimit,
            options.GasPrice, options.MaxFeePerGas, options.MaxPriorityFeePerGas,
            input.Value, input.Data, options.AccessList
        );
        return new SimulationBlockPayload([call], options.StateOverrides);
    }

    private static TxCallResult ReadSimulationResult(SimulatedCall call)
    {
        if(call.Status == 1 || call.Error is not { } error)
        {
            return new TxCallResult(call.Status == 1, call.ReturnData);
        }

        var result = TxCallResult.ParseFrom(new RpcResult<byte[]>.Error(error.Code, error.Message, error.Data));
        return result.Data.IsEmpty
            ? new TxCallResult(false, call.ReturnData)
            : result;
    }

    public async Task<TxSubmissionResult> SendRawTransactionAsync(ReadOnlyMemory<byte> transaction, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<ReadOnlyMemory<byte>, Bytes32>("eth_sendRawTransaction", transaction, TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<Bytes32>.Success result => new TxSubmissionResult.Success(result.Result),
            RpcResult<Bytes32>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<Bytes32>.Null => throw new RpcNullResultException("eth_sendRawTransaction"),
        };

    public async Task<UInt256> GasPriceAsync(RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var response = await _rpcClient.SendRpcRequestAsync<UInt256>("eth_gasPrice", TargetHeight.Latest, requestOptions, cancellationToken);
        return response switch
        {
            RpcResult<UInt256>.Success result => result.Result,
            RpcResult<UInt256>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<UInt256>.Null => throw new RpcNullResultException("eth_gasPrice"),
        };
    }

    public async Task<UInt256> MaxPriorityFeePerGasAsync(RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var response = await _rpcClient.SendRpcRequestAsync<UInt256>("eth_maxPriorityFeePerGas", TargetHeight.Latest, requestOptions, cancellationToken);
        return response switch
        {
            RpcResult<UInt256>.Success result => result.Result,
            RpcResult<UInt256>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<UInt256>.Null => throw new RpcNullResultException("eth_maxPriorityFeePerGas"),
        };
    }

    //ToDo: Calculate proper required block height
    public async Task<FeeHistory> GetFeeHistoryAsync(int blockCount, TargetHeight newestBlock,
        double[] rewardPercentiles, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<int, TargetHeight, double[], FeeHistory>("eth_feeHistory", blockCount, newestBlock, rewardPercentiles, newestBlock, requestOptions, cancellationToken) switch
        {
            RpcResult<FeeHistory>.Success result => result.Result,
            RpcResult<FeeHistory>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<FeeHistory>.Null => throw new RpcNullResultException("eth_feeHistory"),
        };

    // Keep RPC DTOs as record classes: readonly record structs produced identical JSON but no allocation reduction and mixed serialization throughput.
    private sealed record EstimateGasRequest(
        Address? From, Address? To, ulong? Gas, UInt256? GasPrice, UInt256? MaxFeePerGas, UInt256? MaxPriorityFeePerGas,
        UInt256 Value, ReadOnlyMemory<byte> Data, StateAccess[]? AccessList);

    public Task<ulong> EstimateGasAsync(
        Address? to, UInt256 value, ReadOnlyMemory<byte> data,
        in CallOptions options,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        return SendAsync(
            _rpcClient,
            new EstimateGasRequest(
                options.From, to, options.GasLimit,
                options.GasPrice, options.MaxFeePerGas, options.MaxPriorityFeePerGas,
                value, data, options.AccessList
            ),
            options.TargetHeight,
            options.StateOverrides,
            options.BlockOverrides,
            requestOptions,
            cancellationToken
        );

        // Avoid CallOptions in the async state machine.
        static async Task<ulong> SendAsync(
            RpcClient rpcClient, EstimateGasRequest transaction, TargetHeight targetHeight,
            IReadOnlyDictionary<Address, AccountOverride>? stateOverrides, BlockOverride? blockOverrides,
            RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        {
            var response = (targetHeight == TargetHeight.Latest, stateOverrides, blockOverrides) switch
            {
                (_, _, not null) => await rpcClient.SendRpcRequestAsync<EstimateGasRequest, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>?, BlockOverride, ulong>(
                    "eth_estimateGas", transaction, targetHeight, stateOverrides, blockOverrides, targetHeight, requestOptions, cancellationToken),
                (_, not null, null) => await rpcClient.SendRpcRequestAsync<EstimateGasRequest, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>, ulong>(
                    "eth_estimateGas", transaction, targetHeight, stateOverrides, targetHeight, requestOptions, cancellationToken),
                (false, null, null) => await rpcClient.SendRpcRequestAsync<EstimateGasRequest, TargetHeight, ulong>(
                    "eth_estimateGas", transaction, targetHeight, targetHeight, requestOptions, cancellationToken),
                _ => await rpcClient.SendRpcRequestAsync<EstimateGasRequest, ulong>(
                    "eth_estimateGas", transaction, targetHeight, requestOptions, cancellationToken),
            };

            return response switch
            {
                RpcResult<ulong>.Success result => result.Result,
                RpcResult<ulong>.Error error => throw RpcErrorException.FromRpcError(error),
                RpcResult<ulong>.Null => throw new RpcNullResultException("eth_estimateGas"),
            };
        }
    }

    private sealed record CreateAccessListRequest(
        Address? From, Address? To, ulong? Gas, UInt256? GasPrice, UInt256? MaxFeePerGas, UInt256? MaxPriorityFeePerGas,
        UInt256 Value, ReadOnlyMemory<byte> Data, StateAccess[]? AccessList);

    public async Task<AccessListResult> CreateAccessListAsync(
        Address? to, UInt256 value, ReadOnlyMemory<byte> data,
        CallOptions options,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var transaction = new CreateAccessListRequest(
            options.From, to, options.GasLimit ?? _callGasLimitSettings.GetEthCallGasLimit(),
            options.GasPrice, options.MaxFeePerGas, options.MaxPriorityFeePerGas,
            value, data, options.AccessList
        );
        var response = (options.TargetHeight == TargetHeight.Latest, options.StateOverrides, options.BlockOverrides) switch
        {
            (_, _, not null) => await _rpcClient.SendRpcRequestAsync<CreateAccessListRequest, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>?, BlockOverride, AccessListResult>(
                "eth_createAccessList", transaction, options.TargetHeight, options.StateOverrides, options.BlockOverrides, options.TargetHeight, requestOptions, cancellationToken),
            (_, not null, null) => await _rpcClient.SendRpcRequestAsync<CreateAccessListRequest, TargetHeight, IReadOnlyDictionary<Address, AccountOverride>, AccessListResult>(
                "eth_createAccessList", transaction, options.TargetHeight, options.StateOverrides, options.TargetHeight, requestOptions, cancellationToken),
            (false, null, null) => await _rpcClient.SendRpcRequestAsync<CreateAccessListRequest, TargetHeight, AccessListResult>(
                "eth_createAccessList", transaction, options.TargetHeight, options.TargetHeight, requestOptions, cancellationToken),
            _ => await _rpcClient.SendRpcRequestAsync<CreateAccessListRequest, AccessListResult>(
                "eth_createAccessList", transaction, options.TargetHeight, requestOptions, cancellationToken),
        };

        return response switch
        {
            RpcResult<AccessListResult>.Success result => result.Result,
            RpcResult<AccessListResult>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<AccessListResult>.Null => throw new RpcNullResultException("eth_createAccessList"),
        };
    }

    public async Task<DetailedBlockData?> GetFullBlockByNumberAsync(
        TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken
    ) => await _rpcClient.SendRpcRequestAsync<TargetHeight, bool, DetailedBlockData>("eth_getBlockByNumber", targetHeight, true, targetHeight, requestOptions, cancellationToken) switch
    {
        RpcResult<DetailedBlockData>.Success result => result.Result,
        RpcResult<DetailedBlockData>.Error error => throw RpcErrorException.FromRpcError(error),
        RpcResult<DetailedBlockData>.Null => null,
    };

    public async Task<Block?> GetBlockByNumberAsync(
        TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken
    ) => await _rpcClient.SendRpcRequestAsync<TargetHeight, bool, Block>("eth_getBlockByNumber", targetHeight, false, targetHeight, requestOptions, cancellationToken) switch
    {
        RpcResult<Block>.Success result => result.Result,
        RpcResult<Block>.Error error => throw RpcErrorException.FromRpcError(error),
        RpcResult<Block>.Null => null,
    };

    public Task<TxData?> TransactionByHashAsync(in Bytes32 hash, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var hashValue = hash;
        return TransactionByHashCoreAsync(hashValue, requestOptions, cancellationToken);
    }

    //ToDo: Add notion of unspecified required block height
    private async Task<TxData?> TransactionByHashCoreAsync(Bytes32 hash, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<Bytes32, TxData>("eth_getTransactionByHash", hash, TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<TxData>.Success result => result.Result,
            RpcResult<TxData>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<TxData>.Null => null,
        };

    public Task<TxReceipt?> GetTransactionReceiptAsync(in Bytes32 transactionHash, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        var transactionHashValue = transactionHash;
        return GetTransactionReceiptCoreAsync(transactionHashValue, requestOptions, cancellationToken);
    }

    private async Task<TxReceipt?> GetTransactionReceiptCoreAsync(Bytes32 transactionHash, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<Bytes32, TxReceipt>("eth_getTransactionReceipt", transactionHash, TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<TxReceipt>.Success result => result.Result,
            RpcResult<TxReceipt>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<TxReceipt>.Null => null,
        };

    public async Task<TxReceipt[]?> GetBlockReceiptsAsync(
        TargetHeight targetHeight, RpcRequestOptions requestOptions, CancellationToken cancellationToken
    ) => await _rpcClient.SendRpcRequestAsync<TargetHeight, TxReceipt[]>("eth_getBlockReceipts", targetHeight, targetHeight, requestOptions, cancellationToken) switch
    {
        RpcResult<TxReceipt[]>.Success result => result.Result,
        RpcResult<TxReceipt[]>.Error error => throw RpcErrorException.FromRpcError(error),
        RpcResult<TxReceipt[]>.Null => null,
    };

    public Task<byte[]> GetStorageAtAsync(
        in Address address, byte[] slot, TargetHeight targetHeight = default,
        RpcRequestOptions requestOptions = default, CancellationToken cancellationToken = default)
    {
        var addressValue = address;
        return GetStorageAtCoreAsync(addressValue, slot, targetHeight, requestOptions, cancellationToken);
    }

    private async Task<byte[]> GetStorageAtCoreAsync(
        Address address, byte[] slot, TargetHeight targetHeight, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
        => await _rpcClient.SendRpcRequestAsync<Address, byte[], TargetHeight, byte[]>("eth_getStorageAt", address, slot, targetHeight, targetHeight, requestOptions, cancellationToken) switch
        {
            RpcResult<byte[]>.Success result => result.Result,
            RpcResult<byte[]>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<byte[]>.Null => throw new RpcNullResultException("eth_getStorageAt"),
        };

    // Keep RPC DTOs as record classes: readonly record structs produced identical JSON but no allocation reduction and mixed serialization throughput.
    [JsonDerivedType(typeof(GetLogsRequest.ByRange))]
    [JsonDerivedType(typeof(GetLogsRequest.ByBlockHash))]
    private closed record GetLogsRequest(ReadOnlyMemory<Address>? Address, EventTopics? Topics)
    {
        public sealed record ByRange(
            TargetHeight FromBlock,
            TargetHeight ToBlock,
            ReadOnlyMemory<Address>? Address,
            EventTopics? Topics
        ) : GetLogsRequest(Address, Topics);

        public sealed record ByBlockHash(
            Bytes32 BlockHash,
            ReadOnlyMemory<Address>? Address,
            EventTopics? Topics
        ) : GetLogsRequest(Address, Topics);
    }

    public async Task<Log[]> GetLogsAsync(
        TargetHeight fromBlock, TargetHeight toBlock,
        EventFilter eventFilter, Bytes32? blockHash,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken
    )
    {
        var addresses = eventFilter.Addresses.IsEmpty
            ? null
            : (ReadOnlyMemory<Address>?) eventFilter.Addresses;
        EventTopics? topics = eventFilter.Topics.IsMatchAll
            ? null
            : eventFilter.Topics;
        GetLogsRequest filterOptions = blockHash is Bytes32 hash
            ? new GetLogsRequest.ByBlockHash(hash, addresses, topics)
            : new GetLogsRequest.ByRange(fromBlock, toBlock, addresses, topics
            );
        return await _rpcClient.SendRpcRequestAsync<GetLogsRequest, Log[]>("eth_getLogs", filterOptions, fromBlock, requestOptions, cancellationToken) switch
        {
            RpcResult<Log[]>.Success result => result.Result,
            RpcResult<Log[]>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<Log[]>.Null => throw new RpcNullResultException("eth_getLogs"),
        };
    }

    // Keep RPC DTOs as record classes: readonly record structs produced identical JSON but no allocation reduction and mixed serialization throughput.
    private sealed record SubscribeLogsRequest(ReadOnlyMemory<Address>? Address, EventTopics? Topics);

    public async Task<string> SubscribeLogsAsync(EventFilter eventFilter, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        if(!_rpcTransport.SupportsSubscriptions)
        {
            throw new InvalidOperationException("The underlying transport does not support subscriptions");
        }

        var request = new SubscribeLogsRequest(
            eventFilter.Addresses.IsEmpty
                ? null
                : eventFilter.Addresses,
            eventFilter.Topics.IsMatchAll
                ? null
                : eventFilter.Topics
        );
        return await _rpcClient.SendRpcRequestAsync<string, SubscribeLogsRequest, string>("eth_subscribe", "logs", request, TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<string>.Success result => result.Result,
            RpcResult<string>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<string>.Null => throw new RpcNullResultException("eth_subscribe"),
        };
    }

    public async Task<string> SubscribeNewHeadsAsync(RpcRequestOptions requestOptions = default, CancellationToken cancellationToken = default)
    {
        if(!_rpcTransport.SupportsSubscriptions)
        {
            throw new InvalidOperationException("The underlying transport does not support subscriptions");
        }

        //
        return await _rpcClient.SendRpcRequestAsync<string, string>("eth_subscribe", "newHeads", TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<string>.Success result => result.Result,
            RpcResult<string>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<string>.Null => throw new RpcNullResultException("eth_subscribe"),
        };
    }

    public async Task<string> SubscribeNewPendingTransactionHashesAsync(
        RpcRequestOptions requestOptions = default, CancellationToken cancellationToken = default)
    {
        if(!_rpcTransport.SupportsSubscriptions)
        {
            throw new InvalidOperationException("The underlying transport does not support subscriptions");
        }

        //
        return await _rpcClient.SendRpcRequestAsync<string, string>("eth_subscribe", "newPendingTransactions", TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<string>.Success result => result.Result,
            RpcResult<string>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<string>.Null => throw new RpcNullResultException("eth_subscribe"),
        };
    }

    public async Task<bool> UnsubscribeAsync(string subscriptionId, RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        if(!_rpcTransport.SupportsSubscriptions)
        {
            throw new InvalidOperationException("The underlying transport does not support subscriptions");
        }

        //
        return await _rpcClient.SendRpcRequestAsync<string, bool>("eth_unsubscribe", subscriptionId, TargetHeight.Latest, requestOptions, cancellationToken) switch
        {
            RpcResult<bool>.Success result => result.Result,
            RpcResult<bool>.Error error => throw RpcErrorException.FromRpcError(error),
            RpcResult<bool>.Null => throw new RpcNullResultException("eth_unsubscribe"),
        };
    }
}
