using EtherSharp.Contract;
using EtherSharp.Interpreter.Runtime.Storage;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace EtherSharp.Interpreter.Forking;

public sealed partial class InterpreterStateFork
{
    internal bool TryGetCached<TValue>(StateRequest<TValue> request, out TValue value)
    {
        lock(_lock)
        {
            // StateRequest factories pair each kind with its exact result type.
            switch(request.RequestKind)
            {
                case StateRequest<TValue>.Kind.Balance when Cache.Balances.TryGetValue(request.Address, out var balance):
                    value = Unsafe.As<UInt256, TValue>(ref balance);
                    return true;
                case StateRequest<TValue>.Kind.Nonce when Cache.Nonces.TryGetValue(request.Address, out ulong nonce):
                    value = Unsafe.As<ulong, TValue>(ref nonce);
                    return true;
                case StateRequest<TValue>.Kind.Code when Cache.Code.TryGetValue(request.Address, out var code):
                    value = Unsafe.As<EvmRuntimeCode, TValue>(ref code);
                    return true;
                case StateRequest<TValue>.Kind.CodeHash when Cache.CodeHashes.TryGetValue(request.Address, out var codeHash):
                    value = Unsafe.As<Bytes32?, TValue>(ref codeHash);
                    return true;
                case StateRequest<TValue>.Kind.Storage when Cache.Storage.TryGetValue((request.Address, request.Key), out var slot):
                    value = Unsafe.As<Bytes32, TValue>(ref slot);
                    return true;
                default:
                    value = default!;
                    return false;
            }
        }
    }

    internal TValue GetCached<TValue>(HostRequest<TValue>? request, TValue resolved)
        => request is null ? resolved : GetCached(request);

    internal TValue GetCached<TValue>(HostRequest<TValue> request)
    {
        lock(_lock)
        {
            // Each sealed request type fixes TValue. Reinterpreting that exact value avoids boxing it.
            switch(request)
            {
                case HostRequest.Balance balance:
                {
                    var value = Cache.Balances[balance.Address];
                    return Unsafe.As<UInt256, TValue>(ref value);
                }
                case HostRequest.Nonce nonce:
                {
                    ulong value = Cache.Nonces[nonce.Address];
                    return Unsafe.As<ulong, TValue>(ref value);
                }
                case HostRequest.Code code:
                {
                    var value = Cache.Code[code.Address];
                    return Unsafe.As<EvmRuntimeCode, TValue>(ref value);
                }
                case HostRequest.CodeHash codeHash:
                {
                    var value = Cache.CodeHashes[codeHash.Address];
                    return Unsafe.As<Bytes32?, TValue>(ref value);
                }
                case HostRequest.Storage storage:
                {
                    var value = Cache.Storage[(storage.Address, storage.Key)];
                    return Unsafe.As<Bytes32, TValue>(ref value);
                }
                case HostRequest.PrecompileCall call:
                {
                    var value = Cache.PrecompileCalls[call.Id];
                    return Unsafe.As<TxCallResult, TValue>(ref value);
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(request));
            }
        }
    }

    /// <summary>Tries to read a cached upstream account balance without fetching it.</summary>
    /// <param name="address">The account address.</param>
    /// <param name="value">The cached balance when known.</param>
    /// <returns><see langword="true"/> when the balance is cached; otherwise, <see langword="false"/>.</returns>
    public bool TryGetCachedBalance(Address address, out UInt256 value)
    {
        lock(_lock)
        {
            return Cache.Balances.TryGetValue(address, out value);
        }
    }

    /// <summary>Tries to read a cached upstream account nonce without fetching it.</summary>
    /// <param name="address">The account address.</param>
    /// <param name="value">The cached nonce when known.</param>
    /// <returns><see langword="true"/> when the nonce is cached; otherwise, <see langword="false"/>.</returns>
    public bool TryGetCachedNonce(Address address, out ulong value)
    {
        lock(_lock)
        {
            return Cache.Nonces.TryGetValue(address, out value);
        }
    }

    /// <summary>Tries to read cached upstream account bytecode without fetching it.</summary>
    /// <param name="address">The account address.</param>
    /// <param name="value">The cached bytecode when known.</param>
    /// <returns><see langword="true"/> when the bytecode is cached; otherwise, <see langword="false"/>.</returns>
    /// <remarks>The returned value references the cache-owned bytecode buffer.</remarks>
    public bool TryGetCachedCode(Address address, [MaybeNullWhen(false)] out EvmRuntimeCode value)
    {
        lock(_lock)
        {
            return Cache.Code.TryGetValue(address, out value);
        }
    }

    /// <summary>Tries to read a cached upstream account code hash without fetching it.</summary>
    /// <param name="address">The account address.</param>
    /// <param name="value">The cached code hash, or zero for a known empty or nonexistent account.</param>
    /// <returns><see langword="true"/> when the code hash is cached; otherwise, <see langword="false"/>.</returns>
    public bool TryGetCachedCodeHash(Address address, out Bytes32 value)
    {
        lock(_lock)
        {
            if(Cache.CodeHashes.TryGetValue(address, out var codeHash))
            {
                value = codeHash ?? Bytes32.Zero;
                return true;
            }

            value = default;
            return false;
        }
    }

    /// <summary>Tries to read a cached upstream persistent storage value without fetching it.</summary>
    /// <param name="address">The account address.</param>
    /// <param name="slot">The storage slot.</param>
    /// <param name="value">The cached storage value when known.</param>
    /// <returns><see langword="true"/> when the storage value is cached; otherwise, <see langword="false"/>.</returns>
    public bool TryGetCachedStorage(Address address, Bytes32 slot, out Bytes32 value)
    {
        lock(_lock)
        {
            return Cache.Storage.TryGetValue((address, slot), out value);
        }
    }
}
