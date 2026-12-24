using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Llm.ToolSearch;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent;

/// <summary>
/// The one way to make an <see cref="AgentEngine"/>. The three things every agent needs (its skills, its model and its
/// settings) are given to <see cref="AgentEngine.CreateBuilder"/>; each other part is a fluent call, and a part not
/// called keeps its default, so a call site reads as the list of what differs from the defaults.
/// </summary>
/// <remarks>
/// The Gang of Four's Builder: an engine has many optional parts, and named one call each, a call site reads as the
/// list of what differs from the defaults. Each call writes its part into one <see cref="AgentEngineParts"/>, which
/// <see cref="Build"/> hands the engine's constructor, the only one there is. A call that sets a part twice keeps the
/// last one, and the builder keeps nothing of what it built: a second Build makes another engine.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/builder">Refactoring.Guru: Builder</seealso>
public sealed class AgentEngineBuilder
{
    /// <summary>Where the system prompt's skills are read from.</summary>
    private readonly ISkillProvider _skillProvider;

    /// <summary>The model.</summary>
    private readonly IChatClient _chatClient;

    /// <summary>The agent's settings.</summary>
    private readonly AgentOptions _options;

    /// <summary>The parts named so far, the host's limits among them, each other at its default.</summary>
    private AgentEngineParts _parts;

    /// <summary>Starts a builder; <see cref="AgentEngine.CreateBuilder"/> is the way to get one.</summary>
    internal AgentEngineBuilder(ISkillProvider skillProvider, IChatClient chatClient, AgentOptions options,
        EngineLimits limits)
    {
        _skillProvider = skillProvider ?? throw new ArgumentNullException(nameof(skillProvider));
        _chatClient = chatClient ?? throw new ArgumentNullException(nameof(chatClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _parts = new AgentEngineParts(limits ?? throw new ArgumentNullException(nameof(limits)));
    }

    /// <summary>Whether the model takes tools; without, it gets none and is told so. Default: true.</summary>
    public AgentEngineBuilder WithSupportsTools(bool supportsTools)
    {
        _parts = _parts with { SupportsTools = supportsTools };
        return this;
    }

    /// <summary>
    /// Objects whose public methods become the agent's tools (plus the clock). Null registers no tool object.
    /// </summary>
    public AgentEngineBuilder WithToolsets(IEnumerable<object>? toolsets)
    {
        _parts = _parts with { Toolsets = toolsets };
        return this;
    }

    /// <summary>
    /// Where one usage record per model request goes, and how the provider reports usage. A null sink records nothing;
    /// a null mapper uses the standard one.
    /// </summary>
    public AgentEngineBuilder WithUsage(IUsageSink? usageSink, IUsageMapper? usageMapper = null)
    {
        _parts = _parts with
        {
            UsageSink = usageSink,
            UsageMapper = usageMapper
        };
        return this;
    }

    /// <summary>
    /// Whether the self-extension tools (UseSkill, CreateSkill, ReloadSkills) are registered, on a toolsets engine.
    /// Default: false.
    /// </summary>
    public AgentEngineBuilder WithSelfExtension(bool selfExtension)
    {
        _parts = _parts with { SelfExtension = selfExtension };
        return this;
    }

    /// <summary>Whether a round's tool calls run at once; only for toolsets that allow it. Default: false.</summary>
    public AgentEngineBuilder WithConcurrentToolCalls(bool concurrentToolCalls)
    {
        _parts = _parts with { ConcurrentToolCalls = concurrentToolCalls };
        return this;
    }

    /// <summary>The clock the engine reads time from; null uses the system clock.</summary>
    public AgentEngineBuilder WithClock(TimeProvider? clock)
    {
        _parts = _parts with { Clock = clock };
        return this;
    }

    /// <summary>Where recordings are kept and replayed from; null when nothing is recorded.</summary>
    public AgentEngineBuilder WithReplay(ReplayStore? replay)
    {
        _parts = _parts with { Replay = replay };
        return this;
    }

    /// <summary>
    /// The provider's way with a resumed chat's thinking once its tools moved; null strips it, which every provider
    /// takes.
    /// </summary>
    public AgentEngineBuilder WithStaleThinking(IStaleThinking? staleThinking)
    {
        _parts = _parts with { StaleThinking = staleThinking };
        return this;
    }

    /// <summary>
    /// How the model is asked for a tool its answer owes; null makes it call the tool, which some models refuse.
    /// </summary>
    public AgentEngineBuilder WithOwedToolChoice(IOwedToolChoice? owedToolChoice)
    {
        _parts = _parts with { OwedToolChoice = owedToolChoice };
        return this;
    }

    /// <summary>
    /// The provider's way of letting tools wait to be found, and the tools the toolsets keep loaded; none sends every
    /// tool.
    /// </summary>
    public AgentEngineBuilder WithToolSearch(IToolSearch? toolSearch, IReadOnlySet<string> kept)
    {
        _parts = _parts with
        {
            ToolSearch = toolSearch,
            Kept = kept
        };
        return this;
    }

    /// <summary>
    /// What the toolsets say about themselves, asked each time a person types /tools; null adds no note to the list.
    /// </summary>
    public AgentEngineBuilder WithToolsetNotes(Func<IReadOnlyList<ToolsetReason>>? toolsetNotes)
    {
        _parts = _parts with { ToolsetNotes = toolsetNotes };
        return this;
    }

    /// <summary>The name a trace gives this agent; null uses the host's service name.</summary>
    public AgentEngineBuilder WithName(string? name)
    {
        _parts = _parts with { Name = name ?? AgentLogging.ServiceName };
        return this;
    }

    /// <summary>Reasoning effort for each turn; null disables thinking.</summary>
    public AgentEngineBuilder WithThinking(ReasoningEffort? thinking)
    {
        _parts = _parts with { Thinking = thinking };
        return this;
    }

    /// <summary>The currency usage lines and /usage show costs in; null shows them as charged.</summary>
    public AgentEngineBuilder WithDisplay(DisplayCurrency? display)
    {
        _parts = _parts with { Display = display };
        return this;
    }

    /// <summary>
    /// The skills folder <c>UseSkill</c> reads and <c>CreateSkill</c> writes drafts into; null leaves the agent no
    /// skills of its own.
    /// </summary>
    public AgentEngineBuilder WithSkillsDirectory(string? skillsDirectory)
    {
        _parts = _parts with { SkillsDirectory = skillsDirectory };
        return this;
    }

    /// <summary>
    /// The host's rule for which tools run, are asked about first or are refused; null runs every tool, as an engine
    /// built outside a host does.
    /// </summary>
    public AgentEngineBuilder WithApprovals(IApprovalPolicy? approvals)
    {
        _parts = _parts with { Approvals = approvals };
        return this;
    }

    /// <summary>Where each tool call's record goes, every call audited through it.</summary>
    public AgentEngineBuilder WithAudit(IAuditSink audit)
    {
        _parts = _parts with { Audit = audit };
        return this;
    }

    /// <summary>
    /// Every part at once, from a whole configuration: the engine factory starts each profile's engine from the
    /// instance's defaults this way, and a call after it still changes one part.
    /// </summary>
    internal AgentEngineBuilder WithParts(AgentEngineParts parts)
    {
        _parts = parts;
        return this;
    }

    /// <summary>Builds the engine from the parts named so far.</summary>
    public AgentEngine Build() => new(_skillProvider, _chatClient, _options, _parts);
}
