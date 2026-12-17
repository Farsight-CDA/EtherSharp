using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Query.Operations;
using EtherSharp.Tx;
using EtherSharp.Types;
using System.Runtime.CompilerServices;

namespace EtherSharp.Query;

/// <summary>
/// Represents a query independently of its result type.
/// </summary>
public partial interface IQuery
{
    private const int DEFAULT_NONCE_SEARCH_COUNT = 16_384;

    private static IContractCall<UInt256> ArbitrumBlockNumberCall { get; } = IContractCall<UInt256>.ForContractCall(
        "0x0000000000000000000000000000000000000064",
        0,
        Convert.FromHexString("A3B1B31D"),
        new ABI.AbiEncoder(),
        x => x.UInt256()
    );

    private static IQuery<ulong> ArbitrumBlockNumberQuery { get; } = Call(ArbitrumBlockNumberCall).Map(x => (ulong) x);

    // ArbSys needs 803 gas; unrelated precompiles at 0x64 can consume all forwarded gas.
    private static IQuery<ulong> BlockHeightQuery { get; } = Combine(
        SafeCall(ArbitrumBlockNumberCall, 1000),
        GetBlockNumber()
    ).Map(static x => x.Item1 is CallResult<UInt256>.Success arbitrumBlockNumber
        ? (ulong) arbitrumBlockNumber.Value
        : x.Item2
    );

    /// <summary>
    /// Gets the number of low-level operations contributed to an execution plan by this query.
    /// </summary>
    public int OperationCount
        => this is IQueryOperation
            ? 1
            : throw new InvalidOperationException("Composite queries must declare their operation count.");

    /// <summary>
    /// Adds this query's low-level operations and state overrides to <paramref name="plan"/>.
    /// </summary>
    /// <remarks>
    /// Implementations must add exactly <see cref="OperationCount"/> operations, in the order expected by their result decoder.
    /// </remarks>
    public void AddTo(IQueryPlan plan)
    {
        if(this is not IQueryOperation operation)
        {
            throw new InvalidOperationException("Composite queries must implement query collection.");
        }

        plan.AddOperation(operation);
    }

    /// <summary>
    /// Compiles a query into a call and its required state overrides.
    /// </summary>
    /// <param name="query">The query to compile.</param>
    /// <param name="stateOverrides">Optional state overrides to merge into the result.</param>
    /// <exception cref="InvalidOperationException">The query requires state overrides that conflict with <paramref name="stateOverrides"/>.</exception>
    public static CompiledQuery<T> CompileStateOverrideCall<T>(
        IQuery<T> query,
        IReadOnlyDictionary<Address, AccountOverride>? stateOverrides = null
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var plan = new QueryPlan(query.OperationCount, stateOverrides);
        plan.Add(query);

        var runtime = plan.CreateRuntime(usesStateOverrides: true);
        var target = FlashCallEncoding.GetStateOverrideAddress(FlashCallEncoding.GetInitCodeHash(runtime));
        plan.AddStateOverride(target, new AccountOverride(balance: UInt256.Zero, nonce: 1, code: runtime.ByteCode));

        var encodingContext = new QueryEncodingContext(usesStateOverrides: true);
        byte[] payload = new byte[IQuerier.Functions.Query.GetPayloadLength(plan.Queries, plan.FlashCodes, encodingContext)];
        IQuerier.Functions.Query.Encode(payload, plan.Queries, plan.FlashCodes, encodingContext);

        return new CompiledQuery<T>(
            new CompiledQueryInput<T>(
                target,
                plan.EthValue,
                payload,
                query,
                plan
            ),
            plan.StateOverrides!
        );
    }

    /// <summary>
    /// Creates a contract-call query that returns either the decoded value or revert data.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="input">The contract call input to execute.</param>
    /// <param name="gasLimit">The maximum gas forwarded to the call, or <see langword="null"/> to forward all available gas.</param>
    /// <returns>A query that never throws for EVM reverts or malformed return bytes and returns a <see cref="CallResult{T}"/>.</returns>
    public static IQuery<CallResult<T>> SafeCall<T>(IContractCall<T> input, ulong? gasLimit = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(gasLimit ?? 1, nameof(gasLimit));
        return new CallQueryOperation<T>(input, gasLimit);
    }

