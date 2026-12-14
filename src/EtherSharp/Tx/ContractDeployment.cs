using EtherSharp.Contract;
using EtherSharp.Numerics;
using EtherSharp.Types;

namespace EtherSharp.Tx;

internal sealed class ContractDeployment(EvmInitCode initCode, UInt256 value) : ITxInput<EvmRuntimeCode>
{
    public Address? To => null;
    public UInt256 Value { get; } = value;
    public ReadOnlyMemory<byte> Data { get; } = initCode.ByteCode;

    public EvmRuntimeCode ReadResultFrom(ReadOnlyMemory<byte> data)
        => new EvmRuntimeCode(data);
}
