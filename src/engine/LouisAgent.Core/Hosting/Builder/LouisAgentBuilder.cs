using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;
using LouisAgent.Core.Hosting.Builder.PackSettings;
using LouisAgent.Core.Hosting.Discovery;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// Where a host's program names what it is made of: the catalogue it runs and the host's parts, in one call to
/// <see cref="LouisAgentStartup.AddLouisAgent"/>. It is a recipe, gone once the host is built.
/// </summary>
/// <remarks>
/// Builder (Gang of Four) with a Fluent Interface (Fowler), as the web side's <c>SiteAreasBuilder</c> is: a host's
/// areas in one lambda, rather than Microsoft's chained <c>Add…</c> calls or a preset per kind of host. A library
/// adds its own part from outside as an extension method, since core can't name it. What goes into the catalogue is
/// named with <c>Add</c>, a part of the host is bare. The catalogue comes from one source, whole or part by part,
/// never both, so nothing is quietly merged. A library extends it through <see cref="Services"/>, the host's own
/// collection, as ASP.NET's <c>AuthenticationBuilder</c> carries its own, rather than a part interface in core or a
/// registration callback: core owns the container and the lifecycle, each library its own registration, and core
/// never learns which libraries exist.
/// </remarks>
/// <param name="services">The host's services, which every part registers on.</param>
/// <param name="configuration">
/// The host's configuration, which a pack's or an identity's settings are read from, as it stands when the builder is
/// made: a source added after <c>AddLouisAgent</c> runs is not seen.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/builder">Builder (Refactoring.Guru)</seealso>
public sealed class LouisAgentBuilder(IServiceCollection services, IConfiguration configuration)
{
    private readonly CatalogEntries<IAgentIdentity> _identities = new(CatalogPart.Identity);
    private readonly CatalogEntries<IAgentPack> _packs = new(CatalogPart.Pack);
    private readonly PackOptionsBinding _settings = new(configuration, services);
    private readonly List<ILlmProvider> _providers = [];
    private AgentCatalog? _whole;
    private Func<AgentOptions, ReplayStore?, WebLimits, IWebAccess>? _web;
    private IHostTelemetry? _telemetry;
    private IToolDiscovery? _discovery;
    private IApprovalPolicy? _approvals;
    private IAuditSink? _audit;
    private readonly List<AuditStoreOpener> _auditStores = [];

    /// <summary>
    /// A builder with a collection of its own and an empty configuration, for asking it for its catalogue or its
    /// services with no host around it, as a part's own test does.
    /// </summary>
    public LouisAgentBuilder() : this(new ServiceCollection(), new ConfigurationBuilder().Build())
    {
    }

    /// <summary>The host's services, where a library outside core registers its part.</summary>
    public IServiceCollection Services { get; } = services;

    /// <summary>The host's configuration, for a part whose settings a program reads as it names the part.</summary>
    public IConfiguration Configuration { get; } = configuration;

    /// <summary>Adds a whole catalogue built elsewhere, in place of adding its parts one by one.</summary>
    public LouisAgentBuilder AddCatalog(AgentCatalog catalog)
    {
        _whole = catalog;
        return this;
    }

    /// <summary>Adds a pack the host built, with the settings the host owns.</summary>
    public LouisAgentBuilder AddPack(IAgentPack pack)
    {
        _packs.Add(pack);
        return this;
    }

    /// <summary>
    /// Asks for a pack by its type: the host's instance of it if there is one, else one built from it.
    /// </summary>
    public LouisAgentBuilder AddPack<TPack>() where TPack : class, IAgentPack
    {
        _packs.Add(typeof(TPack));
        return this;
    }

    /// <summary>Adds an identity the host built.</summary>
    public LouisAgentBuilder AddIdentity(IAgentIdentity identity)
    {
        _identities.Add(identity);
        return this;
    }

    /// <summary>Asks for an identity by its type, as a pack is asked for.</summary>
    public LouisAgentBuilder AddIdentity<TIdentity>() where TIdentity : class, IAgentIdentity
    {
        _identities.Add(typeof(TIdentity));
        return this;
    }

    /// <summary>Names a model provider the host may talk to; one named twice is held once.</summary>
    public LouisAgentBuilder Provider(ILlmProvider provider)
    {
        if (!_providers.Contains(provider))
            _providers.Add(provider);
        return this;
    }

    /// <summary>Names how the host builds its web access from its settings, replay store and web limits.</summary>
    public LouisAgentBuilder Web(Func<AgentOptions, ReplayStore?, WebLimits, IWebAccess> web)
    {
        _web = web;
        return this;
    }

    /// <summary>Names the host's telemetry, started once its settings have loaded.</summary>
    public LouisAgentBuilder Telemetry(IHostTelemetry telemetry)
    {
        _telemetry = telemetry;
        return this;
    }

    /// <summary>Names what finds tools outside the engine, as the ACP server asks Rider.</summary>
    public LouisAgentBuilder Discovery(IToolDiscovery discovery)
    {
        _discovery = discovery;
        return this;
    }

    /// <summary>
    /// Names the host's approval policy: which tools run, which are asked about first and which are refused. A host
    /// that names none asks before anything destructive.
    /// </summary>
    public LouisAgentBuilder Approvals(IApprovalPolicy policy)
    {
        _approvals = policy;
        return this;
    }

    /// <summary>
    /// Names where every tool call's record goes, the program's own. A host that names none writes to the store
    /// <c>Agent:AuditStore</c> names, the file under <c>Agent:LogDirectory</c> by default.
    /// </summary>
    public LouisAgentBuilder Audit(IAuditSink sink)
    {
        _audit = sink;
        return this;
    }

    /// <summary>
    /// Adds how one kind of audit store is opened, as a library's part does for its database; the store is used only
    /// when <c>Agent:AuditStore</c> names its kind.
    /// </summary>
    public LouisAgentBuilder AuditStore(AuditStoreOpener opener)
    {
        _auditStores.Add(opener);
        return this;
    }

    /// <summary>
    /// Names a console host's lifetime, which leaves Ctrl+C to the chat and still stops gracefully on SIGTERM. Only a
    /// console host names it: a web host keeps .NET's own.
    /// </summary>
    public LouisAgentBuilder Console()
    {
        Services.AddSingleton<IHostLifetime, ConsoleOwnedLifetime>();
        return this;
    }

    /// <summary>The services the host is built with: what was named, and none of each where nothing was.</summary>
    public HostServices BuildServices() =>
        new(_web, _telemetry, _discovery, [.. _providers], _approvals, _audit, [.. _auditStores]);

    /// <summary>
    /// The catalogue the host runs: the whole one given, else one of the parts added, checked as every catalogue is;
    /// with nothing added, core alone.
    /// </summary>
    public AgentCatalog BuildCatalog()
    {
        // Named by the calls the host actually made beside the whole catalogue, so the refusal says what to take out.
        string[] madeBeside =
        [
            .. new[] { (_packs.HasAny, _packs.AddCall), (_identities.HasAny, _identities.AddCall) }
                .Where(call => call.HasAny).Select(call => call.AddCall)
        ];
        if (_whole is not null && madeBeside.Length > 0)
        {
            var sources = new CatalogFromTwoSourcesHoles(string.Join(", ", madeBeside));
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.CatalogFromTwoSources, sources));
        }

        return _whole ?? new AgentCatalog(_identities.Build(_settings), _packs.Build(_settings));
    }
}
