using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using System.Text.Json;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Roles;

namespace LouisAgent.Core.Hosting;

/// <summary>
/// One engine per toolset profile: a session names its toolsets, and gets an engine with only those tools and only
/// their guides in its system prompt. Engines are cached by their normalised list, its role, its level, the LLM profile
/// it names and, for a lookup agent, its one tool, so every session with the same five shares one engine, one tool list
/// and one cacheable prefix. The model client and thinking are the instance's unless the session names a profile; the
/// usage ledger, the display currency and the host's approval policy are shared by all of them. Each engine is named
/// for its role, or the default mode, so a trace tells the agents apart.
/// </summary>
/// <remarks>
/// In <c>Hosting/</c>, not <c>Agent/</c>: it loads the skills through <see cref="AgentHost"/>, a layer above the
/// engine.
/// </remarks>
public sealed class AgentEngineFactory
{
    /// <summary>
    /// How many profiles one instance keeps cached; past it the least recently used is dropped (a session keeps its own
    /// engine, so dropping one never breaks a chat; the next session with that list builds it again).
    /// </summary>
    public const int DefaultCapacity = 16;

    /// <summary>The factory's own lines: a profile built, with its size.</summary>
    private static readonly ILogger Log = AgentLogging.For<AgentEngineFactory>();

    /// <summary>What the factory is made of, as the host assembled it.</summary>
    private readonly AgentEngineFactoryParts _parts;

    /// <summary>
    /// What every engine of this instance starts from: the host's defaults, with the instance's one store of
    /// recordings and its one clock.
    /// </summary>
    private readonly AgentEngineParts _defaults;

    /// <summary>The LLM profiles a session may name, by name.</summary>
    private readonly Dictionary<string, SessionLlm> _sessionLlms;

    /// <summary>The engines built so far, least recently used dropped first.</summary>
    private readonly EngineCache _engines;

    /// <summary>About how many characters make a token, for the estimate of a profile's fixed prefix.</summary>
    private const int CharsPerToken = 4;

    /// <summary>
    /// The factory over what the host assembled: one store, one browser and one clock for every engine it builds.
    /// </summary>
    internal AgentEngineFactory(AgentEngineFactoryParts parts)
    {
        _parts = parts;
        Catalog = parts.Catalog;
        parts.Options.DefaultVoice ??= Catalog.DefaultVoice;
        _engines = new EngineCache(parts.Capacity);
        _sessionLlms = parts.SessionLlms.ToDictionary(l => l.Name, StringComparer.Ordinal);
        // One store where recordings are kept for every engine of this process, the one the host opened for the models
        // a pack's tool is given too, and one clock, so a trial's frozen time is shared by every engine and
        // sub-session. The web (one browser, one robots policy, the search provider) is the host's to build from them;
        // without a host's web library it isn't set up.
        var replay = parts.Recordings ?? ReplayStore.From(parts.Options);
        var clock = replay is null ? null : new ReplayClock(replay);
        _defaults = parts.EngineDefaults with
        {
            Replay = replay,
            Clock = clock
        };
        Context = new ToolsetContext(parts.Options, parts.Services.WebOrNone(parts.Options, replay), parts.Rates,
            _defaults.UsageSink, replay)
        { Identities = Catalog.Identities };
    }

    /// <summary>What the catalogue builds this instance's tools from (settings, the search provider).</summary>
    public ToolsetContext Context { get; }

    /// <summary>
    /// The toolsets this instance can load: core's and its packs'; <see cref="AgentCatalog.CoreOnly"/> when a
    /// host passes none.
    /// </summary>
    public AgentCatalog Catalog { get; }

    /// <summary>Every toolset this instance can load: those whose settings are all set.</summary>
    public IReadOnlyList<string> Available =>
        [.. Catalog.Toolsets.Where(t => t.IsAvailable(Context)).Select(t => t.Name)];

