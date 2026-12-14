using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Hosting.Discovery;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Hosting;

/// <summary>
/// What a host's program hands <see cref="AgentHost"/> besides its catalogue: how to build the web access from the
/// settings, the replay store and the host's web limits, the telemetry to start once the settings have loaded, the
/// tool discovery to start once the engine is built, the model providers the engine may talk to, and where its tool
/// calls are recorded. What is left out is the Null Object: core alone runs with no web, no tracer, no discovery and
/// no model.
/// </summary>
/// <param name="Web">
/// Builds the web access, <c>WebAccess.Create</c> from <c>LouisAgent.Core.Web</c>; none for no web.
/// </param>
/// <param name="Telemetry">
/// The host's telemetry, <c>OtlpTelemetry.Instance</c> from <c>LouisAgent.Core.Telemetry</c>; none for no tracer.
/// </param>
/// <param name="Discovery">
/// What finds tools outside the engine, Rider's from the ACP server; none for no discovery.
/// </param>
/// <param name="Providers">
/// The model providers, each from its library (<c>AnthropicProvider.Instance</c>…); none for no model.
/// </param>
/// <param name="Approvals">
/// The host's rule for which tools run, are asked about or are refused; none for <see cref="AskBeforeDestructive"/>.
/// </param>
/// <param name="Audit">
/// Where every tool call's record goes, the program's own; none for the store <c>Agent:AuditStore</c> names.
/// </param>
/// <param name="AuditStores">
/// The audit stores a library composed, each the opener of one kind of <c>Agent:AuditStore</c>; none for the file
/// under <c>Agent:LogDirectory</c> alone.
/// </param>
public sealed record HostServices(
    Func<AgentOptions, ReplayStore?, WebLimits, IWebAccess>? Web = null,
    IHostTelemetry? Telemetry = null,
    IToolDiscovery? Discovery = null,
    IReadOnlyList<ILlmProvider>? Providers = null,
    IApprovalPolicy? Approvals = null,
    IAuditSink? Audit = null,
    IReadOnlyList<AuditStoreOpener>? AuditStores = null)
{
    /// <summary>The approval policy to use: the host's, else asking before anything destructive.</summary>
    public IApprovalPolicy ApprovalsOrDefault => Approvals ?? AskBeforeDestructive.Instance;

    /// <summary>Core alone: no web, no tracer, no discovery, no model.</summary>
    public static readonly HostServices None = new();

    /// <summary>The telemetry to use: the one given, else the one that does nothing.</summary>
    public IHostTelemetry TelemetryOrNone => Telemetry ?? NoTelemetry.Instance;

    /// <summary>The discovery to start: the one given, else the one that looks nowhere.</summary>
    public IToolDiscovery DiscoveryOrNone => Discovery ?? NoToolDiscovery.Instance;

    /// <summary>The factory over the providers given; with none, every provider name is unknown.</summary>
    public ILlmClientFactory ClientFactory() => new LlmClientFactory(Providers ?? []);

    /// <summary>
    /// The web access for these settings, this store and these limits: the host's, else the one that says it isn't
    /// set up.
    /// </summary>
    public IWebAccess WebOrNone(AgentOptions options, ReplayStore? replay, WebLimits limits) =>
        Web?.Invoke(options, replay, limits) ?? new NoWebAccess(limits);
}
