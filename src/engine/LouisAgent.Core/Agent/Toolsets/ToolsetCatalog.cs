using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Toolsets;
using LouisAgent.Core.Agent.Toolsets.Status;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Delegation.Agents;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Toolsets;

/// <summary>
/// The toolsets a session can load. Nothing is loaded by default: a session names the toolsets it needs, and
/// <see cref="Resolve"/> checks each name before any tool is built.
/// </summary>
public static class ToolsetCatalog
{
    private static readonly ILogger Log = AgentLogging.For<ToolsetDefinition>();

    /// <summary>Every toolset, in the order <c>GET /v1/toolsets</c> lists them.</summary>
    public static IReadOnlyList<ToolsetDefinition> All { get; } =
    [
        // Ask another agent by its address, and read back what it did; the asker's Calls and the identities this
        // instance runs decide who may be asked. A lookup agent too, with one of the asker's tools.
        new(CoreToolset.Agents.Wire(),
            """
            Ask another agent by its address: an identity in its own voice, one of its subagents, or one of its lookup agents
            """,
            Skill: CoreToolset.Agents.Wire(),
            MissingSettings: ctx => ctx.Options.AgentPeers.Count == 0 ? ["Agent:AgentPeers"] : [],
            ToolTypes: [typeof(AskAgentTools), typeof(AgentWorkTools)],
            CreateTools: ctx =>
            [
                new AskAgentTools(ctx.Options, ctx.Identities, ctx.Limits.Delegation, ctx.UsageSink, ctx.Pairs),
                new AgentWorkTools(ctx.Options, ctx.Limits.Delegation)
            ]),

        // Engine-provided: UseSkill, CreateSkill and ReloadSkills are registered by AgentEngine when this name is in
        // the resolved list, because they need the engine's own registry and skill set.
        new(CoreToolset.Skills.Wire(), "Make, use and reload skills",
            Skill: CoreToolset.Skills.Wire(),
            MissingSettings: _ => [],
            CreateTools: null)
    ];


    /// <summary>
    /// Whether an engine of <paramref name="resolved"/> runs a round's tool calls at once: only when it has
    /// toolsets and every one is <see cref="ToolsetDefinition.ParallelSafe"/>. No toolsets is the coding agent's
    /// default set, in order.
    /// </summary>
    public static bool RunsInParallel(IReadOnlyCollection<ToolsetDefinition> resolved) =>
        resolved.Count > 0 && resolved.All(t => t.ParallelSafe);

    /// <summary>Looks a core toolset up by name (case-insensitive); null when there is none.</summary>
    public static ToolsetDefinition? Find(string name) => Find(name, All);

    /// <summary>The same, among these toolsets.</summary>
    private static ToolsetDefinition? Find(string name, IReadOnlyList<ToolsetDefinition> toolsets) =>
        toolsets.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The mark of an optional toolset: <c>shops?</c> loads when this instance has it, else is skipped.
    /// </summary>
    public const char OptionalMark = '?';

    /// <summary>A toolset's name without its optional mark.</summary>
    public static string NameOf(string name) => name.TrimEnd(OptionalMark);

    /// <summary>Whether a name carries the optional mark.</summary>
    private static bool IsOptional(string name) => name.EndsWith(OptionalMark);

    /// <summary>
    /// Cleans a client's list: trims, lowercases, drops empty entries and duplicates, and sorts it, so the same set
    /// always gives the same engine (the engine cache and the cached prefix both depend on that). An optional name
    /// keeps its mark; named both ways, the required one wins.
    /// </summary>
    public static IReadOnlyList<string> Normalise(IEnumerable<string?>? names)
    {
        // A request body can hold a null among the names ("toolsets": [null]): it reads as no name.
        var cleaned = (names ?? [])
            .Select(n => (n ?? string.Empty).Trim().ToLowerInvariant())
            .Where(n => NameOf(n).Length > 0)
            .ToList();
        return
        [
            .. cleaned
                .GroupBy(NameOf, StringComparer.Ordinal)
                .Select(g => g.Any(n => !IsOptional(n)) ? g.Key : g.Key + OptionalMark)
                .Order(StringComparer.Ordinal)
        ];
    }

