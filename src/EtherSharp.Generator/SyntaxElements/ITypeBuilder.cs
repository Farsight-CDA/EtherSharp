using System.Text;

namespace EtherSharp.Generator.SyntaxElements;

public interface ITypeBuilder : ISyntaxBuilder
{
    public string TypeName { get; }

    public string Build();
    public void AppendTo(StringBuilder output);
    public SyntaxId GetContentId();
}
