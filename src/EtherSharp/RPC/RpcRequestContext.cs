using EtherSharp.RPC.Transport;
using EtherSharp.Types;

namespace EtherSharp.RPC;

/// <summary>
/// Describes the RPC request passing through the middleware pipeline.
/// </summary>
/// <param name="Method">The JSON-RPC method name, for example <c>eth_call</c>.</param>
/// <param name="RequiredBlockNumber">The block height the node must be able to serve for this request.</param>
/// <param name="RequestOptions">The custom options passed along to the transport.</param>
public readonly record struct RpcRequestContext(
    string Method,
    TargetHeight RequiredBlockNumber,
    RpcRequestOptions RequestOptions
);