    /// <summary>
    /// Creates a contract-call query that unwraps successful results and throws on EVM revert.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="input">The contract call input to execute.</param>
    /// <param name="gasLimit">The maximum gas forwarded to the call, or <see langword="null"/> to forward all available gas.</param>
    /// <returns>A query that yields the decoded return value.</returns>
    /// <exception cref="EtherSharp.Common.Exceptions.CallRevertedException">Thrown when the call reverts.</exception>
    public static IQuery<T> Call<T>(IContractCall<T> input, ulong? gasLimit = null)
        => SafeCall(input, gasLimit).Map(x => x.Unwrap());

    /// <summary>
    /// Creates a contract-call query that returns call success/revert information and measured gas usage.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="input">The contract call input to execute.</param>
    /// <param name="gasLimit">The maximum gas forwarded to the call, or <see langword="null"/> to forward all available gas.</param>
    /// <returns>A query that returns both <see cref="CallResult{T}"/> and gas used.</returns>
    public static IQuery<(CallResult<T>, ulong)> SafeCallAndMeasureGas<T>(IContractCall<T> input, ulong? gasLimit = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(gasLimit ?? 1, nameof(gasLimit));
        return new CallAndMeasureGasQueryOperation<T>(input, gasLimit);
    }

    /// <summary>
    /// Creates a contract-call query that unwraps successful results, throws on revert, and returns gas usage.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="input">The contract call input to execute.</param>
    /// <param name="gasLimit">The maximum gas forwarded to the call, or <see langword="null"/> to forward all available gas.</param>
    /// <returns>A query that yields the decoded return value and gas used.</returns>
    /// <exception cref="EtherSharp.Common.Exceptions.CallRevertedException">Thrown when the call reverts.</exception>
    public static IQuery<(T, ulong)> CallAndMeasureGas<T>(IContractCall<T> input, ulong? gasLimit = null)
        => SafeCallAndMeasureGas(input, gasLimit).Map(x =>
        {
            var (result, gasUsed) = x;
            return (result.Unwrap(), gasUsed);
        });

    /// <summary>
    /// Creates a flash-call query that calls runtime code at a temporary account and returns success/revert information.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="runtimeCode">The runtime code to call. No constructor runs.</param>
    /// <param name="input">The flash-call input to execute against the code.</param>
    /// <returns>A query that never throws for EVM reverts or malformed return bytes and returns a <see cref="CallResult{T}"/>.</returns>
    public static IQuery<CallResult<T>> SafeFlashCall<T>(EvmRuntimeCode runtimeCode, IFlashCall<T> input)
        => new SafeFlashCallQueryOperation<T>(runtimeCode, input);

    /// <summary>
    /// Creates a flash-call query that calls runtime code at a temporary account, unwraps successful results and throws on EVM revert.
    /// </summary>
    /// <typeparam name="T">The decoded return type of the contract call.</typeparam>
    /// <param name="runtimeCode">The runtime code to call. No constructor runs.</param>
    /// <param name="input">The flash-call input to execute against the code.</param>
    /// <returns>A query that yields the decoded return value.</returns>
    /// <exception cref="EtherSharp.Common.Exceptions.CallRevertedException">Thrown when the call reverts.</exception>
    public static IQuery<T> FlashCall<T>(EvmRuntimeCode runtimeCode, IFlashCall<T> input)
        => SafeFlashCall(runtimeCode, input).Map(x => x.Unwrap());

    /// <summary>
    /// Creates a query that returns deployed bytecode for <paramref name="contract"/>.
    /// </summary>
    public static IQuery<EvmRuntimeCode> GetCode(in Address contract)
        => new GetCodeQueryOperation(in contract);

    /// <summary>
    /// Creates a query that returns whether <paramref name="address"/> currently has deployed bytecode.
    /// </summary>
    public static IQuery<bool> HasCode(in Address address)
        => new HasCodeQueryOperation(in address);

    /// <summary>
    /// Creates a query that returns the code hash for <paramref name="contract"/>.
    /// </summary>
    public static IQuery<byte[]> GetCodeHash(in Address contract)
        => new GetCodeHashQueryOperation(in contract);

    /// <summary>
    /// Creates a query that returns the current block number.
    /// </summary>
    public static IQuery<ulong> GetBlockNumber()
        => ParameterlessQueryOperations.BlockNumber;

