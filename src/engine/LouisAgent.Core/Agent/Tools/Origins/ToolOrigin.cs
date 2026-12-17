using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Tools.Origins;

/// <summary>
/// Which other server a tool came from, carried on its function, so a host that gives our tools out can leave it out.
/// </summary>
/// <remarks>
/// A descriptor, as <see cref="ToolEffect"/> is: it sits under <see cref="Key"/> in the function's own properties,
/// which every wrapper the engine puts around a tool hands on, so a reader asks whatever function it is given.
/// </remarks>
/// <param name="Server">The server's name in the host's settings.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed record ToolOrigin(string Server)
{
    /// <summary>The key it sits under in a function's additional properties, named for this type.</summary>
    public static string Key { get; } = typeof(ToolOrigin).FullName!;

    /// <summary>Where a tool came from, or nothing when it is one of ours.</summary>
    public static ToolOrigin? Of(AITool tool) =>
        tool.AdditionalProperties.TryGetValue(Key, out object? carried) ? carried as ToolOrigin : null;
}
