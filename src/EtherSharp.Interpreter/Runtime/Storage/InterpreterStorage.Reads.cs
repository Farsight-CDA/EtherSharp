using EtherSharp.Interpreter.Forking;
using EtherSharp.Types;

namespace EtherSharp.Interpreter.Runtime.Storage;

internal sealed partial class InterpreterStorage
{
    // A null request means the value is ready; only misses enter the host batch.
    private HostRequest<TValue>? Resolve<TValue>(StateRequest<TValue> request, out TValue value)
        => request.TryResolve(out value)
            || (_accountStorages.TryGetValue(request.Address, out var account)
                && account.TryGetLocal(request, out value))
            || _host.Fork.TryGetCached(request, out value)
                ? null
                : request.CreateHostRequest();

    public ValueTask<TValue> GetAsync<TValue>(StateRequest<TValue> request)
        => Resolve(request, out var value) is { } missing
            ? _host.GetAsync(missing)
            : ValueTask.FromResult(value);

    public ValueTask<(T1 First, T2 Second)> GetAsync<T1, T2>(
        StateRequest<T1> first,
        StateRequest<T2> second
    )
    {
        var firstMiss = Resolve(first, out var firstValue);
        var secondMiss = Resolve(second, out var secondValue);
        return firstMiss is null && secondMiss is null
            ? ValueTask.FromResult((firstValue, secondValue))
            : _host.GetAsync(firstMiss, secondMiss, (firstValue, secondValue));
    }

    public ValueTask<(T1 First, T2 Second, T3 Third)> GetAsync<T1, T2, T3>(
        StateRequest<T1> first,
        StateRequest<T2> second,
        StateRequest<T3> third
    )
    {
        var firstMiss = Resolve(first, out var firstValue);
        var secondMiss = Resolve(second, out var secondValue);
        var thirdMiss = Resolve(third, out var thirdValue);
        return firstMiss is null && secondMiss is null && thirdMiss is null
            ? ValueTask.FromResult((firstValue, secondValue, thirdValue))
            : _host.GetAsync(firstMiss, secondMiss, thirdMiss, (firstValue, secondValue, thirdValue));
    }

    public ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> GetAsync<T1, T2, T3, T4>(
        StateRequest<T1> first,
        StateRequest<T2> second,
        StateRequest<T3> third,
        StateRequest<T4> fourth
    )
    {
        var firstMiss = Resolve(first, out var firstValue);
        var secondMiss = Resolve(second, out var secondValue);
        var thirdMiss = Resolve(third, out var thirdValue);
        var fourthMiss = Resolve(fourth, out var fourthValue);
        return firstMiss is null && secondMiss is null && thirdMiss is null && fourthMiss is null
            ? ValueTask.FromResult((firstValue, secondValue, thirdValue, fourthValue))
            : _host.GetAsync(firstMiss, secondMiss, thirdMiss, fourthMiss, (firstValue, secondValue, thirdValue, fourthValue));
    }

    public async ValueTask<Bytes32> GetExtCodeHashAsync(Address address)
    {
        if(!_accountStorages.TryGetValue(address, out var account)
            || !account.TryGetLocalPresence(out bool isPresent))
        {
            return await GetAsync(StateRequest.CodeHash(address)) ?? Bytes32.Zero;
        }

        if(!isPresent)
        {
            return Bytes32.Zero;
        }

        var effectiveCodeHash = await GetAsync(StateRequest.CodeHash(address)) ?? Bytes32.EmptyCodeHash;
        if(effectiveCodeHash != Bytes32.EmptyCodeHash)
        {
            return effectiveCodeHash;
        }

        var (nonce, balance) = await GetAsync(
            StateRequest.Nonce(address),
            StateRequest.Balance(address)
        );
        return nonce == 0 && balance.IsZero
            ? Bytes32.Zero
            : effectiveCodeHash;
    }
}
