using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Pairs;
using LouisAgent.Core.Prompting.Messages.Holes.Prompts;

namespace LouisAgent.Core.Prompting.Headers.Variants;

/// <summary>
/// The rules a model's file beside a prompt keeps, checked once when the host reads every prompt: one no model would
/// read, or one that would change what every model gets, is named with what to change.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0114-an-identitys-skills-load-always-or-on-demand.md">ADR 0114: an identity's skills load always or on demand</seealso>
public static class PromptVariantCheck
{
    private static readonly string Identities = $"{PromptFolder.Agents.Wire()}/";

    /// <summary>The first file that breaks one, said with what to change; none when every file keeps them.</summary>
    public static string? Problem(IReadOnlyDictionary<string, PromptFile> files) =>
        files.Values.OrderBy(file => file.Path, StringComparer.Ordinal)
            .Select(file => ProblemOf(file, files))
            .FirstOrDefault(problem => problem is not null);

    /// <summary>What one file breaks, if anything.</summary>
    private static string? ProblemOf(PromptFile file, IReadOnlyDictionary<string, PromptFile> files)
    {
        bool leftOut = file.Header?.Load == SkillLoad.LeftOut;
        if (!SkillFiles.IsVariant(file.Path)) return leftOut ? LeftOutRefused(file.Path) : null;

        string basePath = SkillFiles.BaseOf(file.Path);
        if (!files.TryGetValue(basePath, out var based))
        {
            var unbased = new VariantWithoutBaseHoles(file.Path, basePath);
            return MessageText.Format(PromptHeaderMessage.VariantWithoutBase, unbased);
        }

        if (!file.Path.StartsWith(Identities, StringComparison.Ordinal))
        {
            var outside = new VariantOutsideAnIdentityHoles(file.Path);
            return MessageText.Format(PromptHeaderMessage.VariantOutsideAnIdentity, outside);
        }

        if (leftOut && Path.GetFileName(basePath) != PromptFileName.Skill.Wire()) return LeftOutRefused(file.Path);
        if (file.Header?.Level != based.Header?.Level)
        {
            var otherLevel = new VariantLevelDiffersHoles(file.Path, basePath);
            return MessageText.Format(PromptHeaderMessage.VariantLevelDiffers, otherLevel);
        }

        if (!ToolsetsOf(file).SequenceEqual(ToolsetsOf(based)))
        {
            var differ = new VariantToolsetsDifferHoles(file.Path, basePath);
            return MessageText.Format(PromptHeaderMessage.VariantToolsetsDiffer, differ);
        }

        if (file.Header?.Pair == based.Header?.Pair) return null;

        var otherPair = new VariantPairDiffersHoles(file.Path, basePath);
        return MessageText.Format(PromptHeaderMessage.VariantPairDiffers, otherPair);
    }

    /// <summary>The refusal of left-out anywhere but a model's own file of a skill.</summary>
    private static string LeftOutRefused(string path)
    {
        var misplaced = new LeftOutNotAModelsSkillHoles(path);
        return MessageText.Format(PromptHeaderMessage.LeftOutNotAModelsSkill, misplaced);
    }

    /// <summary>The toolsets a prompt's header names, none when it has no header.</summary>
    private static IReadOnlyList<string> ToolsetsOf(PromptFile file) => file.Header?.Toolsets ?? [];
}
