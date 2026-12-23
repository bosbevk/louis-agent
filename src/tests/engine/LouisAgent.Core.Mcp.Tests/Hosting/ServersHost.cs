using LouisAgent.Abstractions.Packs;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Testing.Audit;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// A program's host with servers in its settings, composed by the one line a product writes, on a clock the test moves
/// and a log it reads. Its model is made up, and says nothing unless a test gives it words.
/// </summary>
internal sealed class ServersHost : IAsyncDisposable
{
    /// <summary>The limits it runs on, no two of which a wait could be mistaken for.</summary>
    public static readonly McpServerLimits Limits = new() { CallTimeout = TimeSpan.FromSeconds(45) };

    private ServersHost(IHost host, HostsParts parts)
    {
        Host = host;
        Clock = parts.Clock;
        Log = parts.Log;
        Audit = parts.Audit;
    }

    /// <summary>The host itself.</summary>
    public IHost Host { get; }

    /// <summary>The clock it runs on.</summary>
    public WaitingClock Clock { get; }

    /// <summary>What the host logged, to the provider its program added.</summary>
    public KeptLog Log { get; }

    /// <summary>The audit record the host keeps, in memory.</summary>
    public InMemoryAuditSink Audit { get; }

    /// <summary>What its chats are opened from, built when it is first asked for, as a program's host does.</summary>
    public AgentHostContext Context => Host.Services.GetRequiredService<AgentHostContext>();

    /// <summary>The slots its watch keeps, by the server's name.</summary>
    public IReadOnlyDictionary<string, ServerSlot> Slots =>
        Host.Services.GetServices<IHostedService>().OfType<ServerWatch>().Single().Slots;

    /// <summary>
    /// A console host with these servers, and whatever else the program names before them, on a model that says
    /// nothing unless the test gives one.
    /// </summary>
    /// <param name="servers">The servers, by name.</param>
    /// <param name="before">What the program names before them.</param>
    /// <param name="model">The model, one that says nothing when none is given.</param>
    /// <param name="consoleLog">Which log lines its console shows; every one when none is given.</param>
    public static ServersHost Compose(Dictionary<string, McpServerOptions> servers,
        Action<LouisAgentBuilder>? before = null, IChatClient? model = null,
        ConsoleLogMode consoleLog = ConsoleLogMode.All)
    {
        var bare = new HostApplicationBuilderSettings { DisableDefaults = true };
        HostApplicationBuilder builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(bare);
        builder.Configuration[$"{CoreSettingsBinding.AgentSection}:{nameof(AgentOptions.ConsoleLog)}"] =
            consoleLog.Wire();
        HostsParts parts = AddServers(builder, servers, before, model);
        return new ServersHost(builder.Build(), parts);
    }

    /// <summary>
    /// Composes these servers into a host of any kind, as its program would, and gives the clock it will run on, the
    /// log it will write and the audit record it will keep.
    /// </summary>
    public static HostsParts AddServers(IHostApplicationBuilder builder, Dictionary<string, McpServerOptions> servers,
        Action<LouisAgentBuilder>? before = null, IChatClient? model = null,
        Func<ToolModels, IAgentPack>? packOnModels = null)
    {
        var parts = new HostsParts(new WaitingClock(), new KeptLog(), new InMemoryAuditSink());
        builder.Configuration.AddInMemoryCollection(servers.SelectMany(server => KeysOf(server.Key, server.Value)));
        builder.Configuration[$"{McpServerLimits.Section}:{nameof(McpServerLimits.CallTimeout)}"] =
            $"{Limits.CallTimeout}";
        builder.Services.AddSingleton<TimeProvider>(parts.Clock);
        builder.AddLouisAgent(agent =>
        {
            agent.Audit(parts.Audit);
            before?.Invoke(agent);
            agent.AddMcpServers();
        });
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(parts.Log);

        // The same context a host builds itself, on a model that needs no key.
        builder.Services.AddSingleton(provider =>
            BuildContext(provider, model ?? new FakeChatClient(), packOnModels));
        return parts;
    }

    /// <summary>Stops nothing, and ends whatever the host holds.</summary>
    public async ValueTask DisposeAsync() => await ((IAsyncDisposable)Host).DisposeAsync();

    /// <summary>
    /// The context over the host's own catalogue, services and limits, with one more pack when the test gives one,
    /// built on the models a pack's tool is handed.
    /// </summary>
    private static AgentHostContext BuildContext(IServiceProvider provider, IChatClient model,
        Func<ToolModels, IAgentPack>? packOnModels)
    {
        CoreSettings bound = provider.GetRequiredService<CoreSettings>();
        AgentOptions agent = TestPaths.Agent();
        agent.ConsoleLog = bound.Agent.ConsoleLog;
        var settings = new CoreSettings(agent, new LlmSettings(), bound.Limits);
        var catalog = provider.GetRequiredService<AgentCatalog>();
        return AgentHost.Build(
            models => packOnModels is null
                ? catalog
                : new AgentCatalog(catalog.Identities, [.. catalog.Packs, packOnModels(models)]),
            provider.GetRequiredService<HostServices>(), settings, new MadeUpModels(model));
    }

    /// <summary>A server's settings as a person writes them, key by key.</summary>
    private static IEnumerable<KeyValuePair<string, string?>> KeysOf(string server, McpServerOptions settings) =>
    [
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Address)), settings.Address),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Hash)), settings.Hash),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Trusted)), $"{settings.Trusted}"),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.ReadsLinks)), $"{settings.ReadsLinks}"),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Skill)), settings.Skill),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.CarriesToken)), $"{settings.CarriesToken}"),
        .. ListKeysOf(server, nameof(McpServerOptions.Tools), settings.Tools),
        .. ListKeysOf(server, nameof(McpServerOptions.Pins), settings.Pins),
    ];

    /// <summary>A list setting as a person writes it: its key, a colon, the place and the value.</summary>
    private static IEnumerable<KeyValuePair<string, string?>> ListKeysOf(string server, string setting,
        IEnumerable<string> values) =>
        values.Select((value, place) =>
            new KeyValuePair<string, string?>($"{McpServersOptions.KeyOf(server, setting)}:{place}", value));

    /// <summary>
    /// What a composed host hands its test: the clock it runs on, the log it writes and its audit record.
    /// </summary>
    public sealed record HostsParts(WaitingClock Clock, KeptLog Log, InMemoryAuditSink Audit);

    /// <summary>Hands out a made-up model.</summary>
    private sealed class MadeUpModels(IChatClient model) : ILlmClientFactory
    {
        /// <summary>The model the test gave, which says nothing unless it was told to.</summary>
        public IChatClient Create(LlmOptions options) => model;
    }
}
