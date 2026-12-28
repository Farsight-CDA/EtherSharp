# EtherSharp

<p align="center">
  <img src="resources/logo.png" alt="EtherSharp Logo" width="200" />
</p>

EtherSharp is a high-performance, type-safe .NET library for interacting with Ethereum and other EVM-based blockchains. It uses source generation to turn ABI definitions into strongly-typed contract APIs.

## Key Features

- **Source-Generated Contracts**: Generate strongly-typed methods, events, and errors directly from ABI files.
- **High Performance**: Optimized for low-latency and high-throughput workloads.
- **Query Batching**: Combine multiple reads into a single logical query to reduce RPC round trips.
- **Transaction Lifecycle Support**: Built-in nonce management, fee bumping, and inclusion tracking.
- **Flash Calling**: Simulate a temporary deployment plus call in one `eth_call` flow.
- **Realtime Support**: Subscribe to contract events and new block headers over WebSocket transports.
- **EIP-712 Signing Hashes**: Generate typed-data hashes from source-generated message types.
- **Operational Tooling**: Access debug/trace modules and add custom RPC middleware when needed.

---

## Getting Started

### Creating & Configuring a Client

`EtherClientBuilder` provides a fluent API for configuring a read client. Attach a signer to an initialized client to send transactions.

```csharp
using EtherSharp.Client;
using EtherSharp.Wallet;

// Read-only client (calls, queries, logs)
var readClient = EtherClientBuilder
    .CreateForHttpRpc("https://mainnet.infura.io/v3/YOUR_PROJECT_ID")
    .Build();

await readClient.InitializeAsync();

// Transaction client (signing + publishing)
var wallet = new EtherHdWallet("your mnemonic...");
var txClient = await readClient.Attach(wallet).BuildAsync();
```

### Hashing EIP-712 Messages

Mark a partial message type with `[EIP712Type]` and implement `IEIP712Type`. The source generator adds public `HashStruct()` and `GetSigningHash()` implementations.

```csharp
using EtherSharp.Crypto;
using EtherSharp.Numerics;
using EtherSharp.Types;
using EtherSharp.Wallet;

[EIP712Type]
public readonly partial record struct Permit(
    Address Owner,
    Address Spender,
    UInt256 Value,
    UInt256 Nonce,
    UInt256 Deadline) : IEIP712Type;

var domain = new EIP712Domain(
    Name: "Token",
    Version: "1",
    ChainId: 1UL,
    VerifyingContract: tokenAddress);

Bytes32 signingHash = permit.GetSigningHash(domain);

RecoverableEtherSignature signature = await signer.SignEIP712Async(domain, permit);
```

Generated message members currently support `bool`, `Address`, `string`, `byte[]`, `ReadOnlyMemory<byte>`, `Bytes1` through `Bytes32`, `Int256`, `UInt256`, and nested EIP-712 types. Property names are converted to lower camel case in the EIP-712 type definition.

### Generating Contract Interfaces

The source generator is bundled with the `EtherSharp` package, so no separate generator package is required.

Define a partial interface and decorate it with `[AbiFile]`, naming an ABI file included as `AdditionalFiles`. The generator adds `IEvmContract` automatically to interfaces marked with `[AbiFile]` or `[Bytecode]`. Existing declarations with `: IEvmContract` still work.

Add `[Bytecode]` if you also want generated deployment helpers. Supply runtime code when the contract can execute without constructor logic; the generator creates its initcode wrapper at compile time and exposes the runtime code as `Code.Runtime` for flash calls. Supply initcode for contracts that require constructor execution.

```csharp
using EtherSharp.Contract;

[AbiFile("erc20.json")]
[Bytecode(runtimeCode: "0x...")]
public partial interface IERC20;
```

### Calling Contracts

For **view/pure** functions, use generated async methods (for example, `BalanceOfAsync`).
For write functions that you want to simulate without broadcasting, build the call and run it with `CallAsync`.

```csharp
var erc20 = readClient.Contract<IERC20>("0x123...abc");

// Direct View call
UInt256 balance = await erc20.BalanceOfAsync("0xuser...");

// Simulating a state-changing method
var transferCall = erc20.Transfer("0xreceiver...", 1000);
bool canTransfer = await readClient.CallAsync(transferCall);
```

### Sending Transactions

`SendTxAndWaitForReceiptAsync` signs and publishes a transaction once, then waits for its receipt. It throws a `TxPublishException` if the node rejects the transaction.

```csharp
var erc20Tx = txClient.Contract<IERC20>("0x123...abc");

TxReceiptResult result = await txClient.SendTxAndWaitForReceiptAsync(erc20Tx.Transfer("0xreceiver...", 1000));
TxReceipt receipt = result.Unwrap(); // Throws if the nonce was consumed by another transaction
```

