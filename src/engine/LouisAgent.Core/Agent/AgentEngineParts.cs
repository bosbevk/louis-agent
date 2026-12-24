using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Llm.ToolSearch;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent;

/// <summary>
/// Everything an engine is made of besides its skills, its model and its settings, each with the default an engine
/// takes when it isn't named. The builder fills one, a call for each part, and the engine's constructor reads it.
/// </summary>
/// <remarks>
/// Introduce Parameter Object (Fowler): this many optional parts as parameters would be a call nobody could read, and
/// the builder would list them again; one record carries them, so a new part is named here, set by one builder call and
/// read in one place. It is a record so each builder call is one <c>with</c>. Some parts are references to things that
/// hold a resource, such as the usage sink that writes a file and the replay store: the record carries them to the
/// engine for its one construction, owns none of them, never disposes of them or manages how long they live, and is
/// never compared, so it holds no resource in ADR 0040's sense.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/introduceParameterObject.html">Fowler: Introduce Parameter Object</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <param name="Limits">The limits the host set, which the engine and its tools keep to.</param>
internal sealed record AgentEngineParts(EngineLimits Limits)
{
    /// <summary>Whether the model takes tools; without, it gets none and is told so.</summary>
    public bool SupportsTools { get; init; } = true;

    /// <summary>
    /// The client an asked agent's work is read through, before a turn; the shared one when none is given.
    /// </summary>
    public HttpClient? PeerHttp { get; init; }

    /// <summary>
    /// Objects whose public methods become the agent's tools (plus the clock): a session's catalogue toolsets, or
    /// another agent's own tools, such as the orchestrator's. None registers no tool object, only the clock and the
    /// self-extension tools.
    /// </summary>
    public IEnumerable<object>? Toolsets { get; init; }

    /// <summary>Where one usage record per model request goes; none records nothing.</summary>
    public IUsageSink? UsageSink { get; init; }

    /// <summary>The provider's usage mapping; none uses the standard one.</summary>
    public IUsageMapper? UsageMapper { get; init; }

    /// <summary>
    /// On a toolsets engine, also register the self-extension tools (UseSkill, CreateSkill, ReloadSkills), the
    /// <c>skills</c> toolset; an engine with no toolsets always registers them.
    /// </summary>
    public bool SelfExtension { get; init; }

    /// <summary>Run a round's tool calls at once; only for toolsets that allow it.</summary>
    public bool ConcurrentToolCalls { get; init; }

    /// <summary>
    /// The clock the agent's GetToday reads and a paced turn waits on; none is the system's. The audit record never
    /// reads it.
    /// </summary>
    public TimeProvider? Clock { get; init; }

    /// <summary>An eval run's saved answers: a recording run writes them, a replay answers from them.</summary>
    public ReplayStore? Replay { get; init; }

    /// <summary>
    /// The provider's way with a resumed chat's thinking once its tools moved; none strips it, which every provider
    /// takes.
    /// </summary>
    public IStaleThinking? StaleThinking { get; init; }

    /// <summary>The provider's way of letting tools wait to be found; none sends every tool.</summary>
    public IToolSearch? ToolSearch { get; init; }

    /// <summary>
    /// How the model is asked for a tool its answer owes; none makes it call the tool, which some models refuse.
    /// </summary>
    public IOwedToolChoice? OwedToolChoice { get; init; }

    /// <summary>The tools the toolsets keep loaded when the rest wait (<c>metadata.loaded</c>).</summary>
    public IReadOnlySet<string>? Kept { get; init; }

    /// <summary>
    /// What the engine's toolsets say about themselves at the time, such as a server that stopped answering; none when
    /// nobody asks them.
    /// </summary>
    public Func<IReadOnlyList<ToolsetReason>>? ToolsetNotes { get; init; }

    /// <summary>
    /// The host's rule for which tools run, are asked about first or are refused; none runs every tool, as an engine
    /// built outside a host does.
    /// </summary>
    public IApprovalPolicy? Approvals { get; init; }

    /// <summary>
    /// Where each tool call's record goes. With none named the engine keeps no record, so it runs no tool.
    /// </summary>
    public IAuditSink Audit { get; init; } = NoAuditSink.Instance;

    /// <summary>Which agent this is, as a trace names it; the host's service name when none is given.</summary>
    public string Name { get; init; } = AgentLogging.ServiceName;

    /// <summary>Reasoning effort for each turn; none disables thinking.</summary>
    public ReasoningEffort? Thinking { get; init; }

    /// <summary>The currency usage lines and /usage show costs in; none shows them as charged.</summary>
    public DisplayCurrency? Display { get; init; }

    /// <summary>
    /// The skills folder <c>UseSkill</c> reads and <c>CreateSkill</c> writes drafts into; none leaves the agent no
    /// skills of its own.
    /// </summary>
    public string? SkillsDirectory { get; init; }

    /// <summary>
    /// The skills library every engine of a host shares, reached when first needed, so an approval through one engine
    /// is the others' too; none gives the engine its own of <see cref="SkillsDirectory"/>.
    /// </summary>
    public Lazy<ISkillLibrary>? SharedSkills { get; init; }

    /// <summary>
    /// These parts recording to this store, with the one clock over it, so a trial's frozen time is shared by every
    /// engine and sub-session that starts from them; no store records nothing and keeps the system's clock.
    /// </summary>
    public AgentEngineParts WithRecordings(ReplayStore? store) => this with
    {
        Replay = store,
        Clock = store is null ? null : new ReplayClock(store)
    };
}