    /// <summary>
    /// The LLM profiles a session can name besides the instance's own model (<c>LLM_SESSION_PROFILES</c>).
    /// </summary>
    public IReadOnlyList<string> SessionLlms => [.. _sessionLlms.Keys];

    /// <summary>The named roles a session at <paramref name="level"/> can choose, all built in.</summary>
    public IReadOnlyList<string> AvailableRoles(RoleLevel level) => RoleFiles.Enabled(_parts.Options, level);

    /// <summary>The mode of a level-0 session that names none: <c>GET /v1/roles</c>' <c>default</c>.</summary>
    public string? DefaultVoice => _parts.Options.DefaultVoice;

    /// <summary>
    /// The profiles built so far: each its toolsets joined with commas, then |role, |level below level 0,
    /// |llm:{profile} and |tool:{name} when set (<see cref="ProfileKey.Text"/>; the cache that holds them is
    /// <see cref="EngineCache"/>).
    /// </summary>
    public IReadOnlyCollection<string> Profiles => _engines.Keys;

    /// <summary>
    /// The engine for <paramref name="toolsets"/> (any order or case; duplicates ignored), <paramref name="role"/>
    /// (null: the default mode) and <paramref name="level"/> (where the role is; the router only at level 0),
    /// built on first use. Throws <see cref="ToolsetException"/> for an unknown or unavailable toolset and
    /// <see cref="RoleException"/> for an unknown role or one from another level, and
    /// <see cref="SessionLlmException"/> for an LLM profile it doesn't offer (<paramref name="llm"/>; null: the
    /// instance's own model), before anything is built. A full cache drops its least recently used profile (on a
    /// subagent the model chooses the lists, so they are many).
    /// </summary>
    /// <param name="toolsets">The toolsets the session loads, by name; an optional one ends in <c>?</c>.</param>
    /// <param name="role">The session's role or mode; null for the default mode.</param>
    /// <param name="level">
    /// Where the role is: a mode at level 0, a subagent's or a lookup agent's role below it.
    /// </param>
    /// <param name="llm">The LLM profile the session names; null for the instance's own model.</param>
    /// <param name="tool">
    /// A lookup agent's one tool: the engine keeps only it, with no toolset guide and no router, so a small model
    /// reads a prompt it can follow. It must be a tool of <paramref name="toolsets"/>, else
    /// <see cref="ToolsetException"/>. Null: every tool of the toolsets.
    /// </param>
    public AgentEngine GetOrCreate(IEnumerable<string>? toolsets, string? role = null,
        RoleLevel level = RoleLevel.Agent,
        string? llm = null, string? tool = null)
    {
        var resolved = Catalog.Resolve(toolsets, Context);
        var key = ProfileKey.Of(resolved, role, level, llm, tool);
        // Checked here, not in Build: a Lazy that throws keeps the exception, and the key would stay broken.
        RoleFiles.FileOf(_parts.Options, key.Role, key.Level);
        var model = FindLlm(key.Llm);
        if (key.Tool is not null && !Catalog.ToolNamesOf(resolved).Contains(key.Tool))
            throw new ToolsetException(MessageText.Format(HostingErrorMessage.ToolNotInToolsets,
                new ToolNotInToolsetsHoles(key.Tool, NamesOf(resolved))));

        return _engines.GetOrAdd(key, () => Build(resolved, key, model));
    }

    /// <summary>The LLM profile a session names; none for the instance's own model, an unknown one refused.</summary>
    /// <remarks>Guard clauses: no name, a known one, then the refusal.</remarks>
    private SessionLlm? FindLlm(string? llm)
    {
        if (llm is null) return null;
        if (_sessionLlms.TryGetValue(llm, out var model)) return model;
        var unknown = new UnknownSessionLlmHoles(llm,
            _sessionLlms.Count == 0 ? "none" : string.Join(", ", _sessionLlms.Keys));
        throw new SessionLlmException(MessageText.Format(HostingErrorMessage.UnknownSessionLlm, unknown));
    }

