using LouisAgent.Abstractions.Drafts;

namespace LouisAgent.Core.Prompting.Headers.Agent.Reading;

/// <summary>
/// Reads a skill from its folder, or says what to change: its <c>SKILL.md</c>, read by the same reader as every
/// prompt and named for its folder; the script its header names, inside the folder, in a language we run; and its
/// <c>parameters.schema.json</c>, each parameter with a type a call's arguments can hold.
/// </summary>
/// <remarks>
/// Strict, as the header reader is: nothing is guessed or quietly left out, so a skill that would fail later never
/// reaches a chat. Both ways in ask the same check, so a folder with no problems is always one that reads.
/// </remarks>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible until something is sold</seealso>
public static class SkillReader
{
    /// <summary>Every problem of the skill's files in this folder at once; none when it reads.</summary>
    public static IReadOnlyList<DraftProblem> Problems(string folder) => SkillFolderCheck.Of(folder).Problems;

    /// <summary>The skill in this folder, as a draft or approved; refused with its first problem.</summary>
    public static Skill Read(string folder, SkillState state)
    {
        var check = SkillFolderCheck.Of(folder);
        if (check.Problems is [var first, ..]) throw new SkillRefusedException(first.Problem);

        var file = check.SkillFile!;
        var (script, language) = check.Script!.Value;
        return new Skill(check.Name, file.Header!.Description, file.Body, folder, script, language, check.Parameters!,
            state);
    }
}
