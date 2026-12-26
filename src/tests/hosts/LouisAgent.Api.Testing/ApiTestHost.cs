using LouisAgent.Abstractions.Packs;
using Microsoft.Extensions.DependencyInjection;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Sessions.Replay.Store;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Testing;

/// <summary>
/// The API as `ApiStartup` builds it, but in memory on a test server with no port: the same key gate, routes and
/// admin parts. The agent behind it never calls a model unless the test gives one, and the admin parts have no admin
/// key unless the test gives one.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class ApiTestHost
{
    /// <summary>The repository's folder, found from where the tests run.</summary>
    public static string RepoRoot { get; } =
        TestPaths.RepoRoot;

    /// <summary>
    /// The skills folder the test agent writes to, an empty one of the tests' own, not a product's, made once
    /// for the run.
    /// </summary>
    private static string SkillsFolder { get; } = Directory.CreateTempSubdirectory("api-test-skills-").FullName;

    /// <summary>
    /// Starts the API in memory the way ApiStartup builds it, on a test server with no port. Give it an admin key to
    /// open the admin portal. A test that writes or commits gives its own workspace folder, and one that sends a
    /// message gives the model that answers it, one that upgrades the skills gives their seed, and a process that owns
    /// a skills folder gives it, and listens on a port. A library a site's API maps beside the API's own adds its
    /// services and its routes on the API's group, as the site's program does; a test that plays a signed-in person
    /// puts them on the request before the gate, and one about the model a chat runs on names the host's profiles.
    /// A test that reads the record gives a sink of its own, so no other test's lines mix with its own. It stands
    /// behind a proxy that forwards the caller's address, as a deployed site does, unless the test says it has none,
    /// and its limits are the defaults unless the test names its own, as is its approval policy.
    /// </summary>
    public static WebApplication Build(string? apiKey = null, string? workspaceRoot = null, string? adminKey = null,
        IChatClient? model = null, IReadOnlyList<IAgentPack>? morePacks = null,
        IReadOnlyList<IAgentIdentity>? moreIdentities = null, OpenDoorOptions? openDoor = null,
        IReadOnlyDictionary<string, Uri>? agentPeers = null, bool streamPace = false,
        Action<WebApplicationBuilder, AgentHostContext>? services = null, Action<IEndpointRouteBuilder>? routes = null,
        string? replayDirectory = null, AgentHostContext? host = null,
        Action<IApplicationBuilder>? beforeTheGate = null, string? skillsSeed = null, string? skillsFolder = null,
        bool onAPort = false, LlmSettings? llm = null, IAuditSink? audit = null, bool behindAProxy = true,
        EngineLimits? limits = null, IApprovalPolicy? approvals = null)
    {
        // The same services as ApiStartup, on an in-memory test server instead of a port; a test that built its
        // own host, a product's catalogue on its own settings, gives it whole.
        host ??= HostContext(workspaceRoot ?? RepoRoot, model ?? new NoModel(), morePacks, moreIdentities,
            agentPeers, streamPace, replayDirectory, skillsSeed, skillsFolder, llm, audit, limits, approvals);
        var builder = WebApplication.CreateBuilder();
        // A host reached over real HTTP, from another process or by an agent's ask of itself, listens on a free port
        // of this machine; every other test uses the in-memory server.
        if (onAPort) builder.WebHost.UseUrls("http://127.0.0.1:0");
        else builder.WebHost.UseTestServer();
        // ASP.NET's own switch, ASPNETCORE_FORWARDEDHEADERS_ENABLED in a deployment: the last forwarded address
        // becomes the connection's.
        if (behindAProxy) builder.WebHost.UseSetting("ForwardedHeaders_Enabled", "true");
        builder.Services.AddApi(host, openDoor ?? OpenDoorOptions.Shut);
        services?.Invoke(builder, host);
        var app = builder.Build();

        // What runs before the gate, as the accounts' middleware does: a test that plays a signed-in person.
        beforeTheGate?.Invoke(app);
        // With a key the gate checks it; with none every call is the operator's, as with the check off on purpose.
        if (apiKey is not null) app.UseAgentKey(apiKey, app.Services.GetRequiredService<OpenDoor>());
        else app.UseNoKey();
        var api = app.MapApi(host);
        api.MapAdmin(adminKey);
        routes?.Invoke(api);
        return app;
    }

    /// <summary>Every route the API maps, endpoint by endpoint.</summary>
    public static IReadOnlyList<RouteEndpoint> ListRoutes(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
        .ToList();

    /// <summary>
    /// The route's pattern with its group prefix and constraints (<c>/v1/admin/sessions/{id}/mine</c>); every route's
    /// starts with a slash.
    /// </summary>
    public static string ReadPattern(RouteEndpoint endpoint)
    {
        string text = endpoint.RoutePattern.RawText ?? "";
        Assert.That(text, Does.StartWith("/"), "a route's raw pattern names its whole path, group prefix included");
        return text;
    }

    /// <summary>
    /// The route as <c>METHOD /pattern</c>: its methods joined with commas, or <c>ANY</c> for a route that takes every
    /// method.
    /// </summary>
    public static string DescribeRoute(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
        string method = methods is { Count: > 0 } ? string.Join(",", methods) : "ANY";
        return $"{method} {ReadPattern(endpoint)}";
    }

    /// <summary>Who may call the route, as the key gate reads it.</summary>
    public static RouteAccess ReadAccess(RouteEndpoint endpoint) =>
        AgentKeyGate.AccessFor(new PathString(ReadPattern(endpoint)), endpoint);

    /// <summary>An agent with no model, for a test about how the API starts up.</summary>
    public static AgentHostContext BareHost() => HostContext(RepoRoot, new NoModel());

    /// <summary>
    /// The agent the test API runs: the test agent and any identity a test adds, no product, on the test agent's
    /// packs, the tests' own tools and any a test adds, with this workspace and model, the peers a test names (none by
    /// default), its words paced when a test says so, its recordings kept where a test says, and the profiles a test
    /// names, each answering with the test's model (none by default, so it offers no pair), its record kept in the
    /// sink a test gives, else the shared one, and its limits and its approval policy a test's own, else the defaults.
    /// </summary>
    private static AgentHostContext HostContext(string workspaceRoot, IChatClient model,
        IReadOnlyList<IAgentPack>? morePacks = null, IReadOnlyList<IAgentIdentity>? moreIdentities = null,
        IReadOnlyDictionary<string, Uri>? agentPeers = null, bool streamPace = false, string? replayDirectory = null,
        string? skillsSeed = null, string? skillsFolder = null, LlmSettings? llm = null, IAuditSink? audit = null,
        EngineLimits? limits = null, IApprovalPolicy? approvals = null)
    {
        llm ??= new LlmSettings();
        var options = new AgentOptions
        {
            WorkspaceRoot = workspaceRoot,
            SkillsDirectory = skillsFolder ?? SkillsFolder,
            SkillsSeedDirectory = skillsSeed,
            RatesUrl = null,
            AgentPeers = agentPeers ?? new Dictionary<string, Uri>(),
            StreamPace = streamPace,
            ReplayDirectory = replayDirectory
        };
        // A test may add an identity beside the test agent (a session names its identity), and its packs.
        var catalog = new AgentCatalog([TestAgent.Identity, .. moreIdentities ?? []],
            [.. TestAgent.Packs, TestTools.Pack, .. morePacks ?? []]);
        // As a host's composition root does: the web, an in-memory record, the test's approval policy, else core's
        // default, and the recordings store the settings name.
        var services = new HostServices(WebAccess.Create, Approvals: approvals);
        var defaults = new AgentEngineParts(limits ?? new EngineLimits())
        {
            Approvals = services.ApprovalsOrDefault,
            Audit = audit ?? InMemoryAuditSink.Shared
        }
            .WithRecordings(ReplayStore.From(options));
        var parts = new AgentEngineFactoryParts(model, options, defaults)
        {
            Services = services,
            Catalog = catalog,
            SessionLlms = TestModels.SessionLlmsOf(llm, model),
            Pairs = llm.Pairs()
        };
        var engines = new AgentEngineFactory(parts);
        var engine = engines.GetOrCreate(engines.Available);
        return new AgentHostContext(engine, llm.HostProfile(), options, PriceTable.Empty, ExchangeRates.Empty,
            DisplayCurrency.Charged("USD"), engines);
    }

    /// <summary>A chat client that is never called: a route test that sends no message gets it.</summary>
    private sealed class NoModel : IChatClient
    {
        /// <summary>Never called: no route test sends a message.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        /// <summary>Never called: no route test streams a message.</summary>
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <summary>Has no services to offer.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Nothing to clean up.</summary>
        public void Dispose()
        {
        }
    }
}
