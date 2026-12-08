using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using LouisAgent.Abstractions.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Tools;

/// <summary>
/// What a tool does to the world, as MCP's four hints: read once from the tool's method when its function is made, then
/// asked of the function by every reader, the approval policy and the MCP server alike.
/// </summary>
/// <remarks>
/// A descriptor: discovery reads the declaration once and attaches it to the function under <see cref="Key"/>, so a
/// reader never looks at an attribute and every reader sees the same effect. A tool that declared nothing, or a
/// function made from no method of ours, reads as <see cref="Undeclared"/>, MCP's defaults for a bare tool.
/// </remarks>
/// <param name="ReadOnly">Whether it leaves the state it observes unchanged.</param>
/// <param name="Destructive">Whether it can delete, overwrite or cause a harmful change; never, when read-only.</param>
/// <param name="Idempotent">Whether a repeat with the same arguments leaves the same state.</param>
/// <param name="OpenWorld">Whether it can affect or reach anything outside its local environment.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record ToolEffect(bool ReadOnly, bool Destructive, bool Idempotent, bool OpenWorld)
{
    /// <summary>
    /// The key the effect sits under in a function's additional properties, named for this type so no other part's
    /// key can take it.
    /// </summary>
    public static string Key { get; } = typeof(ToolEffect).FullName!;

    /// <summary>A tool that declared nothing: not read-only, destructive, not idempotent, and open-world.</summary>
    public static ToolEffect Undeclared { get; } = new(ReadOnly: false, Destructive: true, Idempotent: false,
        OpenWorld: true);

    /// <summary>The effect a tool's method declares, or <see cref="Undeclared"/> when it declares none.</summary>
    public static ToolEffect Of(MethodInfo method)
    {
        if (method.GetCustomAttribute<ToolEffectAttribute>(inherit: true) is not { } declared) return Undeclared;

        // MCP reads the destructive hint only for a tool that isn't read-only, so a read is never destructive.
        return new ToolEffect(declared.ReadOnly, declared.Destructive && !declared.ReadOnly, declared.Idempotent,
            declared.OpenWorld);
    }

    /// <summary>The effect a function carries, or <see cref="Undeclared"/> when it carries none.</summary>
    public static ToolEffect Of(AITool tool) => IsCarriedBy(tool, out ToolEffect? effect) ? effect : Undeclared;

    /// <summary>Whether the function carries an effect its method declared, rather than none at all.</summary>
    public static bool IsCarriedBy(AITool tool) => IsCarriedBy(tool, out _);

    /// <summary>The effect a function carries, when it carries one.</summary>
    private static bool IsCarriedBy(AITool tool, [NotNullWhen(true)] out ToolEffect? effect)
    {
        effect = tool.AdditionalProperties.TryGetValue(Key, out object? carried) ? carried as ToolEffect : null;
        return effect is not null;
    }
}
