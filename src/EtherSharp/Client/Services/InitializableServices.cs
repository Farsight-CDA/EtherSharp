using EtherSharp.Client.Services.ResiliencyLayer;
using EtherSharp.RPC.Transport;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace EtherSharp.Client.Services;

internal sealed class InitializableServices(IServiceCollection services)
{
    private readonly (Type Type, object? Key)[] _registrations = [
        .. services
            .Where(IsCandidate)
            .Select(static service => (service.ServiceType, service.ServiceKey))
            .Distinct()
    ];

    public async ValueTask InitializeAsync(
        IServiceProvider provider,
        ulong chainId,
        RpcRequestOptions requestOptions,
        CancellationToken cancellationToken
    )
    {
        var initialized = new HashSet<IInitializableService>(ReferenceEqualityComparer.Instance);

        foreach(var (type, key) in _registrations)
        {
            foreach(object? service in Resolve(provider, type, key))
            {
                if(service is IInitializableService initializable && initialized.Add(initializable))
                {
                    await initializable.InitializeAsync(chainId, requestOptions, cancellationToken);
                }
            }
        }
    }

    private static bool IsCandidate(ServiceDescriptor service)
    {
        var (instance, implementation) = service.IsKeyedService
            ? (service.KeyedImplementationInstance, service.KeyedImplementationType)
            : (service.ImplementationInstance, service.ImplementationType);

        if(instance is not null)
        {
            return service.ServiceType != typeof(IResiliencyLayer) && instance is IInitializableService;
        }

        // Factories only reveal their implementation type when resolved.
        return implementation is null || typeof(IInitializableService).IsAssignableFrom(implementation);
    }

    [UnconditionalSuppressMessage(
        "AOT", "IL3050",
        Justification = "Only closed reference types are resolved, so Native AOT can share the code for IEnumerable<T>."
    )]
    private static IEnumerable<object?> Resolve(IServiceProvider provider, Type type, object? key)
        => type.IsValueType || type.ContainsGenericParameters || key == KeyedService.AnyKey
            ? []
            : key is null
                ? provider.GetServices(type)
                : provider.GetKeyedServices(type, key);
}
