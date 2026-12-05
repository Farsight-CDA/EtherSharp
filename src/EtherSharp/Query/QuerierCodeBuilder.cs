using EtherSharp.Contract;
using System.Buffers.Binary;
using System.Diagnostics;

namespace EtherSharp.Query;

/// <summary>
/// Constructs a querier runtime containing only explicitly requested operation handlers.
/// </summary>
internal static partial class QuerierCodeBuilder
{
    private readonly record struct CodeRegion(QueryOperationId OperationId, int Offset, int Length);

    private readonly record struct JumpReference(int Offset, int Target);

    /// <summary>
    /// Creates a runtime for the supplied unique, implemented operation IDs, in any order.
    /// </summary>
    /// <param name="operationIds">The operations the runtime must handle.</param>
    /// <param name="usesStateOverrides">Whether the runtime runs with state overrides, which changes how flash calls execute.</param>
    public static EVMRuntimeCode CreateRuntime(ReadOnlySpan<QueryOperationId> operationIds, bool usesStateOverrides)
    {
        Span<bool> includedRegions = stackalloc bool[_regions.Length];
        int removedLength = 0;
        for(int i = 0; i < _regions.Length; i++)
        {
            includedRegions[i] = IsRequired(_regions[i].OperationId, operationIds, usesStateOverrides);
            if(!includedRegions[i])
            {
                removedLength += _regions[i].Length;
            }
        }

        if(removedLength == 0)
        {
            return new EVMRuntimeCode(Template.AsMemory());
        }

        var template = Template.AsSpan();
        byte[] byteCode = new byte[template.Length - removedLength];
        int sourceOffset = 0;
        int outputOffset = 0;

        for(int i = 0; i < _regions.Length; i++)
        {
            if(includedRegions[i])
            {
                continue;
            }

            var region = _regions[i];
            int length = region.Offset - sourceOffset;
            template.Slice(sourceOffset, length).CopyTo(byteCode.AsSpan(outputOffset));
            outputOffset += length;
            sourceOffset = region.Offset + region.Length;
        }

        template[sourceOffset..].CopyTo(byteCode.AsSpan(outputOffset));

        foreach(var reference in _jumpReferences)
        {
            int offset = TranslateOffset(reference.Offset, includedRegions);
            if(offset < 0)
            {
                continue;
            }

            int target = TranslateOffset(reference.Target, includedRegions);
            Debug.Assert(target >= 0, "A retained jump cannot target an omitted operation handler.");
            BinaryPrimitives.WriteUInt16BigEndian(byteCode.AsSpan(offset + 1), checked((ushort) target));
        }

        return new EVMRuntimeCode(byteCode);
    }

    private static bool IsRequired(
        QueryOperationId regionOperationId,
        ReadOnlySpan<QueryOperationId> operationIds,
        bool usesStateOverrides
    ) => regionOperationId switch
    {
        // One handler serves all call variants. With state overrides flash calls are plain calls to installed code.
        QueryOperationId.Call => operationIds.ContainsAny(
                [
                    QueryOperationId.Call,
                    QueryOperationId.CallAndMeasureGas,
                    QueryOperationId.CallWithGasLimit,
                    QueryOperationId.CallWithGasLimitAndMeasureGas
                ]
            )
            || (usesStateOverrides && operationIds.Contains(QueryOperationId.FlashCall)),
        QueryOperationId.FlashCall or QueryOperationId.DeployFlashCode => !usesStateOverrides
            && operationIds.Contains(QueryOperationId.FlashCall),
        _ => operationIds.Contains(regionOperationId)
    };

    private static int TranslateOffset(int offset, ReadOnlySpan<bool> includedRegions)
    {
        int removedLength = 0;
        for(int i = 0; i < _regions.Length; i++)
        {
            var region = _regions[i];
            if(offset < region.Offset)
            {
                break;
            }

            if(includedRegions[i])
            {
                continue;
            }

            if(offset < region.Offset + region.Length)
            {
                return -1;
            }

            removedLength += region.Length;
        }

        return offset - removedLength;
    }
}
