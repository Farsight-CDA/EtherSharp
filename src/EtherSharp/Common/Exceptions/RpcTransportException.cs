using System.Net;

namespace EtherSharp.Common.Exceptions;

/// <summary>
/// Thrown when no usable JSON-RPC response was received, e.g. on timeouts, disconnects or malformed responses.
/// </summary>
/// <param name="message">Transport failure description.</param>
/// <param name="innerException">Underlying exception thrown by the transport implementation.</param>
/// <param name="httpStatusCode">HTTP response status code, if available.</param>
public class RpcTransportException(string? message, Exception? innerException = null, HttpStatusCode? httpStatusCode = null)
    : RpcException(message, innerException)
{
    /// <summary>
    /// HTTP response status code, or <see langword="null"/> if no HTTP status was available.
    /// </summary>
    public HttpStatusCode? HttpStatusCode { get; } = httpStatusCode;
}
