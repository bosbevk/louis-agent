namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// What a tool does to the world, declared on its method in MCP's four hints, so a policy can decide whether to run
/// it, ask a person first, or refuse it. A hint left out keeps MCP's default, and a tool method without it is refused
/// when the engine makes its function.
/// </summary>
/// <remarks>
/// The four, as each tool is classified: <see cref="ReadOnly"/>, does it leave the state it observes unchanged;
/// <see cref="Destructive"/>, can it delete, overwrite or otherwise cause a harmful change; <see cref="Idempotent"/>,
/// does calling it twice with the same arguments leave the same state as calling it once; <see cref="OpenWorld"/>, can
/// it affect or reach anything outside its local environment. A tool that runs code the model or the workspace chooses,
/// a command, a script, a build, a test, or a git command that fires the repository's hooks, counts as destructive and
/// open-world, since that code can do more than the tool's description says. A function the engine didn't describe has
/// no attribute to read, so it counts as destructive and open-world, and the audit record says its effect was assumed.
/// Parallel safety is another question and implies nothing here.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ToolEffectAttribute : Attribute
{
    /// <summary>Whether it leaves the state it observes unchanged; MCP's default is no.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>Whether it can delete, overwrite or cause a harmful change; MCP's default is yes.</summary>
    public bool Destructive { get; set; } = true;

    /// <summary>Whether a repeat with the same arguments leaves the same state; MCP's default is no.</summary>
    public bool Idempotent { get; set; }

    /// <summary>Whether it can affect or reach anything outside its local environment; MCP's default is yes.</summary>
    public bool OpenWorld { get; set; } = true;
}
