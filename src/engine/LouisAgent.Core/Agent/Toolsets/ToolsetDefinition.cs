using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Toolsets.Status;
using LouisAgent.Core.Prompting.Headers;

namespace LouisAgent.Core.Agent.Toolsets;

/// <summary>
/// One named toolset: what it is, which settings it needs on this instance, the skill it always loads, and how to build
/// its tools.
/// </summary>
/// <param name="Name">The name clients send in <c>toolsets</c>, lowercase.</param>
/// <param name="Description">One line, shown by <c>GET /v1/toolsets</c>.</param>
/// <param name="Skill">
/// The name of the built-in skill that guides the model on these tools, which the toolset always loads (F97.1), at
/// <c>PackToolset.SkillFile</c>'s path; null when it loads none.
/// </param>
/// <param name="MissingSettings">Settings this instance lacks for the toolset; empty when it can be used.</param>
/// <param name="CreateTools">
/// Builds the tool objects for an engine (its public methods become tools). Null when the engine provides the tools
/// itself (<c>skills</c>, see <see cref="AgentEngine"/>).
/// </param>
/// <param name="ParallelSafe">
/// True when the toolset's calls don't depend on each other's order (they read, they change nothing another call
/// reads), so an engine of only such toolsets runs a round's calls at once (F34: the cook's shop searches). False keeps
/// them in order.
/// </param>
/// <param name="ToolTypes">
/// The classes <see cref="CreateTools"/> builds, one object each, so the toolset's tool names are known without
/// building them (<see cref="AgentCatalog.ToolNames"/>); a big toolset is several classes, one concern each (S,
/// CL15), and <c>ToolsetCatalogTests</c> holds that the two lists agree. Null when the engine provides the tools.
/// </param>
/// <param name="Reason">
/// Why the toolset is off, or a word about it while it still loads; null when it has nothing to say.
/// </param>
/// <param name="ToolNames">
/// The names of tools <see cref="CreateTools"/> hands over already made (an object that is itself a tool is added as
/// it is), so the catalogue knows them before they exist. Null when every tool comes from a class in
/// <paramref name="ToolTypes"/>.
/// </param>
public sealed record ToolsetDefinition(
    string Name,
    string Description,
    string? Skill,
    Func<ToolsetContext, IReadOnlyList<string>> MissingSettings,
    Func<ToolsetContext, IReadOnlyList<object>>? CreateTools,
    IReadOnlyList<Type>? ToolTypes = null,
    bool ParallelSafe = false,
    IReadOnlyList<string>? ToolNames = null,
    Func<ToolsetContext, ToolsetReason?>? Reason = null)
{
    /// <summary>
    /// The tools this toolset keeps loaded when the rest wait to be found (F97.3): the ones its built-in skill names in
    /// its header's <c>metadata.loaded</c>. None when it has no skill or the skill names none.
    /// </summary>
    public IReadOnlyList<string> Loaded =>
        Skill is not null && PromptCatalog.Get(PackToolset.SkillFile(Skill))?.Header is { } header ? header.Loaded : [];

    /// <summary>
    /// A pack's toolset, as the engine holds it: the pack sees the context only through its contract.
    /// </summary>
    public static ToolsetDefinition Of(PackToolset toolset) =>
        new(toolset.Name, toolset.Description, toolset.Skill, context => toolset.MissingSettings(context),
            context => toolset.CreateTools(context), toolset.ToolTypes, toolset.ParallelSafe,
            toolset.ToolNames, toolset.Reason is { } reason ? context => reason(context) : null);

    /// <summary>True when the engine adds these tools itself rather than from <see cref="CreateTools"/>.</summary>
    public bool IsEngineProvided => CreateTools is null;

    /// <summary>
    /// Reads the toolset once: the settings this instance lacks and what the toolset says about itself.
    /// </summary>
    public ToolsetStatus Status(ToolsetContext context) => new(MissingSettings(context), Reason?.Invoke(context));

    /// <summary>True when this instance has every setting the toolset needs and the toolset isn't off.</summary>
    public bool IsAvailable(ToolsetContext context) => Status(context).IsAvailable;
}
