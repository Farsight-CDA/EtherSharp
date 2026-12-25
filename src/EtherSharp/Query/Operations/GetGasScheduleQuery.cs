using EtherSharp.ABI;
using EtherSharp.Contract;
using EtherSharp.Crypto;
using EtherSharp.Tx;
using EtherSharp.Types;

namespace EtherSharp.Query.Operations;

internal sealed class GetGasScheduleQuery : IQuery<GasSchedule>
{
    // Each sample runs GAS, PUSH1 value, PUSH1 slot, [opcode], GAS.
    // DUP4 (DUP2 after SSTORE consumes its arguments), SUB, PUSH1 offset, MSTORE
    // saves the delta. The first sample measures the overhead without an opcode.
    private static readonly EvmRuntimeCode _code = new EvmRuntimeCode(Convert.FromHexString(
        "5a600060005a8303600052" +   // baseline
        "5a60006001545a8303602052" + // cold SLOAD(1)
        "5a60006001545a8303604052" + // warm SLOAD(1)
        "5a60016001555a8103606052" + // SSTORE(1, 1)
        "60005450" +                 // warm slot 0
        "5a60016000555a8103608052" + // SSTORE(0, 1)
        "60a06000f3"                 // return five words
    ));
    private static readonly Bytes32 _codeHash = Keccak256.HashData(_code.ByteCode.Span);
    private static readonly Address _address = Address.FromRightAligned(_codeHash);
    private static readonly AccountOverride _probe = new AccountOverride(
        code: _code,
        // The reset slot must be nonzero at transaction start, not written by the probe.
        state: new Dictionary<Bytes32, Bytes32> { [Bytes32.Zero] = _codeHash }
    );
    private static readonly IQuery<GasSchedule> _call = IQuery.Call(
        IContractCall.ForRawContractCall(_address, 0, ReadOnlyMemory<byte>.Empty, Decode)
    );

    public static IQuery<GasSchedule> Instance { get; } = IQuery.Isolate(new GetGasScheduleQuery());

    int IQuery.OperationCount => _call.OperationCount;

    void IQuery.AddTo(IQueryPlan plan)
    {
        plan.AddStateOverride(_address, _probe);
        plan.Add(_call);
    }

    GasSchedule IQuery<GasSchedule>.ReadResultFrom(params ReadOnlySpan<ReadOnlyMemory<byte>> queryResults)
        => _call.ReadResultFrom(queryResults);

    private static GasSchedule Decode(ReadOnlyMemory<byte> data)
    {
        var decoder = new AbiDecoder(data);
        ulong overhead = decoder.UInt64();
        return new GasSchedule(
            checked(decoder.UInt64() - overhead),
            checked(decoder.UInt64() - overhead),
            checked(decoder.UInt64() - overhead),
            checked(decoder.UInt64() - overhead)
        );
    }
}
