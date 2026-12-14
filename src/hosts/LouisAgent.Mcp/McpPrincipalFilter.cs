using System.Security.Claims;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Mcp.Transport;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp;

/// <summary>
/// Names whom each tool call is for, from the way the server let its caller in, so the audit record says it on the
/// call's lines: over HTTP the key the request brought, or no one with <c>Mcp:Auth</c> off; over stdio the person at
/// this machine, whose client started the server.
/// </summary>
/// <remarks>
/// Decorator, on the MCP SDK's call-tool filter: it runs the SDK's call of the tool inside <c>TurnPrincipal.Use</c>,
/// and the engine's audited tool reads it where it writes the line, so no tool's arguments choose it.
/// </remarks>
/// <seealso href="https://csharp.sdk.modelcontextprotocol.io/v2/concepts/filters.html">The MCP C# SDK: filters</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
internal static class McpPrincipalFilter
{
    /// <summary>The filter for a server on this transport.</summary>
    public static McpRequestFilter<CallToolRequestParams, CallToolResult> For(McpTransport transport) =>
        next => async (context, cancellationToken) =>
        {
            using var _ = TurnPrincipal.Use(PrincipalOf(transport, context.User));
            return await next(context, cancellationToken);
        };

    /// <summary>
    /// Whom a call is for: over stdio the person at this machine, over HTTP whoever the key gate named on the request.
    /// </summary>
    private static TurnPrincipal? PrincipalOf(McpTransport transport, ClaimsPrincipal? user) =>
        transport == McpTransport.Stdio ? TurnPrincipal.ForThisMachine() : McpKeyGate.PrincipalOf(user);
}
