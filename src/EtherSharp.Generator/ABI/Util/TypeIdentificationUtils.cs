using Microsoft.CodeAnalysis;

namespace EtherSharp.Generator.ABI.Util;

internal static class TypeIdentificationUtils
{
    public static bool IsAbiFileAttribute(INamedTypeSymbol symbol)
        => symbol.Name == "AbiFileAttribute" && symbol.ContainingNamespace.ToDisplayString() == "EtherSharp.Contract";

    public static bool IsBytecodeAttribute(INamedTypeSymbol symbol)
        => symbol.Name == "BytecodeAttribute" && symbol.ContainingNamespace.ToDisplayString() == "EtherSharp.Contract";

    public static bool IsIEvmContract(INamedTypeSymbol symbol)
        => symbol.Name == "IEvmContract" && symbol.ContainingNamespace.ToDisplayString() == "EtherSharp.Contract";
}
