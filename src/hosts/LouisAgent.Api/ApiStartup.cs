using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Endpoints.Routing.Doors;
using LouisAgent.Api.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes;

namespace LouisAgent.Api;

/// <summary>
/// The API as building blocks your program calls: HTTP for the agent, every reply JSON and a message's answer streaming
/// as Server-Sent Events shaped like Claude's. Your program adds its own web app between the key check and the routes.
/// </summary>
/// <remarks>
/// Extension Methods, the way ASP.NET itself is put together: a program reads as the app it is, and this library never
/// names a pack or a web app, which a package couldn't reference anyway. The cost is that a program could forget a
/// block, so the routes fail closed: they refuse to map until the key check has run.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class ApiStartup
{
    /// <summary>Marks that the key check has run, for the routes to see.</summary>
    private const string KeyChecked = "LouisAgent.Api.KeyChecked";

    /// <summary>The key that holds the API's own key, as a host's configuration names it.</summary>
    internal const string ApiKeyKey = "Api:ApiKey";

    /// <summary>The key that says whether the API may serve without its own key.</summary>
    private const string AuthKey = "Api:Auth";

    /// <summary>The services the API's routes need, for the agent you built.</summary>
    public static WebApplicationBuilder AddLouisAgentApi(this WebApplicationBuilder builder, AgentHostContext host)
    {
        builder.Services.AddApi(host);
        return builder;
    }

    /// <summary>
    /// The agent can run shell commands and write files, so its calls must present <c>Api:ApiKey</c>; which calls is
    /// AgentKeyGate's rule. Without a key the API refuses to start, here, before it listens, unless <c>Api:Auth</c> is
    /// off on purpose, the host has no accounts and <c>Agent:AuditHashKey</c> is empty (HostAuth is core's one rule for
    /// this and for the MCP server over HTTP).
    /// </summary>
    public static WebApplication UseLouisAgentKey(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<ApiSettings>();
        string? apiKey = settings.ApiKey;
        bool lastingHashKey = app.Services.GetRequiredService<AgentOptions>().AuditHashKey is not null;
        // Read here, so a product that can't be right stops the start with the key check off too.
        app.Services.GetRequiredService<ProductHosts>();
        // Asked of every program, also of one that puts the accounts in by hand: here both sides are known.
        bool hasAccounts = RouteDoors.HasAccounts(app.Services);
        if (hasAccounts && app.Services.GetService<OpenDoorOptions>() is { Identities.Count: > 0 })
            throw new InvalidOperationException(MessageText.Format(ApiErrorMessage.AccountsWithTheVisitorsDoor));
        switch (HostAuth.AtStartup(settings.Auth, apiKey, lastingHashKey))
        {
            case HostAuthDecision.Refuse:
                var keyNeeded = new ApiKeyRequiredHoles(ApiKeyKey, AuthKey);
                throw new InvalidOperationException(MessageText.Format(ErrorMessage.ApiKeyRequired, keyNeeded));
            case HostAuthDecision.RefuseOpenWithLastingHashKey:
                var openWithKey = new OpenWithLastingHashKeyHoles(AuthKey);
                throw new InvalidOperationException(MessageText.Format(ErrorMessage.OpenWithLastingHashKey,
                    openWithKey));
            case HostAuthDecision.StartOpen when hasAccounts:
                throw new InvalidOperationException(MessageText.Format(ApiErrorMessage.AccountsWithTheKeyCheckOff));
            case HostAuthDecision.StartOpen:
                AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api").Log(LogLevel.Warning, ApiLogMessage.NoApiKey);
                app.UseNoKey();
                break;
            case HostAuthDecision.Start:
                app.UseAgentKey(apiKey!,
                    app.Services.GetRequiredService<OpenDoor>()); // apiKey is set whenever the decision is Start
                break;
        }

        ((IApplicationBuilder)app).Properties[KeyChecked] = true;
        return app;
    }

    /// <summary>
    /// Every route of the agent's API and the admin portal, and what the portal starts in the background. It refuses to
    /// map if your program never called <see cref="UseLouisAgentKey"/>.
    /// </summary>
    public static WebApplication MapLouisAgentApi(this WebApplication app, AgentHostContext host)
    {
        RequireKeyChecked(app);

        // Every route of the agent's API is mapped by ApiMap, so the route tests build what runs, and the API's own
        // admin routes on the gated group.
        app.MapApi(host).MapAdmin(app.Services.GetRequiredService<AdminOptions>().Key);

        return app;
    }

    /// <summary>
    /// The <c>/v1</c> group for a host's own routes: a site's host maps what is its own beside the API's, marked
    /// with <see cref="RouteAccess"/>, or with who may call it where the host has accounts, and answered with
    /// <c>ApiErrors</c> as the API's are. It refuses to map if your program never called
    /// <see cref="UseLouisAgentKey"/>, as the API's own routes do.
    /// </summary>
    public static RouteGroupBuilder MapLouisAgentHostGroup(this WebApplication app)
    {
        RequireKeyChecked(app);
        return app.MapHostGroup();
    }

    /// <summary>
    /// Fail closed: a program that forgot the key check must not come up with these routes open.
    /// </summary>
    internal static void RequireKeyChecked(WebApplication app)
    {
        if (!((IApplicationBuilder)app).Properties.ContainsKey(KeyChecked))
            throw new InvalidOperationException(MessageText.Format(ApiLogMessage.KeyCheckMissing));
    }
}