    /// <summary>
    /// Creates a query that calls Arbitrum's <c>ArbSys.arbBlockNumber()</c> precompile and returns the current L2 block number.
    /// </summary>
    /// <remarks>
    /// This query is only supported on Arbitrum-based chains. On other EVM chains the underlying call will revert.
    /// </remarks>
    public static IQuery<ulong> GetArbitrumBlockNumber()
        => ArbitrumBlockNumberQuery;

    /// <summary>
    /// Creates a query that returns the block height as the RPC numbers blocks:
    /// <c>ArbSys.arbBlockNumber()</c> on Arbitrum-based chains, otherwise EVM NUMBER.
    /// </summary>
    public static IQuery<ulong> GetBlockHeight()
        => BlockHeightQuery;

    /// <summary>
    /// Creates a query that returns the current block timestamp as a <see cref="DateTimeOffset"/>.
    /// </summary>
    public static IQuery<DateTimeOffset> GetBlockTimestamp()
        => ParameterlessQueryOperations.BlockTimestamp;

    /// <summary>
    /// Creates a query that returns the current block gas limit.
    /// </summary>
    public static IQuery<ulong> GetBlockGasLimit()
        => ParameterlessQueryOperations.BlockGasLimit;

    /// <summary>
    /// Creates a query that returns the block gas price.
    /// </summary>
    public static IQuery<UInt256> GetBlockGasPrice()
        => ParameterlessQueryOperations.BlockGasPrice;

    /// <summary>
    /// Creates a query that returns the block base fee.
    /// </summary>
    public static IQuery<UInt256> GetBlockBaseFee()
        => ParameterlessQueryOperations.BlockBaseFee;

    /// <summary>
    /// Creates a query that returns the ETH balance for <paramref name="user"/>.
    /// </summary>
    public static IQuery<UInt256> GetBalance(in Address user)
        => new GetBalanceQueryOperation(in user);

    /// <summary>
    /// Creates a query that searches a bounded range for the current execution context's nonce.
    /// </summary>
    /// <param name="startNonce">First nonce to test.</param>
    /// <param name="searchCount">Number of consecutive nonces to test.</param>
    /// <returns>A query that reports whether the nonce was found in the requested range.</returns>
    /// <remarks>
    /// </remarks>
    public static IQuery<NonceSearchResult> GetNonce(
        ulong startNonce = 0,
        int searchCount = DEFAULT_NONCE_SEARCH_COUNT
    ) => new GetNonceQueryOperation(startNonce, searchCount);

    /// <summary>
    /// Executes <paramref name="query"/> from <paramref name="caller"/> by temporarily installing a querier at that address.
    /// </summary>
    /// <remarks>Calls to the address's original implementation are unavailable while the query executes.</remarks>
    public static IQuery<T> WithCaller<T>(in Address caller, IQuery<T> query)
        => new WithCallerQuery<T>(in caller, query, null);

    /// <summary>
    /// Executes <paramref name="query"/> from <paramref name="caller"/> while preserving calls to its original implementation.
    /// </summary>
    /// <remarks>
    /// Non-query calls are delegated to a transient state-override account containing <paramref name="originalByteCode"/>.
    /// </remarks>
    public static IQuery<T> WithCaller<T>(in Address caller, IQuery<T> query, EvmRuntimeCode originalByteCode)
        => new WithCallerQuery<T>(in caller, query, originalByteCode);

    /// <summary>
    /// Executes <paramref name="query"/> atomically and rolls back its state changes before subsequent operations execute.
    /// </summary>
    /// <remarks>The query's result is preserved even though its EVM execution frame reverts.</remarks>
    public static IQuery<T> Isolate<T>(IQuery<T> query)
        => new IsolatedQuery<T>(query);

    /// <summary>
    /// Creates a query that reads a raw slot from the current execution context's storage.
    /// </summary>
    public static IQuery<Bytes32> ReadStorage(in Bytes32 slot)
        => new ReadStorageQueryOperation(in slot);

    /// <summary>
    /// Creates a query that reads an address from the low 20 bytes of a local storage slot.
    /// </summary>
    public static IQuery<Address> ReadStorageAddress(in Bytes32 slot)
        => ReadStorage(in slot).Map(static value => Address.FromRightAligned(value));

    /// <summary>
    /// Creates a query that reads an unsigned 256-bit integer from a local storage slot.
    /// </summary>
    public static IQuery<UInt256> ReadStorageUInt256(in Bytes32 slot)
        => ReadStorage(in slot).Map(static value => (UInt256) value);

