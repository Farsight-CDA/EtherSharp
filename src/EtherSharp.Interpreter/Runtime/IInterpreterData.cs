using EtherSharp.Interpreter.Runtime.Precompiles;
using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.Interpreter.Runtime;

/// <summary>Provides hooks and precompiles with read-only interpreter state and upstream precompile execution.</summary>
/// <remarks>Use this instance only during the current hook callback or precompile invocation.</remarks>
public interface IInterpreterData
{
    /// <summary>Gets the account balance, including current execution changes and overrides.</summary>
    ValueTask<UInt256> GetBalanceAsync(Address address);

    /// <summary>Gets the account nonce, including current execution changes and overrides.</summary>
    ValueTask<ulong> GetNonceAsync(Address address);

    /// <summary>Gets borrowed account bytecode without following code delegation.</summary>
    /// <remarks>The returned memory is valid only during the current hook callback or precompile invocation.</remarks>
    ValueTask<ReadOnlyMemory<byte>> GetCodeAsync(Address address);

    /// <summary>Gets the account code hash using EXTCODEHASH semantics, including current execution changes and overrides.</summary>
    ValueTask<Bytes32> GetCodeHashAsync(Address address);

    /// <summary>Gets a persistent storage word, including current execution changes and overrides. Unset slots return zero.</summary>
    ValueTask<Bytes32> GetStorageAsync(Address address, Bytes32 key);

    /// <summary>Gets a transient storage word in the current execution. Unset slots return zero.</summary>
    Bytes32 GetTransientStorage(Address address, Bytes32 key);

    /// <summary>Executes an input-only precompile upstream without charging execution gas.</summary>
    /// <param name="target">The precompile address, which may differ from <see cref="PrecompileCall.To"/>.</param>
    /// <param name="call">The invocation whose input must remain unchanged until completion.</param>
    ValueTask<ExecutionResult> ExecuteUpstreamPrecompileAsync(Address target, PrecompileCall call);
}
