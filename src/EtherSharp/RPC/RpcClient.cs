using EtherSharp.Common.Exceptions;
using EtherSharp.RPC.Transport;
using EtherSharp.Types;

namespace EtherSharp.RPC;

internal sealed class RpcClient(IRPCTransport transport, IEnumerable<IRpcMiddleware> middlewares)
{
    private readonly IRPCTransport _transport = transport;
    private readonly IRpcMiddleware[] _middlewares = [.. middlewares.Reverse()];

    private Task<RpcResult<TResult>> ExecuteWithMiddlewareAsync<TArgs, TResult>(
        RpcRequestContext context,
        TArgs args,
        Func<RpcClient, RpcRequestContext, TArgs, CancellationToken, Task<RpcResult<TResult>>> sendAsync,
        CancellationToken cancellationToken
    )
    {
        Func<CancellationToken, Task<RpcResult<TResult>>> onNext = (ct) => sendAsync(this, context, args, ct);

        switch(_middlewares.Length)
        {
            case 0:
                throw new ImpossibleException();
            case 1:
                return _middlewares[0].HandleAsync(context, onNext, cancellationToken);
            case 2:
                return _middlewares[1].HandleAsync(
                    context,
                    (ct) => _middlewares[0].HandleAsync(context, onNext, ct),
                    cancellationToken
                );
            case 3:
                return _middlewares[2].HandleAsync(
                    context,
                    (ct) => _middlewares[1].HandleAsync(
                        context,
                        (innerCt) => _middlewares[0].HandleAsync(context, onNext, innerCt),
                        ct
                    ),
                    cancellationToken
                );
            case 4:
                return _middlewares[3].HandleAsync(
                    context,
                    (ct) => _middlewares[2].HandleAsync(
                        context,
                        (innerCt) => _middlewares[1].HandleAsync(
                            context,
                            (innerInnerCt) => _middlewares[0].HandleAsync(context, onNext, innerInnerCt),
                            innerCt
                        ),
                        ct
                    ),
                    cancellationToken
                );
        }

        foreach(var middleware in _middlewares)
        {
            var next = onNext;
            onNext = (ct) => middleware.HandleAsync(context, next, ct);
        }

        return onNext(cancellationToken);
    }

