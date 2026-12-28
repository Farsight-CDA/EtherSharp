namespace EtherSharp.Generator.ABI;

internal readonly struct ContractGenerationInput(
    ContractInfo contract,
    AdditionalFileMatch abiFile) : IEquatable<ContractGenerationInput>
{
    public ContractInfo Contract { get; } = contract;
    public AdditionalFileMatch AbiFile { get; } = abiFile;

    public static ContractGenerationInput Create(
        ContractInfo contract,
        IReadOnlyDictionary<string, AdditionalFileMatch> additionalFilesByName
    ) => new ContractGenerationInput(
        contract,
        contract.AbiFileName is { } name && additionalFilesByName.TryGetValue(name, out var match) ? match : default
    );

    public bool Equals(ContractGenerationInput other)
        => Contract.Equals(other.Contract)
            && AbiFile.Equals(other.AbiFile);

    public override bool Equals(object? obj)
        => obj is ContractGenerationInput other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Contract, AbiFile);
}
