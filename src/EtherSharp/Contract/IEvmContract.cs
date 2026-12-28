using EtherSharp.Client;
using EtherSharp.Types;

namespace EtherSharp.Contract;

/// <summary>
/// Marker interface for source-generated contract bindings and their shared runtime contract surface.
/// The generator adds this base interface to partial interfaces marked with
/// <see cref="AbiFileAttribute"/> or <see cref="BytecodeAttribute"/>.
/// </summary>
public interface IEvmContract
{
    /// <summary>
    /// Gets the on-chain address of the contract instance.
    /// </summary>
    public Address Address { get; }

    /// <summary>
    /// Gets the client used to execute RPC calls for this contract.
    /// </summary>
    /// <returns>The client used by this contract instance.</returns>
    protected IEtherClient GetClient();
}
