using EtherSharp.Common;
using EtherSharp.Common.Exceptions;
using EtherSharp.Common.Extensions;
using EtherSharp.RPC.Transport.Json;
using EtherSharp.Types;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EtherSharp.RPC.Transport;

/// <summary>
/// Transport for EVM Http RPC
/// </summary>
public sealed class HttpJsonRpcTransport : IRPCTransport, IDisposable
{
    private static readonly MediaTypeHeaderValue _jsonMediaTypeHeaderValue = new("application/json")
    {
        CharSet = Encoding.UTF8.WebName
    };

    /// <inheritdoc />
    public bool SupportsSubscriptions => false;

    private readonly HttpClient _client;
    private int _id;

    private readonly RpcRequestMetrics _rpcRequestMetrics;
    private readonly JsonSerializerOptions _jsonSerializerOptions;

    /// <inheritdoc />
    public event Action? OnConnectionEstablished
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event Action<Exception>? OnConnectionLost
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event Action<string, ReadOnlySpan<byte>>? OnSubscriptionMessage
    {
        add { }
        remove { }
    }

    /// <summary>
    /// Creates an HTTP JSON-RPC transport bound to the provided endpoint URI.
    /// </summary>
    /// <param name="rpcUri">HTTP RPC endpoint URI.</param>
    /// <param name="provider">Service provider used for instrumentation and serializer configuration.</param>
    /// <param name="additionalTags">Additional OpenTelemetry tags.</param>
    /// <param name="httpMessageHandler">Optional caller-owned handler. When omitted, the transport creates a handler with gzip, deflate, and Brotli response decompression enabled.</param>
    public HttpJsonRpcTransport(
        Uri rpcUri, IServiceProvider provider, TagList additionalTags = default, HttpMessageHandler? httpMessageHandler = null
    )
    {
        var handler = httpMessageHandler ?? new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };

        _client = new HttpClient(handler, disposeHandler: httpMessageHandler is null)
        {
            BaseAddress = rpcUri
        };

        _jsonSerializerOptions = provider.GetService<JsonSerializerOptions>()
            ?? ParsingUtils.EvmSerializerOptions;

