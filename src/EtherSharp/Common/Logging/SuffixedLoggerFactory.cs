using Microsoft.Extensions.Logging;

namespace EtherSharp.Common.Logging;

internal sealed class SuffixedLoggerFactory(ILoggerFactory loggerFactory, string suffix) : ILoggerFactory
{
    private readonly ILoggerFactory _loggerFactory = loggerFactory;
    private readonly string _suffix = suffix;

    public ILogger CreateLogger(string categoryName)
        => _loggerFactory.CreateLogger($"{categoryName}.{_suffix}");

    public void AddProvider(ILoggerProvider provider)
        => throw new NotSupportedException("Providers must be added to the underlying logger factory.");

    // The wrapped factory is owned by the caller and must outlive this client.
    public void Dispose()
    {
    }
}
