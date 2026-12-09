using EtherSharp.Contract;
using EtherSharp.Types;
using System.Buffers.Binary;

namespace EtherSharp.Query;

/// <summary>
/// Describes the querier's custom query protocol.
/// </summary>
public partial interface IQuerier
{
    /// <summary>
    /// Describes the fixed account <see cref="IQuerierDelegate"/> code delegates query calls to.
    /// </summary>
    public static class StateOverride
    {
        /// <summary>
        /// Gets the fixed simulation-only account address.
        /// </summary>
        public static Address Address { get; } = Address.Parse("0x0000000000000000000000000000000000455351");
    }

    /// <summary>
    /// Functions implemented by the querier's custom protocol.
    /// </summary>
    public static class Functions
    {
        /// <summary>
        /// Encodes and executes query operations.
        /// </summary>
        public static class Query
        {
            // Deployment: opcode (1), initcode length (2), initcode.
            private const int DEPLOYMENT_HEADER_LENGTH = 3;

            /// <summary>
            /// Gets the length of the payload encoding all supplied operations.
            /// </summary>
            public static int GetPayloadLength(
                IReadOnlyList<IQueryOperation> queries,
                IReadOnlyDictionary<Address, EVMRuntimeCode>? flashCodes,
                QueryEncodingContext context
            )
            {
                int payloadLength = 0;

                foreach(var runtimeCode in GetDeployments(flashCodes, context))
                {
                    payloadLength += DEPLOYMENT_HEADER_LENGTH + EVMInitCode.GetLengthFromRuntimeCode(runtimeCode);
                }

                foreach(var query in queries)
                {
                    payloadLength += query.GetCallDataLength(context);
                }

                return payloadLength;
            }

            /// <summary>
            /// Encodes all supplied operations into one query payload.
            /// </summary>
            /// <remarks>
            /// <paramref name="buffer"/> must be zeroed and exactly <see cref="GetPayloadLength"/> bytes long.
            /// Without state overrides the payload starts by deploying <paramref name="flashCodes"/>, which state overrides
            /// install instead.
            /// </remarks>
            public static void Encode(
                Span<byte> buffer,
                IReadOnlyList<IQueryOperation> queries,
                IReadOnlyDictionary<Address, EVMRuntimeCode>? flashCodes,
                QueryEncodingContext context
            )
            {
                foreach(var runtimeCode in GetDeployments(flashCodes, context))
                {
                    int initCodeLength = EVMInitCode.GetLengthFromRuntimeCode(runtimeCode);
                    buffer[0] = (byte) QueryOperationId.DeployFlashCode;
                    BinaryPrimitives.WriteUInt16BigEndian(buffer[1..DEPLOYMENT_HEADER_LENGTH], checked((ushort) initCodeLength));
                    EVMInitCode.WriteFromRuntimeCode(runtimeCode, buffer[DEPLOYMENT_HEADER_LENGTH..]);
                    buffer = buffer[(DEPLOYMENT_HEADER_LENGTH + initCodeLength)..];
                }

                foreach(var query in queries)
                {
                    int length = query.GetCallDataLength(context);
                    query.Encode(buffer[..length], context);
                    buffer = buffer[length..];
                }

                if(!buffer.IsEmpty)
                {
                    throw new ArgumentException("Buffer is longer than the encoded payload.", nameof(buffer));
                }
            }

            private static IEnumerable<EVMRuntimeCode> GetDeployments(
                IReadOnlyDictionary<Address, EVMRuntimeCode>? flashCodes,
                QueryEncodingContext context
            ) => context.UsesStateOverrides || flashCodes is null
                ? []
                : flashCodes.Values;
        }
    }
}
