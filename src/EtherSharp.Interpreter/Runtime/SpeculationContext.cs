namespace EtherSharp.Interpreter.Runtime;

// A default context skips lookahead.
internal readonly record struct SpeculationContext(
    BytecodeFrame? Frame,
    int ProgramCounter,
    int StackDepth
);
