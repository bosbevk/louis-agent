namespace LouisAgent.Core.Prompting.Headers.Agent.Library;

/// <summary>
/// What a skill's name may be: lowercase letters, digits and hyphens, no hyphen at either end, at most 64 letters.
/// A name that is one is safe to make a folder of, since it holds no separator and no dot.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
internal static class SkillName
{
    /// <summary>The longest name the spec takes.</summary>
    internal const int Longest = 64;

    /// <summary>Whether this is a name the spec takes, and so one that never leaves the skills folder.</summary>
    internal static bool IsValid(string name) =>
        name.Length is > 0 and <= Longest &&
        name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-') &&
        name[0] != '-' && name[^1] != '-';
}
