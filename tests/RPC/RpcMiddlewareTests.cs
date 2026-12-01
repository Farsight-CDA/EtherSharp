using EtherSharp.RPC;
using EtherSharp.RPC.Transport;
using EtherSharp.Types;
using NSubstitute;

namespace EtherSharp.Tests.RPC;

public sealed class RpcMiddlewareTests
{
    private static readonly RpcRequestOptionsKey<string> _testOptionKey = new("EtherSharp.Tests.RPC.TestOption");
    private static readonly TargetHeight _targetHeight = TargetHeight.Height(123);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Should_Forward_Request_Arguments_To_Transport(int middlewareCount)
    {
        var transport = Substitute.For<IRPCTransport>();
        var requestOptions = default(RpcRequestOptions).With(_testOptionKey, "value");

        await SendWithEveryArityAsync(new RpcClient(transport, CreateMiddlewares(middlewareCount)), requestOptions);

        await transport.Received(1).SendRpcRequestAsync<string>("m0", _targetHeight, requestOptions, Arg.Any<CancellationToken>());
        await transport.Received(1).SendRpcRequestAsync<string, string>("m1", "a", _targetHeight, requestOptions, Arg.Any<CancellationToken>());
        await transport.Received(1).SendRpcRequestAsync<string, string, string>("m2", "a", "b", _targetHeight, requestOptions, Arg.Any<CancellationToken>());
        await transport.Received(1).SendRpcRequestAsync<string, string, string, string>(
            "m3", "a", "b", "c", _targetHeight, requestOptions, Arg.Any<CancellationToken>()
        );
        await transport.Received(1).SendRpcRequestAsync<string, string, string, string, string>(
            "m4", "a", "b", "c", "d", _targetHeight, requestOptions, Arg.Any<CancellationToken>()
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Should_Pass_Request_Context_To_Every_Middleware(int middlewareCount)
    {
        var middlewares = CreateMiddlewares(middlewareCount);
        var requestOptions = default(RpcRequestOptions).With(_testOptionKey, "value");

        await SendWithEveryArityAsync(new RpcClient(Substitute.For<IRPCTransport>(), middlewares), requestOptions);

        Assert.All(middlewares, middleware =>
        {
            Assert.Equal(["m0", "m1", "m2", "m3", "m4"], middleware.Contexts.Select(context => context.Method));
            Assert.All(middleware.Contexts, context =>
            {
                Assert.Equal(_targetHeight, context.RequiredBlockNumber);
                Assert.True(context.RequestOptions.TryGetValue(_testOptionKey, out string? value));
                Assert.Equal("value", value);
            });
        });
    }

    private static RecordingMiddleware[] CreateMiddlewares(int count)
        => [.. Enumerable.Range(0, count).Select(_ => new RecordingMiddleware())];

    private static async Task SendWithEveryArityAsync(RpcClient client, RpcRequestOptions requestOptions)
    {
        _ = await client.SendRpcRequestAsync<string>("m0", _targetHeight, requestOptions, default);
        _ = await client.SendRpcRequestAsync<string, string>("m1", "a", _targetHeight, requestOptions, default);
        _ = await client.SendRpcRequestAsync<string, string, string>("m2", "a", "b", _targetHeight, requestOptions, default);
        _ = await client.SendRpcRequestAsync<string, string, string, string>("m3", "a", "b", "c", _targetHeight, requestOptions, default);
        _ = await client.SendRpcRequestAsync<string, string, string, string, string>(
            "m4", "a", "b", "c", "d", _targetHeight, requestOptions, default
        );
    }

    private sealed class RecordingMiddleware : IRpcMiddleware
    {
        public List<RpcRequestContext> Contexts { get; } = [];

        public Task<RpcResult<TResult>> HandleAsync<TResult>(
            RpcRequestContext context,
            Func<CancellationToken, Task<RpcResult<TResult>>> onNext,
            CancellationToken cancellationToken
        )
        {
            Contexts.Add(context);
            return onNext(cancellationToken);
        }
    }
}
