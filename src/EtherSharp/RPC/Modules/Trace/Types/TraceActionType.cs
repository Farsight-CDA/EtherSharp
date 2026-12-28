using System.Text.Json.Serialization;

namespace EtherSharp.RPC.Modules.Trace.Types;

/// <summary>
/// Kind of action reported by a trace entry.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TraceActionType>))]
public enum TraceActionType
{
    /// <summary>
    /// Message call. The action's call type specifies the operation.
    /// </summary>
    Call,

    /// <summary>
    /// Contract creation.
    /// </summary>
    Create,

    /// <summary>
    /// Contract self-destruction, named <c>suicide</c> in Parity traces.
    /// </summary>
    Suicide,

    /// <summary>
    /// Alternative RPC spelling for <see cref="Suicide"/>.
    /// </summary>
    SelfDestruct = Suicide,

    /// <summary>
    /// Block or uncle reward.
    /// </summary>
    Reward
}
