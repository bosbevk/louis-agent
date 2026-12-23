using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.EngineTools.Skills;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Config;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Roles;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using LouisAgent.Core.Prompting.Headers.Variants;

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
/// <param name="parts">
/// What the factory is made of: the model, the settings, the catalogue, and the defaults every engine starts from.
/// </param>
/// <param name="context">What the catalogue builds the instance's tools from.</param>
internal sealed class ProfileEngineBuilder(AgentEngineFactoryParts parts, ToolsetContext context)
{
    /// <summary>The builder's own lines: a profile built, with its size.</summary>
    private static readonly ILogger Log = AgentLogging.For<ProfileEngineBuilder>();

    /// <summary>About how many characters make a token, for the estimate of a profile's fixed prefix.</summary>
    private const int CharsPerToken = 4;

    /// <summary>The skills folder this host's engines read, found once, and its one library they share.</summary>
    private readonly (string? Folder, Lazy<ISkillLibrary> Library) _skills = SkillsOf(parts);

    /// <summary>
    /// Where an engine on this model starts: the defaults whole on the instance's own; on a session's own model, its
    /// tool support, usage mapping, thinking and way of being asked for an owed tool, and no stale-thinking or
    /// tool-search strategy of the instance's provider, the ledger, the display currency and the approval policy
    /// staying the instance's.
    /// </summary>
    public AgentEngineParts PartsFor(SessionLlm? model) => model is null
        ? parts.EngineDefaults
        : parts.EngineDefaults with
        {
            SupportsTools = model.SupportsTools,
            UsageMapper = model.UsageMapper,
            Thinking = model.Thinking,
            StaleThinking = null,
            ToolSearch = null,
            OwedToolChoice = model.OwedToolChoice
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
        // The files written for this model, the session's own or the instance's, for the prompt and ReadSkill alike.
        string? modelName = model is null ? parts.ModelName : model.Model;
        var variant = PromptVariant.For(modelName);
        LogPromptFiles(modelName, variant);
        var skills = new SkillReadTools(SkillLoader.SkillsOf(options, role, level, variant));
        // Whom a mode may ask: its identity's Calls; below level 0 nobody, since agents is refused there.
        var calls = level == RoleLevel.Agent ? parts.Catalog.IdentityOf(role ?? defaultVoice)?.Calls : null;
        var profileParts = PartsFor(model) with
        {
            Toolsets = skills.HasAny ? [.. tools, skills] : tools,
            SelfExtension = resolved.Any(t => t.IsEngineProvided),
            ConcurrentToolCalls = ToolsetCatalog.RunsInParallel(resolved),
            Kept = resolved.SelectMany(t => t.Loaded).ToHashSet(),
            // Asked each time, since a server goes away and comes back under an open chat.
            ToolsetNotes = () => [.. resolved.Select(t => t.Reason?.Invoke(context)).OfType<ToolsetReason>()],
            SkillsDirectory = _skills.Folder,
            SharedSkills = _skills.Library,
            // A trace names the agent: the role it plays, or the mode a session without one runs.
            Name = role ?? defaultVoice ?? AgentLogging.ServiceName
        };
        var engine = AgentEngine.CreateBuilder(SkillLoader.Load(options, guided, role, level, calls, variant),
                model?.Client ?? parts.Model, options, profileParts.Limits)
            .WithParts(profileParts)
            .Build();
        if (tool is not null) engine.KeepOnlyTool(tool);

        LogSize(engine, resolved, key, model);
        return engine;
    }

    /// <summary>
    /// The host's skills folder and its library, reached when an engine first needs it: the owner's stand-in when
    /// the settings name an owner, else the folder's own, which proves a draft in the host's workspace.
    /// </summary>
    private static (string? Folder, Lazy<ISkillLibrary> Library) SkillsOf(AgentEngineFactoryParts parts)
    {
        var options = parts.Options;
        // A host told who owns the skills asks it for each, and opens no skills folder; its copies are its own, apart
        // from any other host's.
        if (options.SkillAuthorityAddress is { } owner)
        {
            string copies = Path.Combine(Path.GetTempPath(), "louis-agent-skills", Guid.NewGuid().ToString("N"));
            return (null, new Lazy<ISkillLibrary>(() =>
                RemoteSkillLibrary.Open(owner, options.SkillAuthorityApiKey, copies, TimeProvider.System)));
        }

        string? folder = SkillFolder.Find(options);
        var prover = SkillRunner.For(Path.GetFullPath(options.WorkspaceRoot), options.Scripts,
            parts.EngineDefaults.Limits.Host);
        var seed = options.SkillsSeedDirectory is { } seedFolder ? new SkillSeed(seedFolder) : null;
        return (folder, SkillLibrary.ReadWhenNeeded(folder, prover, seed));
    }

    /// <summary>The toolsets' names as a message lists them, or <c>(none)</c>.</summary>
    public static string NamesOf(IReadOnlyList<ToolsetDefinition> toolsets) =>
        toolsets.Count == 0 ? "(none)" : string.Join(", ", toolsets.Select(t => t.Name));

    /// <summary>Says which files an engine's prompt is read from, so a model's own files are seen to be used.</summary>
    private static void LogPromptFiles(string? modelName, PromptVariant? variant)
    {
        if (modelName is null || variant is null)
        {
            Log.Log(LogLevel.Information, HostingLogMessage.PromptFilesForNoModel);
            return;
        }

        var keys = new PromptFilesForModelHoles(modelName, variant.Exact, variant.Family);
        Log.Log(LogLevel.Information, HostingLogMessage.PromptFilesForModel, keys);
    }

    /// <summary>
    /// Logs the profile and an estimate of the fixed prefix every request of it sends: its system prompt and its tools.
    /// </summary>
    private static void LogSize(AgentEngine engine, IReadOnlyList<ToolsetDefinition> resolved, ProfileKey key,
        SessionLlm? model)
    {
        string toolsJson = JsonSerializer.Serialize(engine.Tools.OfType<AIFunction>().Select(PrefixTool.Of));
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
