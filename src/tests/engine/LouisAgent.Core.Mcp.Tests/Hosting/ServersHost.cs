using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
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
/// and a log it reads. Its model is made up and never asked.
/// </summary>
internal sealed class ServersHost : IAsyncDisposable
{
    /// <summary>The limits it runs on, no two of which a wait could be mistaken for.</summary>
    public static readonly McpServerLimits Limits = new() { CallTimeout = TimeSpan.FromSeconds(45) };

    private ServersHost(IHost host, WaitingClock clock, KeptLog log)
    {
        Host = host;
        Clock = clock;
        Log = log;
    }

    /// <summary>The host itself.</summary>
    public IHost Host { get; }

    /// <summary>The clock it runs on.</summary>
    public WaitingClock Clock { get; }

    /// <summary>What the host logged, to the provider its program added.</summary>
    public KeptLog Log { get; }

    /// <summary>What its chats are opened from, built when it is first asked for, as a program's host does.</summary>
    public AgentHostContext Context => Host.Services.GetRequiredService<AgentHostContext>();

    /// <summary>The slots its watch keeps, by the server's name.</summary>
    public IReadOnlyDictionary<string, ServerSlot> Slots =>
        Host.Services.GetServices<IHostedService>().OfType<ServerWatch>().Single().Slots;

    /// <summary>A console host with these servers, and whatever else the program names before them.</summary>
    public static ServersHost Compose(Dictionary<string, McpServerOptions> servers,
        Action<LouisAgentBuilder>? before = null)
    {
        var bare = new HostApplicationBuilderSettings { DisableDefaults = true };
        HostApplicationBuilder builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(bare);
        (WaitingClock clock, KeptLog log) = AddServers(builder, servers, before);
        return new ServersHost(builder.Build(), clock, log);
    }

    /// <summary>
    /// Composes these servers into a host of any kind, as its program would, and gives the clock it will run on and
    /// the log it will write.
    /// </summary>
    public static (WaitingClock Clock, KeptLog Log) AddServers(IHostApplicationBuilder builder,
        Dictionary<string, McpServerOptions> servers, Action<LouisAgentBuilder>? before = null)
    {
        var clock = new WaitingClock();
        var log = new KeptLog();
        builder.Configuration.AddInMemoryCollection(servers.SelectMany(server => KeysOf(server.Key, server.Value)));
        builder.Configuration[$"{McpServerLimits.Section}:{nameof(McpServerLimits.CallTimeout)}"] =
            $"{Limits.CallTimeout}";
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.AddLouisAgent(agent =>
        {
            agent.Audit(new InMemoryAuditSink());
            before?.Invoke(agent);
            agent.AddMcpServers();
        });
        builder.Logging.AddProvider(log);

        // The same context a host builds itself, on a model that needs no key.
        builder.Services.AddSingleton(BuildContext);
        return (clock, log);
    }

    /// <summary>Stops nothing, and ends whatever the host holds.</summary>
    public async ValueTask DisposeAsync() => await ((IAsyncDisposable)Host).DisposeAsync();

    /// <summary>The context over the host's own catalogue, services and limits.</summary>
    private static AgentHostContext BuildContext(IServiceProvider provider)
    {
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(),
            provider.GetRequiredService<CoreSettings>().Limits);
        return AgentHost.Build(provider.GetRequiredService<AgentCatalog>(),
            provider.GetRequiredService<HostServices>(), settings, new MadeUpModels());
    }

    /// <summary>A server's settings as a person writes them, key by key.</summary>
    private static IEnumerable<KeyValuePair<string, string?>> KeysOf(string server, McpServerOptions settings) =>
    [
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Address)), settings.Address),
        new(McpServersOptions.KeyOf(server, nameof(McpServerOptions.Hash)), settings.Hash),
        .. settings.Tools.Select((tool, place) => new KeyValuePair<string, string?>(
            $"{McpServersOptions.KeyOf(server, nameof(McpServerOptions.Tools))}:{place}", tool)),
    ];

    /// <summary>Hands out a made-up model.</summary>
    private sealed class MadeUpModels : ILlmClientFactory
    {
        /// <summary>The model, which says nothing.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
