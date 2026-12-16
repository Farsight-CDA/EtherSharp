using EtherSharp.Interpreter.Forking;
using EtherSharp.Interpreter.Runtime.Precompiles;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Runtime.CompilerServices;

namespace EtherSharp.Interpreter.Runtime;

internal sealed class InterpreterData(InterpreterRuntime runtime, InterpreterStorage storage) : IInterpreterData
{
    private bool TryGetCurrent<TValue>(in StateRequest<TValue> request, out TValue value)
        => request.TryGetDefault(out value)
            || storage.TryGetLocal(request, out value)
            || runtime.Fork.TryGetCached(request, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<T> GetOrFetchAsync<T>(in StateRequest<T> request)
        => TryGetCurrent(request, out var value) ? ValueTask.FromResult(value) : FetchAsync(request.CreateHostRequest());

    // Resolve every input before constructing host requests so partial hits survive the fetch.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<(T1 First, T2 Second)> GetOrFetchAsync<T1, T2>(
        in StateRequest<T1> first,
        in StateRequest<T2> second
    )
    {
        bool hasFirst = TryGetCurrent(first, out var firstValue);
        bool hasSecond = TryGetCurrent(second, out var secondValue);
        var current = (firstValue, secondValue);
        return hasFirst && hasSecond
            ? ValueTask.FromResult(current)
            : FetchAsync(
                (hasFirst ? null : first.CreateHostRequest(), hasSecond ? null : second.CreateHostRequest()),
                current
            );
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<(T1 First, T2 Second, T3 Third)> GetOrFetchAsync<T1, T2, T3>(
        in StateRequest<T1> first,
        in StateRequest<T2> second,
        in StateRequest<T3> third
    )
    {
        bool hasFirst = TryGetCurrent(first, out var firstValue);
        bool hasSecond = TryGetCurrent(second, out var secondValue);
        bool hasThird = TryGetCurrent(third, out var thirdValue);
        var current = (firstValue, secondValue, thirdValue);
        return hasFirst && hasSecond && hasThird
            ? ValueTask.FromResult(current)
            : FetchAsync(
                (
                    hasFirst ? null : first.CreateHostRequest(),
                    hasSecond ? null : second.CreateHostRequest(),
                    hasThird ? null : third.CreateHostRequest()
                ),
                current
            );
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> GetOrFetchAsync<T1, T2, T3, T4>(
        in StateRequest<T1> first,
        in StateRequest<T2> second,
        in StateRequest<T3> third,
        in StateRequest<T4> fourth
    )
    {
        bool hasFirst = TryGetCurrent(first, out var firstValue);
        bool hasSecond = TryGetCurrent(second, out var secondValue);
        bool hasThird = TryGetCurrent(third, out var thirdValue);
        bool hasFourth = TryGetCurrent(fourth, out var fourthValue);
        var current = (firstValue, secondValue, thirdValue, fourthValue);
        return hasFirst && hasSecond && hasThird && hasFourth
            ? ValueTask.FromResult(current)
            : FetchAsync(
                (
                    hasFirst ? null : first.CreateHostRequest(),
                    hasSecond ? null : second.CreateHostRequest(),
                    hasThird ? null : third.CreateHostRequest(),
                    hasFourth ? null : fourth.CreateHostRequest()
                ),
                current
            );
    }

    private async ValueTask<T> FetchAsync<T>(HostRequest<T> request)
    {
        await runtime.Fork.EnsureCachedAsync(runtime, [request]);
        return runtime.Fork.GetCached(request);
    }

    // Null requests retain their already resolved values and do not enter the host batch.
    private async ValueTask<(T1 First, T2 Second)> FetchAsync<T1, T2>(
        (HostRequest<T1>? First, HostRequest<T2>? Second) missing,
        (T1 First, T2 Second) current
    )
    {
        await runtime.Fork.EnsureCachedAsync(runtime, [missing.First, missing.Second]);
        return (
            runtime.Fork.GetCached(missing.First, current.First),
            runtime.Fork.GetCached(missing.Second, current.Second)
        );
    }

    private async ValueTask<(T1 First, T2 Second, T3 Third)> FetchAsync<T1, T2, T3>(
        (HostRequest<T1>? First, HostRequest<T2>? Second, HostRequest<T3>? Third) missing,
        (T1 First, T2 Second, T3 Third) current
    )
    {
        await runtime.Fork.EnsureCachedAsync(runtime, [missing.First, missing.Second, missing.Third]);
        return (
            runtime.Fork.GetCached(missing.First, current.First),
            runtime.Fork.GetCached(missing.Second, current.Second),
            runtime.Fork.GetCached(missing.Third, current.Third)
        );
    }

    private async ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> FetchAsync<T1, T2, T3, T4>(
        (HostRequest<T1>? First, HostRequest<T2>? Second, HostRequest<T3>? Third, HostRequest<T4>? Fourth) missing,
        (T1 First, T2 Second, T3 Third, T4 Fourth) current
    )
    {
        await runtime.Fork.EnsureCachedAsync(runtime, [missing.First, missing.Second, missing.Third, missing.Fourth]);
        return (
            runtime.Fork.GetCached(missing.First, current.First),
            runtime.Fork.GetCached(missing.Second, current.Second),
            runtime.Fork.GetCached(missing.Third, current.Third),
            runtime.Fork.GetCached(missing.Fourth, current.Fourth)
        );
    }

    public async ValueTask<Bytes32> GetExtCodeHashAsync(Address address)
    {
        bool hasLocalPresence = storage.TryGetLocalPresence(address, out bool present);
        if(hasLocalPresence && !present)
        {
            return Bytes32.Zero;
        }

        var hash = await GetOrFetchAsync(StateRequest.ExtCodeHash(address));
        if(!hasLocalPresence || (hash != Bytes32.Zero && hash != Bytes32.EmptyCodeHash))
        {
            return hash;
        }

        // Local changes can alter EIP-161 emptiness even when the code is unchanged.
        var nonceRequest = StateRequest.Nonce(address);
        bool hasNonce = TryGetCurrent(nonceRequest, out ulong nonce);
        if(hasNonce && nonce != 0)
        {
            return Bytes32.EmptyCodeHash;
        }

        var balanceRequest = StateRequest.Balance(address);
        bool hasBalance = TryGetCurrent(balanceRequest, out var balance);
        if(hasBalance && !balance.IsZero)
        {
            return Bytes32.EmptyCodeHash;
        }

        if(!hasNonce || !hasBalance)
        {
            (nonce, balance) = await FetchAsync(
                (
                    hasNonce ? null : nonceRequest.CreateHostRequest(),
                    hasBalance ? null : balanceRequest.CreateHostRequest()
                ),
                (nonce, balance)
            );
        }

        return nonce == 0 && balance.IsZero
            ? Bytes32.Zero
            : Bytes32.EmptyCodeHash;
    }

    ValueTask<UInt256> IInterpreterData.GetBalanceAsync(Address address)
        => GetOrFetchAsync(StateRequest.Balance(address));

    ValueTask<ulong> IInterpreterData.GetNonceAsync(Address address)
        => GetOrFetchAsync(StateRequest.Nonce(address));

    async ValueTask<ReadOnlyMemory<byte>> IInterpreterData.GetCodeAsync(Address address)
        => (await GetOrFetchAsync(StateRequest.Code(address))).ByteCode;

    ValueTask<Bytes32> IInterpreterData.GetCodeHashAsync(Address address)
        => GetExtCodeHashAsync(address);

    ValueTask<Bytes32> IInterpreterData.GetStorageAsync(Address address, Bytes32 key)
        => GetOrFetchAsync(StateRequest.Storage(address, key));

    Bytes32 IInterpreterData.GetTransientStorage(Address address, Bytes32 key)
        => storage.GetTransientStorage(address, key);

    async ValueTask<ExecutionResult> IInterpreterData.ExecuteUpstreamPrecompileAsync(Address target, PrecompileCall call)
    {
        var result = await FetchAsync(new HostRequest.PrecompileCall(call.Caller, target, call.Value, call.Input));
        return result.Success
            ? ExecutionResult.Success(result.Data)
            : ExecutionResult.PrecompileFailure(PrecompileFailureReason.Unspecified);
    }
}