The helper never reprices or rebroadcasts. If you need control over the lifecycle, `PrepareTxAsync` reserves a nonce and returns an `IPendingTx` handle. You then decide when to publish, bump fees, and wait.

```csharp
await using var pendingTx = await txClient.PrepareTxAsync(erc20Tx.Transfer("0xreceiver...", 1000));

TxReceiptResult? result = null;
while (result is null)
{
    var publishResult = await pendingTx.PublishAsync();

    result = publishResult switch
    {
        TxSubmissionResult.InsufficientFunds or TxSubmissionResult.UnhandledException
            => throw new TxPublishException(publishResult),
        TxSubmissionResult.TransactionUnderpriced => null,
        _ => await pendingTx.WaitForReceiptAsync(TimeSpan.FromSeconds(30)),
    };

    // Underpriced or not included in time: sign a replacement at the same nonce with higher fees
    if (result is null)
    {
        await pendingTx.BumpFeesAsync();
    }
}

if (result is TxReceiptResult.Confirmed confirmed)
{
    Console.WriteLine($"Transaction confirmed: {confirmed.Receipt.TransactionHash}");
}
```

If you've configured a resiliency layer with `WithResiliencyLayer`, submissions are persisted when they're published. 
After a restart, you can resume a transaction with `txClient.AttachPendingTxAsync(pendingTx.Id)`.

### Native ETH Transfers

You can also build native ETH transfers without creating a contract call.

```csharp
var transferInput = txClient.ETH.Transfer("0xreceiver...", 1_000_000_000_000_000_000UL);
var transferReceipt = (await txClient.SendTxAndWaitForReceiptAsync(transferInput)).Unwrap();
```

### Query API

The Query API combines multiple operations into one typed query execution.

#### Combining Simple Queries
Combine contract calls and chain state reads into one query.

```csharp
string user = "0xuser...";

var (balance, ethBalance, blockNumber) = await readClient.QueryAsync(
    IQuery.Call(IERC20.Functions.BalanceOf.Create(erc20.Address, user)),
    IQuery.GetBalance(user),
    IQuery.GetBlockNumber()
);
```

#### Other Query Types
Built-in operations include:

| Query Type | Description |
| :--- | :--- |
| `IQuery.SafeCall(call[, gasLimit])` | Returns a `CallResult<T>` that gracefully handles reverts, optionally capping the forwarded gas |
| `IQuery.CallAndMeasureGas(call[, gasLimit])` | Executes a call and returns both result and gas used |
| `IQuery.SafeFlashCall(runtimeCode, call)` | Calls runtime code at a temporary account and returns `CallResult<T>` |
| `IQuery.GetBalance(address)` | Gets the ETH balance of an account |
| `IQuery.GetCode(address)` | Gets the contract code at an address |
| `IQuery.GetCodeHash(address)` | Gets the code hash at an address |
| `IQuery.GetNonce(startNonce, searchCount)` | Searches a bounded range for the current execution context's nonce |
| `IQuery.GetBlockNumber()` | Gets the current block number |
| `IQuery.GetBlockTimestamp()` | Gets the current block timestamp |
| `IQuery.GetBlockGasLimit()` | Gets the current block gas limit |
| `IQuery.GetBlockGasPrice()` | Gets the block gas price |
| `IQuery.GetBlockBaseFee()` | Gets the block base fee |
| `IQuery.GetChainId()` | Gets the current chain ID |
| `IQuery.GetRemainingGas()` | Gets the remaining gas inside the query execution context |
| `IQuery.GetCompatibilityReport()` | Probes EVM feature support and returns a compatibility report |
| `IQuery.ReadStorage(slot)` | Reads a raw storage slot from the query execution context |
| `IQuery.WithCaller(caller, query[, originalByteCode])` | Executes a query as another caller, optionally preserving its original code |
| `IQuery.Isolate(query)` | Executes a query atomically and rolls back its state changes |
| `IQuery.Range(queries)` | Combines same-typed queries into an ordered result array |
| `IQuery.PartialRange(calls, additionalGasReserve: 0)` | Returns a successful prefix of `IContractCall<T>` inputs, stopping on failure or insufficient budget |
| `IQuery.Combine(q1, q2, ...)` | Combines up to 12 queries into a typed tuple (also used by `QueryAsync` overloads) |
| `IQuery.Noop(value)` | Returns a constant value with no underlying EVM operation |

