using LouisAgent.Core.Config.Models;

namespace LouisAgent.Core.Prompting.Headers;

/// <summary>
/// What a prompt or a skill says it is, in the front matter at its top: the Agent Skills spec's name (the file's own,
/// or a skill's folder's) and description, and ours under <c>metadata</c>: the level a role or mode runs at, the
/// toolsets it always loads (<c>shops?</c>, a <c>?</c> loaded only where this instance has it), how an identity's
/// skill loads, and the script a skill the agent made runs, by its path from the skill's folder. A guide or the
/// principles name none of them.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0017-skills-by-level.md">ADR 0017: skill files follow the levels</seealso>
public sealed record PromptHeader(
    string Name,
    string Description,
    RoleLevel? Level,
    IReadOnlyList<string> Toolsets,
    SkillLoad? Load = null,
    string? Script = null)
{
    /// <summary>
    /// The tools a toolset's built-in skill keeps loaded when the rest wait to be found, from its
    /// <c>metadata.loaded</c>; none when it names none.
    /// </summary>
    public IReadOnlyList<string> Loaded { get; init; } = [];

    /// <summary>
    /// The model and effort an ask runs this agent or subagent on when the ask names none, from its
    /// <c>metadata.model</c> and <c>metadata.effort</c>; none when it names neither.
    /// </summary>
    public ModelPair? Pair { get; init; }
}
