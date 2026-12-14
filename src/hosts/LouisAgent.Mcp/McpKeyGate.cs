using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes;
using LouisAgent.Mcp.Config;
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
/// <c>Mcp:ApiKey</c> is the server's own, apart from the API's and from what a host sends a peer, so each is rotated
/// or revoked without the others; a blank one is no key. Without it the server refuses to start before it listens,
/// unless <c>Mcp:Auth</c> is off, open on purpose, and <c>Agent:AuditHashKey</c> is empty (<c>HostAuth</c>, core's
/// one rule for this and for the API).
/// </remarks>
internal static class McpKeyGate
{
    /// <summary>The setting the server's key is read from, named when a key is required and missing.</summary>
    private const string KeySetting = $"{McpSettings.Section}:{nameof(McpSettings.ApiKey)}";

    /// <summary>The setting that says whether the server may serve without its key.</summary>
    private const string AuthSetting = $"{McpSettings.Section}:{nameof(McpSettings.Auth)}";

    /// <summary>
    /// Puts the key check in front of every request, or refuses to start when no key is set, or when it would serve
    /// open while <c>Agent:AuditHashKey</c> is set.
    /// </summary>
    public static void Use(WebApplication app, McpSettings settings, bool lastingHashKey)
    {
        string? apiKey = HostAuth.Key(settings.ApiKey);
        switch (HostAuth.AtStartup(settings.Auth, apiKey, lastingHashKey))
        {
            case HostAuthDecision.RefuseOpenWithLastingHashKey:
                var openWithKey = new OpenWithLastingHashKeyHoles(AuthSetting);
                throw new InvalidOperationException(MessageText.Format(ErrorMessage.OpenWithLastingHashKey,
                    openWithKey));
            // Anything this switch doesn't know refuses to start too: the server fails closed, never open by accident.
            case HostAuthDecision.Refuse:
            default:
                var keySetting = new ApiKeyRequiredHoles(KeySetting, AuthSetting);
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
