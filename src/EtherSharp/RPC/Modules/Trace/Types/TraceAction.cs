using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.RPC.Modules.Trace.Types;

/// <summary>
/// Input/action portion of a transaction trace entry.
/// </summary>
/// <param name="CallType">Call operation for call frames.</param>
/// <param name="From">Caller address.</param>
/// <param name="Gas">Gas supplied to this execution step.</param>
/// <param name="Input">Call input bytes.</param>
/// <param name="To">Target address.</param>
/// <param name="Value">Native value sent with this step.</param>
/// <param name="Init">Initcode executed during contract creation.</param>
/// <param name="CreationMethod">Creation method (create or create2), when reported by the node.</param>
public sealed record TraceAction(
    CallType CallType,
    Address From,
    ulong Gas,
    byte[] Input,
    Address To,
    UInt256 Value,
    byte[]? Init = null,
    CallType? CreationMethod = null
);
