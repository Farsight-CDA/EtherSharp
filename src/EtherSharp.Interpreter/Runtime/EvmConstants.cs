namespace EtherSharp.Interpreter.Runtime;

/// <summary>Defines EVM execution limits and the size of the opcode table.</summary>
public static class EvmConstants
{
    /// <summary>Maximum number of 256-bit words on a frame's operand stack.</summary>
    public const int MAX_STACK_DEPTH = 1024;

    /// <summary>Maximum call or creation depth, with the top-level invocation at depth zero.</summary>
    public const int MAX_CALL_DEPTH = 1024;

    /// <summary>Number of preceding blocks whose hashes are accessible through <c>BLOCKHASH</c>.</summary>
    public const int MAX_RECENT_BLOCK_HASHES = 256;

    /// <summary>Number of possible opcode byte values, including undefined opcodes.</summary>
    public const int OPCODE_COUNT = Byte.MaxValue + 1;
}
