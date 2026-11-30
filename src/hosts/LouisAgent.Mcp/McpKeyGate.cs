using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes;
using LouisAgent.Mcp.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Mcp;

/// <summary>
/// The key every request to the MCP server over HTTP presents: the published tools run shell commands and write
/// files, so reachable over the network they are gated. Over stdio no key is needed, since the client is a child
/// process on this machine.
/// </summary>
/// <remarks>
/// MCP_API_KEY is apart from AGENT_API_KEY, the API's, so access to one can be rotated or revoked without the other;
/// it falls back to AGENT_API_KEY when unset or blank (a bare <c>MCP_API_KEY=</c> in an env file is no key), so one
/// shared key still works. With neither, the server refuses to start before it listens, unless AGENT_AUTH=off says it
/// is open on purpose (FX18, <c>HostAuth</c>, core's one rule for this and for the API).
/// </remarks>
internal static class McpKeyGate
{
    /// <summary>The settings the server's key is read from, named when a key is required and missing.</summary>
    private const string KeySettings = "MCP_API_KEY (or AGENT_API_KEY)";

    /// <summary>Puts the key check in front of every request, or refuses to start when no key is set.</summary>
    public static void Use(WebApplication app)
    {
        string? apiKey = HostAuth.Key(Environment.GetEnvironmentVariable("MCP_API_KEY"),
            Environment.GetEnvironmentVariable("AGENT_API_KEY"));
        switch (HostAuth.AtStartup(HostAuth.Mode(Environment.GetEnvironmentVariable("AGENT_AUTH")), apiKey))
        {
            // Anything this switch doesn't know refuses to start too: the server fails closed, never open by accident.
            case HostAuthDecision.Refuse:
            default:
                var keySetting = new ApiKeyRequiredHoles(KeySettings);
                throw new InvalidOperationException(MessageText.Format(ErrorMessage.ApiKeyRequired, keySetting));
            case HostAuthDecision.StartOpen:
                AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Mcp")
                    .Log(LogLevel.Warning, McpLogMessage.NoApiKey);
                break;
            // Start comes with a key: the decision says so, and the pattern lets the compiler see it.
            case HostAuthDecision.Start when apiKey is { } key:
                app.Use(async (context, next) =>
                {
                    if (HostAuth.HasKey(context.Request.Headers["x-api-key"].FirstOrDefault(),
                            context.Request.Headers.Authorization.FirstOrDefault(), key))
                    {
                        await next(context);
                        return;
                    }

                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsync(MessageText.Format(McpText.InvalidApiKey));
                });
                break;
        }
    }
}