Like `ReadStorage`, `GetNonce` operates on the current execution context. Select an account with
`IQuery.WithCaller(account, IQuery.Isolate(IQuery.GetNonce()))`. Isolation rolls back the probe's
temporary contract creation and nonce increment. The result is `NonceSearchResult.Found` or
`NonceSearchResult.NotFound` when creation fails or the nonce is outside the search range.

#### Using QueryBuilder
For custom shaping across many results, use `QueryBuilder`.

```csharp
var query = new QueryBuilder<TokenInfo>()
    .AddQuery(
        IQuery.Call(IERC20.Functions.Name.Create(erc20.Address)),
        IQuery.Call(IERC20.Functions.BalanceOf.Create(erc20.Address, user)),
        (name, balance) => new TokenInfo(name, balance)
    );

// Returns List<TokenInfo>
var results = await readClient.QueryAsync(query);
```

### Flash Calling

Flash calling installs runtime code at a temporary account and calls it in a single simulation, without running a constructor. With state overrides enabled the code is installed directly; otherwise it is deployed by wrapping it in minimal initcode. The temporary account's address is unspecified.
Within a query, flash calls with the same runtime code share one temporary account, including its storage.

```csharp
var simulationResult = await readClient.FlashCallAsync(
    IMyHelper.Code.Runtime,
    IMyHelper.Functions.Simulate.Create()
);
```

### Logs & Events

EtherSharp includes APIs for historical log retrieval and real-time subscriptions.

#### Fetching Logs from a Contract
Use the generated `Events` property on a contract instance to query a specific event type.

```csharp
var erc20 = readClient.Contract<IERC20>("0x123...");

// Fetch all Transfer events for this contract within a block range
var transfers = await erc20.Events.TransferEvent.GetAllAsync(
    fromBlock: TargetHeight.Height(18000000),
    toBlock: TargetHeight.Latest
);

foreach (var transfer in transfers)
{
    Console.WriteLine($"{transfer.From} -> {transfer.To}: {transfer.Value}");
}
```

#### Multi-Contract and Generic Queries
Query across multiple contracts or event topics using the client-level `Events()` module.

```csharp
var logs = await readClient.Events()
    .WithContracts(usdt, usdc)
    .WithTopic0(IERC20.Logs.TransferEvent.Topic, IERC20.Logs.ApprovalEvent.Topic)
    .GetAllAsync();

// Manually match and decode raw logs using TryDecode
foreach (var log in logs)
{
    if (IERC20.Logs.TransferEvent.TryDecode(log, out var transfer))
    {
        Console.WriteLine($"Transfer on {log.Address}: {transfer.Value}");
    }
    else if (IERC20.Logs.ApprovalEvent.TryDecode(log, out var approval))
    {
        Console.WriteLine($"Approval on {log.Address}: {approval.Owner} allowed {approval.Spender}");
    }
}
```

#### Reusable Event Filters
Build an immutable address/topic filter once and apply it to multiple event queries.

```csharp
var tokenEvents = new EventFilterBuilder()
    .WithContracts(usdt, usdc)
    .WithTopic0(IERC20.Logs.TransferEvent.Topic, IERC20.Logs.ApprovalEvent.Topic)
    .Build();

var logs = await readClient.Events(tokenEvents).GetAllAsync();
```

#### Real-time Subscriptions
Subscribe to live events using `CreateSubscriptionAsync` (requires a WebSocket transport).

```csharp
var wsClient = EtherClientBuilder
    .CreateForWebsocket("wss://your-rpc-endpoint")
    .Build();

await wsClient.InitializeAsync();
```

```csharp
var liveErc20 = wsClient.Contract<IERC20>("0x123...");
await using var subscription = await liveErc20.Events.TransferEvent.CreateSubscriptionAsync();

await foreach (var transfer in subscription.ListenAsync().IgnoreInterruptions())
{
    Console.WriteLine($"New Transfer: {transfer.From} -> {transfer.To}");
}
```

### Block Subscriptions

You can subscribe to new block headers from the `Blocks` module (WebSocket transport required).

```csharp
await using var blockSub = await wsClient.Blocks.SubscribeNewHeadsAsync();

await foreach (var block in blockSub.ListenAsync().IgnoreInterruptions())
{
    Console.WriteLine($"New block: {block.Number}");
}
```

### Debug & Trace APIs

For node-level diagnostics, EtherSharp exposes trace/debug modules when the connected RPC endpoint supports them.

```csharp
var txHash = Bytes32.Parse("0xtransactionHash...");
var callTrace = await txClient.Trace.TraceTransactionCallsAsync(txHash);
var debugTrace = await txClient.Debug.TraceTransactionCallsAsync(txHash);
```

---

## License

EtherSharp is licensed under the MIT License.