    /// <summary>
    /// Creates a query that reads a signed 256-bit integer from a local storage slot.
    /// </summary>
    public static IQuery<Int256> ReadStorageInt256(in Bytes32 slot)
        => ReadStorage(in slot).Map(static value => (Int256) value);

    /// <summary>
    /// Creates a query that returns the current chain id.
    /// </summary>
    public static IQuery<ulong> GetChainId()
        => ParameterlessQueryOperations.ChainId;

    /// <summary>
    /// Creates a query that probes EVM feature support and returns a compatibility report.
    /// </summary>
    public static IQuery<CompatibilityReport> GetCompatibilityReport()
        => GetCompatibilityQueryOperation.Instance;

    /// <summary>
    /// Measures storage gas costs in an isolated call. Requires RPC state overrides.
    /// </summary>
    public static IQuery<GasSchedule> GetGasSchedule()
        => GetGasScheduleQuery.Instance;

    /// <summary>
    /// Creates a query that returns the remaining gas inside the query execution context.
    /// </summary>
    public static IQuery<UInt256> GetRemainingGas()
        => ParameterlessQueryOperations.RemainingGas;

    /// <summary>
    /// Creates a query with no underlying operations that always returns <paramref name="value"/>.
    /// </summary>
    public static IQuery<T> Noop<T>(T value)
        => new NoopQueryOperation<T>(value);

    /// <summary>
    /// Maps the result of <paramref name="query"/> to a new type while preserving its underlying operations.
    /// </summary>
    public static IQuery<TTo> Map<TFrom, TTo>(IQuery<TFrom> query, Func<TFrom, TTo> mapping)
        => new MappedQuery<TFrom, TTo>(query, mapping);

    /// <summary>
    /// Combines an arbitrary number of queries into a single query that returns an ordered result list.
    /// </summary>
    public static IQuery<T[]> Range<T>(params IEnumerable<IQuery<T>> queries)
        => Range<T>(queries.ToArray().AsMemory());

    /// <summary>
    /// Combines an arbitrary number of queries into a single query that returns an ordered result list.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static IQuery<T[]> Range<T>(ReadOnlyMemory<IQuery<T>> queries)
        => new RangeQuery<T>(queries);

    /// <summary>
    /// Creates a query that calls contracts in order and returns the successful prefix within the available gas budget.
    /// </summary>
    public static IQuery<PartialRangeResult<T>> PartialRange<T>(
        IEnumerable<IContractCall<T>> calls,
        ulong additionalGasReserve = 0,
        uint memoryLimit = 6 * 1024 * 1024
    ) => PartialRange<T>(calls.ToArray().AsMemory(), additionalGasReserve, memoryLimit);

    /// <summary>
    /// Creates a query that calls contracts in order and returns the successful prefix within the available gas budget.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static IQuery<PartialRangeResult<T>> PartialRange<T>(
        ReadOnlyMemory<IContractCall<T>> calls,
        ulong additionalGasReserve = 0,
        uint memoryLimit = 6 * 1024 * 1024
    ) => new PartialRangeQuery<T>(calls, additionalGasReserve, memoryLimit);
}

/// <summary>
/// Represents a call payload that returns a result of type <typeparamref name="TQuery"/> when eth_call'ed.
/// </summary>
/// <typeparam name="TQuery">The parsed result type returned by this query.</typeparam>
public partial interface IQuery<TQuery> : IQuery
{
    /// <summary>
    /// Decodes this query's result from its low-level operation results.
    /// </summary>
    /// <param name="queryResults">The results in the same order that the operations were added to the plan.</param>
    public TQuery ReadResultFrom(params ReadOnlySpan<ReadOnlyMemory<byte>> queryResults);

    /// <summary>
    /// Creates a query by mapping the output of <paramref name="query"/> to <typeparamref name="TQuery"/>.
    /// </summary>
    public static IQuery<TQuery> From<TFrom>(IQuery<TFrom> query, Func<TFrom, TQuery> mapping)
        => IQuery.Map(query, mapping);

    /// <summary>
    /// Maps this query result to a new type while preserving its underlying operations.
    /// </summary>
    public IQuery<TTo> Map<TTo>(Func<TQuery, TTo> mapping)
        => IQuery.Map(this, mapping);
}
