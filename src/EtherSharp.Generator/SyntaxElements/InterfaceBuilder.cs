using System.Text;

namespace EtherSharp.Generator.SyntaxElements;

public enum InterfaceVisibility
{
    None,
    Public,
    Internal
}

public sealed class InterfaceBuilder(string name)
{
    private readonly List<FunctionBuilder> _functions = [];
    private readonly List<string> _baseInterfaces = [];
    private readonly List<ITypeBuilder> _innerTypes = [];
    private readonly List<string> _rawContents = [];

    private readonly string _name = name;
    private InterfaceVisibility _visibility = InterfaceVisibility.None;
    private bool _isPartial;

    public InterfaceBuilder AddFunction(FunctionBuilder function)
    {
        _functions.Add(function);
        return this;
    }

    public InterfaceBuilder AddFunctions(IEnumerable<FunctionBuilder> functions)
    {
        _functions.AddRange(functions);
        return this;
    }

    public InterfaceBuilder AddBaseInterface(string name)
    {
        _baseInterfaces.Add(name);
        return this;
    }

    public InterfaceBuilder AddInnerType(ITypeBuilder typeBuilder)
    {
        _innerTypes.Add(typeBuilder);
        return this;
    }

    public InterfaceBuilder AddRawContent(string rawContent)
    {
        _rawContents.Add(rawContent);
        return this;
    }

    public InterfaceBuilder AddBaseTypes(IEnumerable<BaseType> baseTypes)
    {
        foreach(var baseType in baseTypes)
        {
            if(!baseType.IsInterface)
            {
                continue;
            }

            _ = AddBaseInterface(baseType.Name);
        }

        return this;
    }

    public InterfaceBuilder WithVisibility(InterfaceVisibility visibility)
    {
        _visibility = visibility;
        return this;
    }

    public InterfaceBuilder WithIsPartial(bool isPartial)
    {
        _isPartial = isPartial;
        return this;
    }

    public string Build()
    {
        var output = new StringBuilder();
        AppendTo(output);
        return output.ToString();
    }

    public void AppendTo(StringBuilder output)
    {
        output.Append(PrintVisibility(_visibility));
        if(_isPartial)
        {
            output.Append("partial ");
        }

        output.Append("interface ").Append(_name).Append(' ');
        if(_baseInterfaces.Count > 0)
        {
            output.Append(" : ").Append(String.Join(", ", _baseInterfaces));
        }

        output.Append(" \n{\n    ");
        foreach(var function in _functions)
        {
            function.AppendInterfaceDefinition(output);
            output.AppendLine();
        }

        foreach(var innerType in _innerTypes)
        {
            innerType.AppendTo(output);
            output.AppendLine();
        }

        foreach(string rawContent in _rawContents)
        {
            output.AppendLine(rawContent);
        }

        output.Append("\n}");
    }

    private static string PrintVisibility(InterfaceVisibility visibility)
        => visibility switch
        {
            InterfaceVisibility.None => "",
            InterfaceVisibility.Public => "public ",
            InterfaceVisibility.Internal => "internal ",
            _ => throw new NotSupportedException()
        };
}
