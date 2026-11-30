using System.Text.Json;
using LouisAgent.Choices;
using LouisAgent.Composition.Logging;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Roles;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Engines;

/// <summary>
/// Makes the engine for one profile: its prompt from its guides, role and level, its tools, its model, and its name,
/// starting from the instance's defaults, and logs the profile's size. A lookup agent's engine keeps its one tool.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): the engine factory checks a request, keeps one engine per profile and hands this the build,
/// so the factory knows nothing of how an engine is put together. It makes each engine through
/// <see cref="AgentEngine.CreateBuilder"/>, handing the engine's builder one whole <see cref="AgentEngineParts"/>.
/// It neither checks nor caches: a request reaches it only once the factory has done both.
/// </remarks>
/// <seealso href="https://refactoring.com/catalog/extractClass.html">Fowler: Extract Class</seealso>
/// <param name="parts">What the factory is made of: the model, the settings and the catalogue.</param>
/// <param name="defaults">What every engine starts from, with the instance's store and clock.</param>
/// <param name="context">What the catalogue builds the instance's tools from.</param>
internal sealed class ProfileEngineBuilder(
    AgentEngineFactoryParts parts,
    AgentEngineParts defaults,
    ToolsetContext context)
{
    /// <summary>The builder's own lines: a profile built, with its size.</summary>
    private static readonly ILogger Log = AgentLogging.For<ProfileEngineBuilder>();

    /// <summary>About how many characters make a token, for the estimate of a profile's fixed prefix.</summary>
    private const int CharsPerToken = 4;

    /// <summary>
    /// Where an engine on this model starts: the defaults whole on the instance's own; on a session's own model, its
    /// tool support, usage mapping and thinking, and no stale-thinking or tool-search strategy of the instance's
    /// provider, the ledger, the display currency and the approval policy staying the instance's.
    /// </summary>
    public AgentEngineParts PartsFor(SessionLlm? model) => model is null
        ? defaults
        : defaults with
        {
            SupportsTools = model.SupportsTools,
            UsageMapper = model.UsageMapper,
            Thinking = model.Thinking,
            StaleThinking = null,
            ToolSearch = null
        };

    /// <summary>Builds the engine for this profile, on the session's own model or the instance's.</summary>
    public AgentEngine Build(IReadOnlyList<ToolsetDefinition> resolved, ProfileKey key, SessionLlm? model)
    {
        var (_, role, level, _, tool) = key;
        var options = parts.Options;
        string? defaultVoice = options.DefaultVoice;
        // A lookup agent's prompt has no toolset guide: its role says what to do with its one tool.
        var guided = tool is null ? resolved : [];
        // ReadSkill comes only with an identity that has a skill to read on demand, and holds only its skills.
        var tools = ToolsetCatalog.BuildTools(resolved, context);
        var skills = new SkillReadTools(SkillLoader.SkillsOf(options, role, level));
        // Whom a mode may ask: its identity's Calls; below level 0 nobody, since agents is refused there.
        var calls = level == RoleLevel.Agent ? parts.Catalog.IdentityOf(role ?? defaultVoice)?.Calls : null;
        var profileParts = PartsFor(model) with
        {
            Toolsets = skills.HasAny ? [.. tools, skills] : tools,
            SelfExtension = resolved.Any(t => t.IsEngineProvided),
            ConcurrentToolCalls = ToolsetCatalog.RunsInParallel(resolved),
            Kept = resolved.SelectMany(t => t.Loaded).ToHashSet(),
            SkillsDirectory = SkillFolder.Find(options),
            // A trace names the agent: the role it plays, or the mode a session without one runs.
            Name = role ?? defaultVoice ?? AgentLogging.ServiceName
        };
        var engine = AgentEngine.CreateBuilder(SkillLoader.Load(options, guided, role, level, calls),
                model?.Client ?? parts.Model, options)
            .WithParts(profileParts)
            .Build();
        if (tool is not null) engine.KeepOnlyTool(tool);

        LogSize(engine, resolved, key, model);
        return engine;
    }

    /// <summary>The toolsets' names as a message lists them, or <c>(none)</c>.</summary>
    public static string NamesOf(IReadOnlyList<ToolsetDefinition> toolsets) =>
        toolsets.Count == 0 ? "(none)" : string.Join(", ", toolsets.Select(t => t.Name));

    /// <summary>
    /// Logs the profile and an estimate of the fixed prefix every request of it sends: its system prompt and its tools.
    /// </summary>
    private static void LogSize(AgentEngine engine, IReadOnlyList<ToolsetDefinition> resolved, ProfileKey key,
        SessionLlm? model)
    {
        string toolsJson = JsonSerializer.Serialize(engine.Tools.OfType<AIFunction>()
            .Select(t => new PrefixTool(t.Name, t.Description, t.JsonSchema)));
        string roleText = key.Role is null ? "" : $" · role {key.Role}";
        string levelText = key.Level == RoleLevel.Agent ? "" : $" · {key.Level.Wire()}";
        string llmText = model is null ? "" : $" · llm {model.Name}";
        string toolText = key.Tool is null ? "" : $" · tool {key.Tool}";
        string profile = $"{NamesOf(resolved)}{roleText}{levelText}{llmText}{toolText}";
        var built = new ToolsetProfileBuiltHoles(profile, engine.Tools.Count, engine.SkillDocumentation.Length,
            (engine.SkillDocumentation.Length + toolsJson.Length) / CharsPerToken);
        Log.Log(LogLevel.Information, HostingLogMessage.ToolsetProfileBuilt, built);
    }
}
