using LouisAgent.Choices;

namespace LouisAgent.Core.Prompting.Headers;

/// <summary>
/// How an identity's skill reaches the model: always, in the prompt beside its voice, on demand, listed by name and
/// read with <c>ReadSkill</c> when a question needs it, or, in a model's own file, left out for that model.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum SkillLoad
{
    [WireName("always")] Always,
    [WireName("on-demand")] OnDemand,
    [WireName("left-out")] LeftOut,
}
