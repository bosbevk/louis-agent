using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Mcp.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Mcp;

/// <summary>
/// Keeps another site's web page from calling the tools through the browser of someone who can reach the server. It
/// holds with the server's key on or off.
/// </summary>
/// <seealso href="https://modelcontextprotocol.io/specification/2025-11-25/basic/transports#security-warning">MCP: a server must check the Origin header</seealso>
internal static class McpOriginGate
{
    /// <summary>Puts the origin check in front of every request, so a refused one reaches nothing after it.</summary>
    public static void Use(WebApplication app) =>
        app.Use(async (context, next) =>
        {
            if (ThisMachine.AllowsOrigins(context.Request.Headers.Origin))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync(MessageText.Format(McpText.ForeignOrigin));
        });
}
