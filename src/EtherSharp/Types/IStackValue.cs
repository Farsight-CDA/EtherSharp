using EtherSharp.Numerics;

namespace EtherSharp.Types;

internal interface IStackValue<TSelf>
    where TSelf : struct, IStackValue<TSelf>
{
    static abstract TSelf FromStackWord(in UInt256 value);
    static abstract UInt256 ToStackWord(in TSelf value);
}
