using System.Text.Json;

namespace EtherSharp.RPC.Transport.Json;

internal sealed class JsonRpcResponseHandler<TResult> : TaskCompletionSource<JsonRpcResponse<TResult>>, IJsonRpcResponseHandler
{
    public JsonRpcResponseHandler()
        : base(TaskCreationOptions.RunContinuationsAsynchronously)
    {
    }

    public CancellationTokenRegistration RegisterCancellation(CancellationToken cancellationToken)
        => cancellationToken.Register(static (state, token) => ((JsonRpcResponseHandler<TResult>) state!).TrySetCanceled(token), this);

    public void SetResponse(ReadOnlySpan<byte> json, JsonSerializerOptions options)
    {
        var response = JsonSerializer.Deserialize<JsonRpcResponse<TResult>>(json, options);
        _ = TrySetResult(response);
    }
}
