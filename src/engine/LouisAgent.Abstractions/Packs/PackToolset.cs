using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;

namespace LouisAgent.Abstractions.Packs;

/// <summary>
/// A toolset a pack offers: its name, what it's for, the settings it still needs, and how to build its tools.
/// </summary>
/// <param name="Skill">
/// The name of the built-in skill the toolset always loads, which tells the model how to use its tools;
/// <see cref="SkillFile"/> gives where it sits among the pack's prompts. Null when it loads none.
/// </param>
/// <param name="ToolTypes">The tool classes, so the catalogue can name their tools without building them.</param>
/// <param name="ParallelSafe">Whether the model's calls to these tools can run at once.</param>
/// <param name="ToolNames">
/// The names of tools <see cref="CreateTools"/> hands over already made, so the catalogue knows them before they
/// exist. Each is an <c>AIFunction</c>, which this process runs: the engine refuses any other kind, since no policy or
/// audit could hold it. Null when every tool comes from a class in <paramref name="ToolTypes"/>.
/// </param>
/// <param name="Reason">
/// Why the toolset is off, or a word about it while it still loads; null when it has nothing to say. Read once for
/// each answer, so what is available and what is said never disagree.
/// </param>
public sealed record PackToolset(
    string Name,
    string Description,
    string? Skill,
    Func<IPackContext, IReadOnlyList<string>> MissingSettings,
    Func<IPackContext, IReadOnlyList<object>> CreateTools,
    IReadOnlyList<Type>? ToolTypes = null,
    bool ParallelSafe = false,
    IReadOnlyList<string>? ToolNames = null,
    Func<IPackContext, ToolsetReason?>? Reason = null)
{
    /// <summary>Whether everything the toolset needs is set and its reason doesn't say it is off.</summary>
    public bool IsAvailable(IPackContext context) =>
        MissingSettings(context).Count == 0 && Reason?.Invoke(context) is not { IsOff: true };

    /// <summary>
    /// Where a built-in skill sits among a project's prompts: <c>skills/{name}/SKILL.md</c>, the shape of the Agent
    /// Skills standard.
    /// </summary>
    public static string SkillFile(string name) =>
        $"{PromptFolder.Skills.Wire()}/{name}/{PromptFileName.Skill.Wire()}";
}
