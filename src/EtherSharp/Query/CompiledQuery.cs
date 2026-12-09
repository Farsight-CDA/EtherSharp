using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Query;

/// <summary>
/// Contains a query compiled into a single call and the state overrides it must run with.
/// </summary>
/// <typeparam name="T">The result type of the query.</typeparam>
/// <param name="Input">The call executing the query, which decodes the query result from its return data.</param>
/// <param name="StateOverrides">The state overrides the call must run with, including any supplied by the caller.</param>
public readonly record struct CompiledQuery<T>(
    ITxInput<T> Input,
    IReadOnlyDictionary<Address, AccountOverride> StateOverrides
);