    /// <summary>
    /// Resolves a client's request to core's definitions, in the order of <see cref="All"/>; a host with packs
    /// resolves through its <see cref="AgentCatalog"/>. Throws <see cref="ToolsetException"/> for an unknown name
    /// (listing the valid ones; an optional one too, so a typo is never skipped in silence) or a required toolset that
    /// is unavailable on this instance (listing the settings it lacks, else saying what the toolset says), before any
    /// tool is built. An optional toolset (<c>shops?</c>) that is unavailable is left out, and the log says why.
    /// </summary>
    public static IReadOnlyList<ToolsetDefinition> Resolve(IEnumerable<string>? names, ToolsetContext context) =>
        Resolve(names, context, All);

    /// <summary>
    /// The same, over <paramref name="toolsets"/>: core's and a catalogue's packs', in that order.
    /// </summary>
    internal static IReadOnlyList<ToolsetDefinition> Resolve(IEnumerable<string>? names, ToolsetContext context,
        IReadOnlyList<ToolsetDefinition> toolsets)
    {
        var requested = Normalise(names);

        var unknown = requested.Where(n => Find(NameOf(n), toolsets) is null).ToList();
        if (unknown.Count > 0)
        {
            var notKnown = new UnknownToolsetsHoles(string.Join(", ", unknown),
                string.Join(", ", toolsets.Select(t => t.Name)));
            throw new ToolsetException(MessageText.Format(AgentErrorMessage.UnknownToolsets, notKnown));
        }

        var optional = requested.Where(IsOptional).Select(NameOf).ToHashSet(StringComparer.Ordinal);
        var resolved = toolsets.Where(t => requested.Select(NameOf).Contains(t.Name, StringComparer.Ordinal)).ToList();

        // Each toolset is read once, so what it lacks and what it says are the one answer.
        var unavailable = resolved
            .Select(t => (Toolset: t, Status: t.Status(context)))
            .Where(x => !x.Status.IsAvailable)
            .ToList();
        foreach (var skipped in unavailable.Where(x => optional.Contains(x.Toolset.Name)))
        {
            LogSkipped(skipped.Toolset, skipped.Status);
            resolved.Remove(skipped.Toolset);
        }

        var refused = unavailable.Where(x => !optional.Contains(x.Toolset.Name)).ToList();
        if (refused.Count > 0)
            throw new ToolsetException(string.Join(" ", refused.Select(x => RefusalOf(x.Toolset, x.Status))));

        return resolved;
    }

    /// <summary>
    /// Why a required toolset can't load, in its own words: the settings it lacks first, since a person can set those,
    /// else what the toolset says.
    /// </summary>
    private static string RefusalOf(ToolsetDefinition toolset, ToolsetStatus status)
    {
        if (status.Missing.Count == 0)
        {
            var off = new ToolsetUnavailableHoles(toolset.Name, status.Reason!.Words);
            return MessageText.Format(AgentErrorMessage.ToolsetUnavailable, off);
        }

        var lacking = new ToolsetSettingsMissingHoles(toolset.Name, string.Join(", ", status.Missing));
        return MessageText.Format(AgentErrorMessage.ToolsetSettingsMissing, lacking);
    }

    /// <summary>Says in the log why an optional toolset was left out, the missing settings first.</summary>
    private static void LogSkipped(ToolsetDefinition toolset, ToolsetStatus status)
    {
        if (status.Missing.Count == 0)
        {
            var off = new OptionalToolsetUnavailableHoles(toolset.Name, status.Reason!.Words);
            Log.Log(LogLevel.Information, AgentLogMessage.OptionalToolsetUnavailable, off);
            return;
        }

        var lacking = new OptionalToolsetSkippedHoles(toolset.Name, string.Join(", ", status.Missing));
        Log.Log(LogLevel.Information, AgentLogMessage.OptionalToolsetSkipped, lacking);
    }

    /// <summary>The tool objects for resolved toolsets. Engine-provided toolsets contribute nothing here.</summary>
    public static IReadOnlyList<object> BuildTools(IEnumerable<ToolsetDefinition> resolved, ToolsetContext context) =>
    [
        .. resolved
            .Where(t => t.CreateTools is not null)
            .SelectMany(t => t.CreateTools!(context))
    ];

    /// <summary>The files of the skills the resolved toolsets always load, in catalogue order.</summary>
    public static IReadOnlyList<string> SkillFilesOf(IEnumerable<ToolsetDefinition> resolved) =>
    [
        .. resolved.Where(t => t.Skill is not null)
            .Select(t => PackToolset.SkillFile(t.Skill!))
            .Distinct(StringComparer.Ordinal)
    ];
}
