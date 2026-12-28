using EtherSharp.Types;

namespace EtherSharp.RPC.Modules.Trace.Types;

/// <summary>
/// Output/result portion of a transaction trace entry.
/// </summary>
/// <param name="GasUsed">Gas consumed by this execution step.</param>
/// <param name="Output">Return bytes produced by this execution step.</param>
/// <param name="Address">Address of the newly created contract.</param>
/// <param name="Code">Runtime code returned by the contract's initcode.</param>
public sealed record TraceResult(
    ulong GasUsed,
    byte[] Output,
    Address? Address = null,
    byte[]? Code = null
);
