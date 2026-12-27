using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Git.Branches;
using LouisAgent.Api.Endpoints.Git.Changes;
using LouisAgent.Api.Endpoints.Git.Commits;
using LouisAgent.Api.Endpoints.Info;
using LouisAgent.Api.Endpoints.Routing.Doors;
using LouisAgent.Api.Endpoints.Sessions;
using LouisAgent.Api.Endpoints.Skills;
using LouisAgent.Api.Endpoints.Workspace;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Routes;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Core.Hosting;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Api.Endpoints.Routing;

/// <summary>
/// The API in one place: the services its endpoints take and the calls that map them. <c>Program.cs</c> and the route
/// tests both build the API through it, so the table the tests see is the one that runs, and a route mapped in
/// <c>Program.cs</c> fails a test. Every route but <c>/health</c> is under <see cref="Version"/>, the one place the
/// version is written. The admin portal's parts are built by the host and mapped on what <see cref="MapApi"/>
/// returns.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class ApiMap
{
    /// <summary>
    /// The version every route but the probe lives under; a breaking change adds <c>/v2</c> beside it.
    /// </summary>
    public const string Version = "/v1";

    /// <summary>
    /// The services the endpoints take, from the host the agent was built as, its agent's settings by type unless the
    /// host's builder already gave them.
    /// </summary>
    public static IServiceCollection AddApi(this IServiceCollection services, AgentHostContext host,
        OpenDoorOptions? openDoor = null)
    {
        services.AddSingleton(host);
        services.TryAddSingleton(host.Agent);
        return services.AddApi(openDoor);
    }

    /// <summary>
    /// The services the endpoints take, from the host's context in the container, read the first time a service asks
    /// for it, as the builder registers it; the API's settings bound from the host's configuration, a door given
    /// here standing in for the settings' own.
    /// </summary>
    public static IServiceCollection AddApi(this IServiceCollection services, OpenDoorOptions? openDoor = null)
    {
        if (openDoor is not null) services.AddSingleton(openDoor);
        ApiSettingsBinding.Add(services);

        // The guide's door: shut unless the settings name an identity and a cap. It asks the sessions whether one is
        // there, so a visitor's session lost to a restart is told it is gone.
        services.AddSingleton(provider => new OpenDoor(provider.GetRequiredService<OpenDoorOptions>(),
            holds: id => provider.GetRequiredService<AgentSessions>().HoldingAsync(id)));
        // host.Engine (every toolset this instance can load) serves /v1/workspace and /v1/git; sessions get their own.
        services.AddSingleton(provider => provider.GetRequiredService<AgentHostContext>().Engine);
        services.AddSingleton(provider => provider.GetRequiredService<AgentHostContext>().Engines);
        // Where the sessions are kept beyond this process: a store the host registered first, else the one the
        // settings pick, on the database they name, which what else the host keeps there shares.
        services.TryAddSingleton(SessionStoreFor);
        services.AddSingleton<AgentSessions>();
        // What a library outside the API may know of a chat, the sessions staying the API's own.
        services.AddSingleton<IChatFacts, SessionChatFacts>();
        services.AddSingleton(provider =>
            new WorkspaceBoundary(provider.GetRequiredService<AgentHostContext>().Engine.WorkspaceRoot));
        return services;
    }

    /// <summary>The store the settings pick: MongoDB on the database they name, else memory.</summary>
    private static ISessionStore SessionStoreFor(IServiceProvider provider)
    {
        var database = provider.GetRequiredService<SessionDatabase>().Database;
        var retention = provider.GetRequiredService<SessionStoreOptions>().Retention;
        return database is null ? new InMemorySessionStore() : new MongoSessionStore(database, retention);
    }

    /// <summary>
    /// Maps every route of the agent's API and returns the <c>/v1</c> group the admin portal maps its routes on.
    /// </summary>
    public static IEndpointRouteBuilder MapApi(this WebApplication app, AgentHostContext host)
    {
        app.MapHealth();

        var v1 = app.MapGroup(Version);
        v1.MapInfo(host);
        v1.MapWorkspace();
        v1.MapGitChanges();
        v1.MapGitCommits();
        v1.MapGitBranches();
        v1.MapSessions(host);
        v1.MapSkills();

        // A /v1 path no route matches is the API's JSON 404, not the web app's page (which the fallback outside /v1
        // would serve).
        v1.MapFallback("{**path}", UnknownRoute).WithCallers(RouteDoors.NoRoute);
        return v1;
    }

    /// <summary>
    /// A <c>/v1</c> group for a host's own routes, beside the API's: the version is still written in this one
    /// place, and the host marks each route with who may call it, as the API's are marked.
    /// </summary>
    public static RouteGroupBuilder MapHostGroup(this WebApplication app) => app.MapGroup(Version);

    /// <summary>The 404 for a <c>/v1</c> path no route matches, naming the path.</summary>
    private static JsonHttpResult<ApiError> UnknownRoute(string path)
    {
        var unknown = new UnknownRouteHoles(path);
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownRoute, unknown));
    }
}