    /// <summary>
    /// Builds a profile's engine: its prompt from its guides, role and level, its tools, its model, and its name; a
    /// lookup agent's keeps its one tool. Logs the profile's size, an estimate of the prefix every request sends.
    /// </summary>
    private AgentEngine Build(IReadOnlyList<ToolsetDefinition> resolved, ProfileKey key, SessionLlm? model)
    {
        var (_, role, level, _, tool) = key;
        bool selfExtension = resolved.Any(t => t.IsEngineProvided);
        // A lookup agent's prompt has no toolset guide: its role says what to do with its one tool.
        var guided = tool is null ? resolved : [];
        // A session's own model brings its provider's client, usage mapping, tool support and thinking; the ledger,
        // prices, display currency and approval policy are the instance's.
        // ReadSkill comes only with an identity that has a skill to read on demand, and holds only its skills.
        var tools = ToolsetCatalog.BuildTools(resolved, Context);
        var skills = new SkillReadTools(SkillLoader.SkillsOf(_parts.Options, role, level));
        // Whom a mode may ask: its identity's Calls; below level 0 nobody, since agents is refused there.
        var calls = level == RoleLevel.Agent ? Catalog.IdentityOf(role ?? DefaultVoice)?.Calls : null;
        // The instance's defaults; a session's own model brings its tool support, usage mapping and thinking, and no
        // stale-thinking or tool-search strategy of the instance's provider. The ledger, the display currency and the
        // approval policy stay the instance's.
        var onItsModel = model is null
            ? _defaults
            : _defaults with
            {
                SupportsTools = model.SupportsTools,
                UsageMapper = model.UsageMapper,
                Thinking = model.Thinking,
                StaleThinking = null,
                ToolSearch = null
            };
        var parts = onItsModel with
        {
            Toolsets = skills.HasAny ? [.. tools, skills] : tools,
            SelfExtension = selfExtension,
            ConcurrentToolCalls = ToolsetCatalog.RunsInParallel(resolved),
            Kept = resolved.SelectMany(t => t.Loaded).ToHashSet(),
            SkillsDirectory = SkillFolder.Find(_parts.Options),
            // A trace names the agent: the role it plays, or the mode a session without one runs.
            Name = role ?? DefaultVoice ?? AgentLogging.ServiceName
        };
        var engine = AgentEngine.CreateBuilder(SkillLoader.Load(_parts.Options, guided, role, level, calls),
                model?.Client ?? _parts.Model, _parts.Options)
            .WithParts(parts)
            .Build();
        if (tool is not null) engine.KeepOnlyTool(tool);

        string toolsJson = JsonSerializer.Serialize(engine.Tools.OfType<AIFunction>()
            .Select(t => new PrefixTool(t.Name, t.Description, t.JsonSchema)));
        string roleText = role is null ? "" : $" · role {role}";
        string levelText = level == RoleLevel.Agent ? "" : $" · {level.Wire()}";
        string llmText = model is null ? "" : $" · llm {model.Name}";
        string toolText = tool is null ? "" : $" · tool {tool}";
        string profile = $"{NamesOf(resolved)}{roleText}{levelText}{llmText}{toolText}";
        // An estimate of the fixed prefix every request of this profile sends.
        var built = new ToolsetProfileBuiltHoles(profile, engine.Tools.Count, engine.SkillDocumentation.Length,
            (engine.SkillDocumentation.Length + toolsJson.Length) / CharsPerToken);
        Log.Log(LogLevel.Information, HostingLogMessage.ToolsetProfileBuilt, built);
        return engine;
    }

    /// <summary>The toolsets' names as a message lists them, or <c>(none)</c>.</summary>
    private static string NamesOf(IReadOnlyList<ToolsetDefinition> toolsets) =>
        toolsets.Count == 0 ? "(none)" : string.Join(", ", toolsets.Select(t => t.Name));
}
