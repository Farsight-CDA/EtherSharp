using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EtherSharp.Generator.ABI;

internal readonly struct ContractInfo(
    string @namespace,
    string name,
    string metadataName,
    bool isPartial,
    int abiFileAttributeCount,
    string? abiFileName,
    int bytecodeAttributeCount,
    string? initCode,
    string? runtimeCode,
    Location? location) : IEquatable<ContractInfo>
{
    public string Namespace { get; } = @namespace;
    public string Name { get; } = name;
    public string MetadataName { get; } = metadataName;
    public bool IsPartial { get; } = isPartial;
    public int AbiFileAttributeCount { get; } = abiFileAttributeCount;
    public string? AbiFileName { get; } = abiFileName;
    public int BytecodeAttributeCount { get; } = bytecodeAttributeCount;
    public string? InitCode { get; } = initCode;
    public string? RuntimeCode { get; } = runtimeCode;
    public Location? Location { get; } = location;

    public static ContractInfo? Create(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        if(context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken) is not INamedTypeSymbol symbol
            || !symbol.AllInterfaces.Any(static type => type.Name == "IEvmContract" && IsContractNamespace(type)))
        {
            return null;
        }

        int abiFileCount = 0;
        int bytecodeCount = 0;
        AttributeData? abiFile = null;
        AttributeData? bytecode = null;
        foreach(var attribute in symbol.GetAttributes())
        {
            if(attribute.AttributeClass is not { } type || !IsContractNamespace(type))
            {
                continue;
            }

            switch(type.Name)
            {
                case "AbiFileAttribute":
                    abiFileCount++;
                    abiFile = attribute;
                    break;
                case "BytecodeAttribute":
                    bytecodeCount++;
                    bytecode = attribute;
                    break;
            }
        }

        if(abiFileCount == 0 && bytecodeCount == 0)
        {
            return null;
        }

        bool isPartial = symbol.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax(cancellationToken) is InterfaceDeclarationSyntax part && part.Modifiers.Any(SyntaxKind.PartialKeyword));

        return new ContractInfo(
            symbol.ContainingNamespace.IsGlobalNamespace
                ? String.Empty
                : symbol.ContainingNamespace.ToDisplayString(),
            symbol.Name,
            symbol.MetadataName,
            isPartial,
            abiFileCount,
            GetStringArgument(abiFile, 0),
            bytecodeCount,
            GetStringArgument(bytecode, 0),
            GetStringArgument(bytecode, 1),
            symbol.Locations.FirstOrDefault()
        );
    }

    public bool Equals(ContractInfo other)
        => Namespace == other.Namespace
            && Name == other.Name
            && MetadataName == other.MetadataName
            && IsPartial == other.IsPartial
            && AbiFileAttributeCount == other.AbiFileAttributeCount
            && AbiFileName == other.AbiFileName
            && BytecodeAttributeCount == other.BytecodeAttributeCount
            && InitCode == other.InitCode
            && RuntimeCode == other.RuntimeCode
            && LocationsEqual(Location, other.Location);

    public override bool Equals(object? obj)
        => obj is ContractInfo other && Equals(other);

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(Namespace, StringComparer.Ordinal);
        hashCode.Add(Name, StringComparer.Ordinal);
        hashCode.Add(MetadataName, StringComparer.Ordinal);
        hashCode.Add(IsPartial);
        hashCode.Add(AbiFileAttributeCount);
        hashCode.Add(AbiFileName, StringComparer.Ordinal);
        hashCode.Add(BytecodeAttributeCount);
        hashCode.Add(InitCode, StringComparer.Ordinal);
        hashCode.Add(RuntimeCode, StringComparer.Ordinal);
        hashCode.Add(Location?.SourceTree);
        hashCode.Add(Location?.SourceSpan);
        return hashCode.ToHashCode();
    }

    private static bool LocationsEqual(Location? left, Location? right)
        => left is null || right is null
            ? left is null && right is null
            : left.SourceTree == right.SourceTree
            && left.SourceSpan.Equals(right.SourceSpan);

    private static bool IsContractNamespace(INamedTypeSymbol type)
        => type.ContainingNamespace is
        {
            Name: "Contract",
            ContainingNamespace: { Name: "EtherSharp", ContainingNamespace.IsGlobalNamespace: true }
        };

    private static string? GetStringArgument(AttributeData? attribute, int index)
        => attribute is not null && attribute.ConstructorArguments.Length > index
            && attribute.ConstructorArguments[index] is { Kind: TypedConstantKind.Primitive, Value: string value }
                ? value
                : null;
}
