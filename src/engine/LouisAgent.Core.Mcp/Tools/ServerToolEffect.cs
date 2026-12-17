using LouisAgent.Core.Agent.Tools;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// What a server's own hints about a tool count for: one thing, that a trusted server's tool only reads.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal static class ServerToolEffect
{
    /// <summary>A read of something outside: it changes nothing, so a repeat does no harm.</summary>
    private static readonly ToolEffect Read = new(ReadOnly: true, Destructive: false, Idempotent: true,
        OpenWorld: true);

    /// <summary>
    /// The effect a server's tool carries: a read's, when a trusted server says so and doesn't also say it destroys.
    /// Any other tool carries none, so it is taken for the worst.
    /// </summary>
    public static ToolEffect? Of(Tool tool, bool trusted)
    {
        if (!trusted || tool.Annotations is not { ReadOnlyHint: true } hints) return null;

        // MCP's default for a tool that doesn't say is that it destroys, but it gives that hint a meaning only for one
        // that isn't a read. So a read that leaves it out is a read, and one that says both contradicts itself.
        return hints.DestructiveHint is true ? null : Read;
    }
}