        _rpcRequestMetrics = new RpcRequestMetrics(provider, additionalTags);
    }

    /// <summary>
    /// Creates an HTTP JSON-RPC transport bound to the provided endpoint URL.
    /// </summary>
    /// <param name="rpcUrl">HTTP RPC endpoint URL.</param>
    /// <param name="provider">Service provider used for instrumentation and serializer configuration.</param>
    /// <param name="additionalTags">Additional OpenTelemetry tags.</param>
    /// <param name="httpMessageHandler">Optional caller-owned handler. When omitted, the transport creates a handler with gzip, deflate, and Brotli response decompression enabled.</param>
    public HttpJsonRpcTransport(
        string rpcUrl, IServiceProvider provider, TagList additionalTags = default, HttpMessageHandler? httpMessageHandler = null
    )
        : this(new Uri(rpcUrl, UriKind.Absolute), provider, additionalTags, httpMessageHandler)
    {
    }

    /// <inheritdoc />
    public ValueTask InitializeAsync(CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public Task<RpcResult<TResult>> SendRpcRequestAsync<TResult>(
        string method, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default)
    {
        int id = Interlocked.Increment(ref _id);
        return SendRpcRequestCoreAsync<TResult>(
            id,
            method,
            CreateHttpContent(JsonRpcRequestPayload.Serialize(id, method, _jsonSerializerOptions)),
            requestOptions,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, TResult>(
        string method, T1 t1, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default)
    {
        int id = Interlocked.Increment(ref _id);
        return SendRpcRequestCoreAsync<TResult>(
            id,
            method,
            CreateHttpContent(JsonRpcRequestPayload.Serialize(id, method, t1, _jsonSerializerOptions)),
            requestOptions,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, TResult>(
        string method, T1 t1, T2 t2, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default)
    {
        int id = Interlocked.Increment(ref _id);
        return SendRpcRequestCoreAsync<TResult>(
            id,
            method,
            CreateHttpContent(JsonRpcRequestPayload.Serialize(id, method, t1, t2, _jsonSerializerOptions)),
            requestOptions,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, T3, TResult>(
        string method, T1 t1, T2 t2, T3 t3, TargetHeight requiredBlockNumber, RpcRequestOptions requestOptions = default,
        CancellationToken cancellationToken = default)
    {
        int id = Interlocked.Increment(ref _id);
        return SendRpcRequestCoreAsync<TResult>(
            id,
            method,
            CreateHttpContent(JsonRpcRequestPayload.Serialize(id, method, t1, t2, t3, _jsonSerializerOptions)),
            requestOptions,
            cancellationToken
        );
    }

    /// <inheritdoc/>
    public Task<RpcResult<TResult>> SendRpcRequestAsync<T1, T2, T3, T4, TResult>(
        string method, T1 t1, T2 t2, T3 t3, T4 t4, TargetHeight requiredBlockNumber,
        RpcRequestOptions requestOptions = default, CancellationToken cancellationToken = default)
    {
        int id = Interlocked.Increment(ref _id);
        return SendRpcRequestCoreAsync<TResult>(
            id,
            method,
            CreateHttpContent(JsonRpcRequestPayload.Serialize(id, method, t1, t2, t3, t4, _jsonSerializerOptions)),
            requestOptions,
            cancellationToken
        );
    }

    private static ByteArrayContent CreateHttpContent(PooledRpcPayload payload)
    {
        // HttpClient and caller-owned handlers may still read request content after SendAsync returns
        // (HTTP/2 early responses, hedging), so the pooled buffer must not back the request.
        byte[] bytes = payload.ToArray();
        payload.Dispose();

        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = _jsonMediaTypeHeaderValue;
        return content;
    }

    private async Task<RpcResult<TResult>> SendRpcRequestCoreAsync<TResult>(
        int id, string method, HttpContent requestContent, RpcRequestOptions requestOptions, CancellationToken cancellationToken
    )
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        using var httpRequestMessage = new HttpRequestMessage()
        {
            Method = HttpMethod.Post,
            Content = requestContent
        };

        HttpResponseMessage? response = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(requestOptions.TryGetValue(
                RpcRequestOptionsKeys.Statistics,
                out var statistics
            ))
            {
                statistics.RecordRequest(method, (int) (requestContent.Headers.ContentLength ?? 0));
            }

            response = await _client.SendAsync(httpRequestMessage, cancellationToken);
        }
        catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch(Exception ex)
        {
            throw new RpcTransportException("Exception while sending HTTP request", ex, (ex as HttpRequestException)?.StatusCode);
        }

        try
        {
            string? mediaType = response.Content.Headers.ContentType?.MediaType;

            if(mediaType is not null && !mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase))
            {
                _rpcRequestMetrics.Add(method, RpcRequestStatus.Failure, startTimestamp);
                string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                throw CreateResponseException(response, responseBody);
            }

            var jsonRpcResponse = await response.Content.ReadFromJsonAsync<JsonRpcResponse<TResult>>(
                _jsonSerializerOptions, cancellationToken
            );

            if(jsonRpcResponse.Error is { } error)
            {
                _rpcRequestMetrics.Add(method, RpcRequestStatus.Success, startTimestamp);
                return new RpcResult<TResult>.Error(error.Code, error.Message, error.Data, response.StatusCode);
            }

            if(jsonRpcResponse.Id != id)
            {
                _rpcRequestMetrics.Add(method, RpcRequestStatus.Failure, startTimestamp);
                throw new RpcTransportException(
                    $"RPC Error: Response id mismatch. Expected {id}, got {jsonRpcResponse.Id?.ToString() ?? "null"}",
                    httpStatusCode: response.StatusCode
                );
            }

            if(jsonRpcResponse.ResultIsNull)
            {
                _rpcRequestMetrics.Add(method, RpcRequestStatus.Success, startTimestamp);
                return RpcResult<TResult>.Null.Instance;
            }

            _rpcRequestMetrics.Add(method, RpcRequestStatus.Success, startTimestamp);
            return new RpcResult<TResult>.Success(jsonRpcResponse.Result!);
        }
        catch(RpcTransportException)
        {
            throw;
        }
        catch(JsonException)
        {
            _rpcRequestMetrics.Add(method, RpcRequestStatus.Failure, startTimestamp);
            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw CreateResponseException(response, responseBody);
        }
        catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
        {
            _rpcRequestMetrics.Add(method, RpcRequestStatus.Failure, startTimestamp);
            throw;
        }
        catch(Exception ex)
        {
            _rpcRequestMetrics.Add(method, RpcRequestStatus.Failure, startTimestamp);
            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw CreateResponseException(response, responseBody, ex);
        }
        finally
        {
            response?.Dispose();
        }
    }

    private static RpcTransportException CreateResponseException(HttpResponseMessage response, string body, Exception? innerException = null)
        => new RpcTransportException(
            $"Http RPC request failed with status {(int) response.StatusCode} {response.ReasonPhrase}: {body}",
            innerException,
            response.StatusCode
        );

    /// <inheritdoc/>
    public void Dispose()
    {
        _client?.Dispose();
        GC.SuppressFinalize(this);
    }
}
