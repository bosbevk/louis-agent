using LouisAgent.Choices;

namespace LouisAgent.Core.Prompting.Headers.Agent;

/// <summary>
/// The fields of a skill the model drafts, by the names its call gives them, so a problem says which one to fix.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0043-repeated-names-are-enums.md">ADR 0043: repeated names are enums</seealso>
public enum SkillDraftField
{
    [WireName("name")] Name,
    [WireName("skillFile")] SkillFile,
    [WireName("parameters")] Parameters,
    [WireName("script")] Script,
    [WireName("example")] Example
}