    public Task<RpcResult<TResult>> SendRpcRequestAsync<TResult>(
        string method, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
        => _middlewares.Length == 0
            ? SendTransportRequestAsync<TResult>(method, requiredBlockNumber, requestOptions, cancellationToken)
            : ExecuteWithMiddlewareAsync(
                new RpcRequestContext(method, requiredBlockNumber, requestOptions),
                default(ValueTuple),
                static (client, context, _, ct) => client.SendTransportRequestAsync<TResult>(
                    context.Method, context.RequiredBlockNumber, context.RequestOptions, ct
                ),
                cancellationToken
            );

    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, TResult>(
        string method, T1 t1, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
        => _middlewares.Length == 0
            ? SendTransportRequestAsync<T1, TResult>(method, t1, requiredBlockNumber, requestOptions, cancellationToken)
            : ExecuteWithMiddlewareAsync(
                new RpcRequestContext(method, requiredBlockNumber, requestOptions),
                t1,
                static (client, context, args, ct) => client.SendTransportRequestAsync<T1, TResult>(
                    context.Method, args, context.RequiredBlockNumber, context.RequestOptions, ct
                ),
                cancellationToken
            );

    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, TResult>(
        string method, T1 t1, T2 t2, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
        => _middlewares.Length == 0
            ? SendTransportRequestAsync<T1, T2, TResult>(method, t1, t2, requiredBlockNumber, requestOptions, cancellationToken)
            : ExecuteWithMiddlewareAsync(
                new RpcRequestContext(method, requiredBlockNumber, requestOptions),
                (t1, t2),
                static (client, context, args, ct) => client.SendTransportRequestAsync<T1, T2, TResult>(
                    context.Method, args.t1, args.t2, context.RequiredBlockNumber, context.RequestOptions, ct
                ),
                cancellationToken
            );

    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, T3, TResult>(
        string method, T1 t1, T2 t2, T3 t3, TargetHeight requiredBlockNumber,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => _middlewares.Length == 0
            ? SendTransportRequestAsync<T1, T2, T3, TResult>(method, t1, t2, t3, requiredBlockNumber, requestOptions, cancellationToken)
            : ExecuteWithMiddlewareAsync(
                new RpcRequestContext(method, requiredBlockNumber, requestOptions),
                (t1, t2, t3),
                static (client, context, args, ct) => client.SendTransportRequestAsync<T1, T2, T3, TResult>(
                    context.Method, args.t1, args.t2, args.t3, context.RequiredBlockNumber, context.RequestOptions, ct
                ),
                cancellationToken
            );

    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, T3, T4, TResult>(
        string method, T1 t1, T2 t2, T3 t3, T4 t4, TargetHeight requiredBlockNumber,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
        => _middlewares.Length == 0
            ? SendTransportRequestAsync<T1, T2, T3, T4, TResult>(method, t1, t2, t3, t4, requiredBlockNumber, requestOptions, cancellationToken)
            : ExecuteWithMiddlewareAsync(
                new RpcRequestContext(method, requiredBlockNumber, requestOptions),
                (t1, t2, t3, t4),
                static (client, context, args, ct) => client.SendTransportRequestAsync<T1, T2, T3, T4, TResult>(
                    context.Method, args.t1, args.t2, args.t3, args.t4, context.RequiredBlockNumber, context.RequestOptions, ct
                ),
                cancellationToken
            );

    private async Task<RpcResult<TResult>> SendTransportRequestAsync<TResult>(
        string method, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendRpcRequestAsync<TResult>(method, requiredBlockNumber, requestOptions, cancellationToken);
        }
        catch(Exception ex)
        {
            throw WrapTransportException(ex, cancellationToken);
        }
    }

    private async Task<RpcResult<TResult>> SendTransportRequestAsync<T1, TResult>(
        string method, T1 t1, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendRpcRequestAsync<T1, TResult>(
                method, t1, requiredBlockNumber, requestOptions, cancellationToken);
        }
        catch(Exception ex)
        {
            throw WrapTransportException(ex, cancellationToken);
        }
    }

    private async Task<RpcResult<TResult>> SendTransportRequestAsync<T1, T2, TResult>(
        string method, T1 t1, T2 t2, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendRpcRequestAsync<T1, T2, TResult>(
                method, t1, t2, requiredBlockNumber, requestOptions, cancellationToken);
        }
        catch(Exception ex)
        {
            throw WrapTransportException(ex, cancellationToken);
        }
    }

    private async Task<RpcResult<TResult>> SendTransportRequestAsync<T1, T2, T3, TResult>(
        string method, T1 t1, T2 t2, T3 t3, TargetHeight requiredBlockNumber,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendRpcRequestAsync<T1, T2, T3, TResult>(
                method, t1, t2, t3, requiredBlockNumber, requestOptions, cancellationToken);
        }
        catch(Exception ex)
        {
            throw WrapTransportException(ex, cancellationToken);
        }
    }

    private async Task<RpcResult<TResult>> SendTransportRequestAsync<T1, T2, T3, T4, TResult>(
        string method, T1 t1, T2 t2, T3 t3, T4 t4, TargetHeight requiredBlockNumber,
        RpcRequestOptions requestOptions, CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendRpcRequestAsync<T1, T2, T3, T4, TResult>(
                method, t1, t2, t3, t4, requiredBlockNumber, requestOptions, cancellationToken);
        }
        catch(Exception ex)
        {
            throw WrapTransportException(ex, cancellationToken);
        }
    }

    private static Exception WrapTransportException(Exception ex, CancellationToken cancellationToken)
        => ex is RpcTransportException || (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
            ? ex
            : new RpcTransportException("Exception while calling RPC transport", ex);
}
