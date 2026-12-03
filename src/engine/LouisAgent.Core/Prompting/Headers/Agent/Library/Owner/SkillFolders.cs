using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// The skills' folders under a folder, by name: each that holds a <c>SKILL.md</c>, the drafts left out, and any whose
/// name starts with a dot, since a skill's name has none.
/// </summary>
internal static class SkillFolders
{
    /// <summary>The start of what a seeding copies in before moving it into place.</summary>
    public const string SeedingPrefix = ".seeding-";

    /// <summary>Each skill's folder under this one; none when it isn't there.</summary>
    public static IEnumerable<string> In(string root) =>
        Directory.Exists(root)
            ? Directory.EnumerateDirectories(root)
                .Where(skill => Path.GetFileName(skill) != SkillFiles.DraftsFolder)
                .Where(skill => !Path.GetFileName(skill).StartsWith('.'))
                .Where(skill => File.Exists(Path.Combine(skill, PromptFileName.Skill.Wire())))
                .Order(StringComparer.Ordinal)
            : [];
}
