using LouisAgent.Composition.Logging.Content;
using LouisAgent.Composition.Logging;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Hosting.EnvFiles;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Hosting.Messages.Holes.Llms;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Roles;
using LouisAgent.Core.Sessions.Replay.Store;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting;

/// <summary>
/// Single bootstrap shared by the CLI, ACP, API and MCP entry points: the flow only. The .env files are
/// <see cref="HostEnvironment"/>, the roles <see cref="RoleFiles"/>, the session models
/// <see cref="SessionLlmLoader"/>, the tables <see cref="PriceTableLoader"/> and <see cref="ExchangeRatesLoader"/>,
/// the ledger <see cref="UsageLedger"/>, the models a pack's tool may be given <see cref="ToolModels"/>, the prompt
/// <c>SkillLoader</c> (through the engine factory), and whatever <see cref="HostServices"/> the host gave: its web, its
/// traces, its tool discovery and its approval policy (none means none).
/// </summary>
/// <remarks>
/// The composition root: it assembles what every engine shares into one <see cref="AgentEngineFactoryParts"/>, and
/// the factory only reads it.
/// </remarks>
public static class AgentHost
{
    /// <summary>The bootstrap's own lines: the display currency and the model it chose.</summary>
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(AgentHost));

    /// <summary>
    /// Builds an engine for hosts that only publish its tools (the MCP server): the calling client brings its own
    /// model, so no LLM provider or API key is needed. It has every toolset this instance can load; the skills the
    /// agent keeps are reached through <c>UseSkill</c>, as in any chat.
    /// </summary>
    public static AgentEngine BuildToolHost(CoreSettings settings) => BuildToolHost(AgentCatalog.CoreOnly, settings);

    /// <summary>
    /// The same, with the identities and packs the host was given: their prompts registered, the roles checked.
    /// </summary>
    public static AgentEngine BuildToolHost(AgentCatalog catalog, CoreSettings settings, HostServices? services = null)
    {
        var agent = settings.Agent;
        HostEnvironment.Load();
        var telemetry = (services ?? HostServices.None).TelemetryOrNone;
        AgentLogging.Configure(agent.LogDirectory, LogContent.ModeOf(agent.LogContent), telemetry.AddSinks);
        // After the .env files load, so OTEL_* there reach the tracer under Rider too.
        telemetry.Start(settings.Limits.Host.TelemetryFlushWait);
        SkillFileSource.Use(catalog.Prompts);
        agent.DefaultVoice ??= catalog.DefaultVoice;
        RoleFiles.Check(agent, agent.DefaultVoice);
        var host = services ?? HostServices.None;
        var defaults = new AgentEngineParts
        {
            Approvals = host.ApprovalsOrDefault,
            Limits = settings.Limits
        }.WithRecordings(ReplayStore.From(agent));
        var parts = new AgentEngineFactoryParts(new ToolsOnlyChatClient(), agent)
        {
            EngineDefaults = defaults,
            Services = host,
            Catalog = catalog,
            Capacity = settings.Limits.Host.Engines
        };
        var engines = new AgentEngineFactory(parts);
        return engines.GetOrCreate(engines.Available);
    }

    /// <summary>
    /// Builds a host with the catalogue and core's settings it was given, and what its program composes besides:
    /// its telemetry, started once the .env files have loaded.
    /// </summary>
    public static AgentHostContext Build(AgentCatalog catalog, HostServices services, CoreSettings settings,
        ILlmClientFactory? clientFactory = null) =>
        Build(_ => catalog, services, settings, clientFactory);

    /// <summary>
    /// The same, for a program whose packs need a model: the catalogue is built by
    /// <paramref name="catalogFor"/>, called once with the models a pack's tool may be given, each already traced,
    /// replayed and written to the ledger, so the program picks one for each pack.
    /// </summary>
    public static AgentHostContext Build(Func<ToolModels, AgentCatalog> catalogFor, HostServices services,
        CoreSettings settings, ILlmClientFactory? clientFactory = null)
    {
        HostEnvironment.Load();

        var agent = settings.Agent;
        var telemetry = services.TelemetryOrNone;
        AgentLogging.Configure(agent.LogDirectory, LogContent.ModeOf(agent.LogContent), telemetry.AddSinks);
        // After the .env files load, so OTEL_* there reach the tracer under Rider too.
        telemetry.Start(settings.Limits.Host.TelemetryFlushWait);
        return Build(settings, clientFactory ?? services.ClientFactory(), catalogFor, services);
    }

    /// <summary>
    /// Bootstraps a host with the catalogue it was given; see the overload that takes the catalogue's function.
    /// </summary>
    public static AgentHostContext Build(CoreSettings settings, ILlmClientFactory clientFactory,
        AgentCatalog? catalog = null, HostServices? services = null) =>
        Build(settings, clientFactory, _ => catalog ?? AgentCatalog.CoreOnly, services);

    /// <summary>
    /// Bootstraps a host: the model client, prices, rates, the usage ledger, the eval's recordings, the models a
    /// pack's tool may be given, the catalogue built from them, and an <see cref="AgentEngineFactory"/> that builds
    /// one engine per toolset profile. <see cref="AgentHostContext.Engine"/> is the host's own engine, with every
    /// toolset this instance can load: what the CLI and the ACP server use, one session per process. The API builds
    /// each session's engine from <see cref="AgentHostContext.Engines"/>.
    /// </summary>
    public static AgentHostContext Build(CoreSettings settings, ILlmClientFactory clientFactory,
        Func<ToolModels, AgentCatalog> catalogFor, HostServices? services = null)
    {
        var (agent, models) = settings;
        var llm = models.HostProfile();
        var chatClient = clientFactory.Create(llm);
        PriceTable prices = PriceTableLoader.Load(agent, limits: settings.Limits.Host);
        ExchangeRates rates = ExchangeRatesLoader.Load(agent, prices.Currency, limits: settings.Limits.Host);
        DisplayCurrency display = DisplayCurrency.Resolve(agent, prices.Currency, rates);
        var currency = new DisplayCurrencyChosenHoles(display);
        Log.Log(LogLevel.Information, HostingLogMessage.DisplayCurrencyChosen, currency);
        // Every profile is a model a chat may name, and the lookup agents' models must be among them.
        var sessionLlms = SessionLlmLoader.Load(models, clientFactory);
        SessionLlmLoader.CheckLookupLlms(agent, models);

        // The ledger and the eval's recordings first, so the models a pack's tool is given write and replay where the
        // engines do; then the catalogue, built from them.
        var ledger = UsageLedger.Open(agent, prices);
        var usageMapper = clientFactory.CreateUsageMapper(llm);
        var recordings = ReplayStore.From(agent);
        var toolModels = ToolModels.Create(chatClient, usageMapper, sessionLlms, ledger, recordings);
        var catalog = catalogFor(toolModels);

        // The identities' and packs' prompts, before any is read; then every Agent:RolesEnabled name and the default
        // mode must resolve, so a missing identity stops the host here, not at its first chat.
        SkillFileSource.Use(catalog.Prompts);
        agent.DefaultVoice ??= catalog.DefaultVoice;
        RoleFiles.Check(agent, agent.DefaultVoice);
        // What every engine of this instance starts from, whole, recording to the store the models a pack's tool is
        // given record to, and what only the factory needs, assembled here once.
        var host = services ?? HostServices.None;
        var defaults = new AgentEngineParts
        {
            SupportsTools = llm.ResolveSupportsTools(),
            UsageSink = ledger,
            UsageMapper = usageMapper,
            Display = display,
            Thinking = llm.ResolveThinking(),
            StaleThinking = clientFactory.CreateStaleThinking(llm),
            ToolSearch = clientFactory.CreateToolSearch(llm),
            Approvals = host.ApprovalsOrDefault,
            Limits = settings.Limits
        }.WithRecordings(recordings);
        var parts = new AgentEngineFactoryParts(chatClient, agent)
        {
            EngineDefaults = defaults,
            Services = host,
            Rates = rates,
            SessionLlms = sessionLlms,
            Catalog = catalog,
            Capacity = settings.Limits.Host.Engines
        };
        var engines = new AgentEngineFactory(parts);
        var engine = engines.GetOrCreate(engines.Available);
        var chosen = new LlmChosenHoles(llm, engine.SupportsTools ? "on" : "off", engine.Thinking?.Wire() ?? "off");
        Log.Log(LogLevel.Information, HostingLogMessage.LlmChosen, chosen);

        // What the host's program finds tools with (Rider's discovery under the ACP server); none looks nowhere.
        host.DiscoveryOrNone.Start(engine);

        return new AgentHostContext(engine, llm, agent, prices, rates, display, engines, ledger);
    }
}
