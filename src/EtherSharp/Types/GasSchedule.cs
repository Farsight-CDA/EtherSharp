namespace EtherSharp.Types;

/// <summary>Storage gas costs measured in the current EVM execution context, before refunds.</summary>
/// <param name="ColdStorageRead">First SLOAD of a cold slot.</param>
/// <param name="WarmStorageRead">Repeated SLOAD of the same slot.</param>
/// <param name="StorageSet">Warm SSTORE from zero to nonzero.</param>
/// <param name="StorageReset">Warm SSTORE from an original nonzero value to another nonzero value.</param>
public sealed record GasSchedule(
    ulong ColdStorageRead,
    ulong WarmStorageRead,
    ulong StorageSet,
    ulong StorageReset
);
