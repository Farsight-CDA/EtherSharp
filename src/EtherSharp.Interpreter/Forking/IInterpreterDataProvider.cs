using EtherSharp.Interpreter.Runtime;

namespace EtherSharp.Interpreter.Forking;

/// <summary>
/// Resolves batches of logical interpreter data requests against an upstream state snapshot.
/// </summary>
public interface IInterpreterDataProvider
{
    /// <summary>
    /// Resolves a batch of requests at the supplied interpreter context.
    /// </summary>
    /// <returns>
    /// Self-identifying results for requested values and any additional values prefetched by the provider.
    /// </returns>
    /// <remarks>
    /// Partial responses are allowed. The fork caches all results and retries only unanswered required reads.
    /// When the batch contains required reads, the provider must resolve at least one of them.
    /// </remarks>
    public Task<IReadOnlyList<InterpreterDataResult>> FetchAsync(
        InterpreterContext context,
        HostRequestBatch batch
    );
}
