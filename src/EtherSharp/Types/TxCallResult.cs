using EtherSharp.Common;
using EtherSharp.Common.Exceptions;
using EtherSharp.RPC;

namespace EtherSharp.Types;

/// <summary>
/// Represents the raw outcome of an <c>eth_call</c>-style execution.
/// </summary>
/// <param name="success">Whether execution succeeded.</param>
/// <param name="data">The returned bytes for success, or the EVM revert payload for reverts.</param>
public readonly struct TxCallResult(bool success, ReadOnlyMemory<byte> data)
{
    /// <summary>
    /// Gets whether execution succeeded.
    /// </summary>
    public bool Success { get; } = success;

    /// <summary>
    /// Gets the returned bytes for successful execution, or the EVM revert payload when <see cref="Success"/> is <see langword="false"/>.
    /// </summary>
    public ReadOnlyMemory<byte> Data { get; } = data;

    /// <summary>
    /// Converts an RPC <c>eth_call</c> response into a <see cref="TxCallResult"/>.
    /// </summary>
    /// <param name="rpcResult">The low-level RPC response payload.</param>
    /// <returns>A raw result with <see cref="Success"/> set according to the execution outcome.</returns>
    /// <exception cref="RpcErrorException">Thrown for non-revert errors or malformed revert data.</exception>
    public static TxCallResult ParseFrom(RpcResult<byte[]> rpcResult)
    {
        switch(rpcResult)
        {
            case RpcResult<byte[]>.Success successResult:
            {
                return new TxCallResult(true, successResult.Result);
            }
            case RpcResult<byte[]>.Error errorResult:
            {
                if(!IsExecutionRevert(errorResult.Message))
                {
                    throw RpcErrorException.FromRpcError(errorResult);
                }

                var hex = HexUtils.StripHexPrefix(errorResult.Data.AsSpan());
                if(hex.IsEmpty)
                {
                    return new TxCallResult(false, Array.Empty<byte>());
                }

                byte[] data = GC.AllocateUninitializedArray<byte>(hex.Length / 2);
                return HexUtils.TryDecodeHex(hex, data)
                    ? new TxCallResult(false, data)
                    : throw RpcErrorException.FromRpcError(errorResult);
            }
            default:
                throw new NotSupportedException();
        }
    }

    private static bool IsExecutionRevert(string message)
        => message.StartsWith("execution reverted", StringComparison.OrdinalIgnoreCase)
            || message.StartsWith("Transaction reverted without a reason", StringComparison.OrdinalIgnoreCase)
            || message.StartsWith("VM Exception while processing transaction: revert", StringComparison.OrdinalIgnoreCase);
}
