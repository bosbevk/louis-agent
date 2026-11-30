using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent;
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
/// The coordinator: the host, the composition root, assembles one <see cref="AgentEngineFactoryParts"/>; the factory
/// checks a request, keeps one engine per profile and answers what the host can offer;
/// <see cref="ProfileEngineBuilder"/> makes an engine it doesn't have yet. In <c>Hosting/</c>, not <c>Agent/</c>: it loads the skills through
/// <see cref="AgentHost"/>, a layer above the engine.
/// </remarks>
public sealed class AgentEngineFactory
{
    /// <summary>
    /// How many profiles one instance keeps cached; past it the least recently used is dropped (a session keeps its own
    /// engine, so dropping one never breaks a chat; the next session with that list builds it again).
    /// </summary>
    public const int DefaultCapacity = 16;

    /// <summary>What the factory is made of, as the host assembled it.</summary>
    private readonly AgentEngineFactoryParts _parts;

    /// <summary>The LLM profiles a session may name, by name.</summary>
    private readonly Dictionary<string, SessionLlm> _sessionLlms;

    /// <summary>The engines built so far, least recently used dropped first.</summary>
    private readonly EngineCache _engines;

    /// <summary>What makes the engine for a profile this factory doesn't have yet.</summary>
    private readonly ProfileEngineBuilder _profiles;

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
        var defaults = parts.EngineDefaults with
        {
            Replay = replay,
            Clock = clock
        };
        Context = new ToolsetContext(parts.Options, parts.Services.WebOrNone(parts.Options, replay), parts.Rates,
            defaults.UsageSink, replay)
        { Identities = Catalog.Identities };
        _profiles = new ProfileEngineBuilder(parts, defaults, Context);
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
                new ToolNotInToolsetsHoles(key.Tool, ProfileEngineBuilder.NamesOf(resolved))));

        return _engines.GetOrAdd(key, () => _profiles.Build(resolved, key, model));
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
}
