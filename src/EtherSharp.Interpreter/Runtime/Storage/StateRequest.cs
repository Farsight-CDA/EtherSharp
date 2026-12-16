using EtherSharp.Contract;
using EtherSharp.Interpreter.Forking;
using EtherSharp.Numerics;
using EtherSharp.Types;
using System.Runtime.CompilerServices;

namespace EtherSharp.Interpreter.Runtime.Storage;

internal readonly ref struct StateRequest<TValue>(
    StateRequest<TValue>.Kind requestKind,
    Address address,
    Bytes32 key = default
)
{
    public enum Kind : byte
    {
        Default,
        Balance,
        Nonce,
        Code,
        ExtCodeHash,
        Storage
    }

    public Kind RequestKind { get; } = requestKind;
    public Address Address { get; } = address;
    public Bytes32 Key { get; } = key;

    public bool TryGetDefault(out TValue value)
    {
        if(RequestKind == Kind.Default && typeof(TValue) == typeof(EvmRuntimeCode))
        {
            var empty = EvmRuntimeCode.Empty;
            value = Unsafe.As<EvmRuntimeCode, TValue>(ref empty);
            return true;
        }

        value = default!;
        return RequestKind == Kind.Default;
    }

    public HostRequest<TValue> CreateHostRequest()
    {
        HostRequest request = RequestKind switch
        {
            Kind.Default => throw new InvalidOperationException("A default state request has no host request."),
            Kind.Balance => new HostRequest.Balance(Address),
            Kind.Nonce => new HostRequest.Nonce(Address),
            Kind.Code => new HostRequest.Code(Address),
            Kind.ExtCodeHash => new HostRequest.CodeHash(Address),
            Kind.Storage => new HostRequest.Storage(Address, Key),
            _ => throw new ArgumentOutOfRangeException(nameof(RequestKind))
        };
        return (HostRequest<TValue>) request;
    }
}

internal static class StateRequest
{
    public static StateRequest<TValue> Default<TValue>()
        => new(StateRequest<TValue>.Kind.Default, default);

    public static StateRequest<UInt256> Balance(Address address)
        => new(StateRequest<UInt256>.Kind.Balance, address);

    public static StateRequest<ulong> Nonce(Address address)
        => new(StateRequest<ulong>.Kind.Nonce, address);

    public static StateRequest<EvmRuntimeCode> Code(Address address)
        => new(StateRequest<EvmRuntimeCode>.Kind.Code, address);

    public static StateRequest<Bytes32> ExtCodeHash(Address address)
        => new(StateRequest<Bytes32>.Kind.ExtCodeHash, address);

    public static StateRequest<Bytes32> Storage(
        Address address,
        Bytes32 key
    ) => new(StateRequest<Bytes32>.Kind.Storage, address, key);
}
